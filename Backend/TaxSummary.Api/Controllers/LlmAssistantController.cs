using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;

namespace TaxSummary.Api.Controllers;

public sealed record DraftStatusRequest(Guid ReportId);
public sealed record DraftJustificationSectionRequest(Guid CaseId, string Section);
public sealed record SummarizeAuditLogRequest(Guid AuditLogId);
public sealed record KpiMetricItemDto(string Label, string Value);
public sealed record SummarizeKpiRequest(string Title, List<KpiMetricItemDto> Metrics);

[ApiController]
[Route("api/llm")]
[Authorize]
[EnableRateLimiting("LlmPolicy")]
[RequireModuleAccess("action_ai_assistant")]
public sealed class LlmAssistantController : ControllerBase
{
    private const string DraftStatusPromptVersion = "v1";
    private const string DraftStatusSystemPrompt =
        "شما دستیار نگارش اداری اداره کل امور مالیاتی هستید. " +
        "متن ورودی را به یک پاراگراف رسمی، روان و مختصر فارسی (حداکثر ۱۸۰ کلمه) بازنویسی کنید. " +
        "قوانین الزامی: ۱) فقط از اعداد، تاریخ‌ها، عناوین و حقایق موجود در متن ورودی استفاده کنید و هیچ عدد یا تاریخ جدیدی اضافه نکنید. " +
        "۲) اگر نشانگری مانند [ID_REDACTED] وجود داشت آن را تغییر ندهید یا حذف کنید. " +
        "۳) فقط متن نهایی بازنویسی‌شده را بدون توضیح اضافه برگردانید.";

    private const string JustificationPromptVersion = "v1";
    private static readonly Dictionary<string, string> JustificationSectionTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["auditExaminationFindings"] = "بررسی و یافته‌های حسابرسی",
        ["legalGroundsAndReasoning"] = "مستندات و استدلال قانونی",
        ["inquiriesAndDebtClearanceSummary"] = "خلاصه استعلامات و تسویه بدهی",
        ["receiptsVerificationNotes"] = "ملاحظات بررسی قبوض پرداختی",
        ["auditorConclusion"] = "نتیجه‌گیری و پیشنهاد کارشناس"
    };

    private readonly ILlmProvider _llm;
    private readonly OllamaOptions _options;
    private readonly IEmployeeReportService _employeeReportService;
    private readonly ITaxRefundService _taxRefundService;
    private readonly TaxSummaryDbContext _dbContext;
    private readonly ILogger<LlmAssistantController> _logger;

    public LlmAssistantController(
        ILlmProvider llm,
        IOptions<OllamaOptions> options,
        IEmployeeReportService employeeReportService,
        ITaxRefundService taxRefundService,
        TaxSummaryDbContext dbContext,
        ILogger<LlmAssistantController> logger)
    {
        _llm = llm;
        _options = options.Value;
        _employeeReportService = employeeReportService;
        _taxRefundService = taxRefundService;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Returns local offline Ollama availability and configured model tags without leaking host secrets.
    /// </summary>
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var healthy = _options.Enabled && await _llm.IsHealthyAsync(ct);
        return Ok(new
        {
            enabled = _options.Enabled,
            healthy,
            model = _options.Model,
            embeddingModel = _options.EmbeddingModel
        });
    }

    /// <summary>
    /// Rewrites an employee's deterministic status description into formal administrative Persian
    /// using only verified database facts, PII redaction, and numeric fidelity validation.
    /// </summary>
    [HttpPost("draft-status")]
    [RequireModuleAccess("action_ai_draft_narrative")]
    public async Task<IActionResult> DraftStatus([FromBody] DraftStatusRequest request, CancellationToken ct)
    {
        if (request is null || request.ReportId == Guid.Empty)
        {
            return BadRequest(new { error = "شناسه گزارش کارمند نامعتبر است." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var factsResult = await _employeeReportService.GenerateDescriptionAsync(request.ReportId, ct);
        if (factsResult.IsFailure || string.IsNullOrWhiteSpace(factsResult.Value))
        {
            return NotFound(new { error = factsResult.Error ?? "گزارش کارمند یافت نشد." });
        }

        var redacted = PiiRedactor.Redact(factsResult.Value);
        var inputHash = ComputeSha256Hex($"{DraftStatusPromptVersion}|{redacted.RedactedText}");

        var llmResult = await _llm.ChatAsync(
            systemPrompt: DraftStatusSystemPrompt,
            userPrompt: redacted.RedactedText,
            numPredict: 320,
            temperature: 0.15,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "draft_status",
            model: llmResult.Model ?? _options.Model,
            inputHash: inputHash,
            promptSummary: redacted.RedactedText,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست؛ می‌توانید از دکمه تولید خودکار توضیحات استفاده کنید.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, redacted.RedactedText);
        return Ok(new
        {
            draft = llmResult.Content,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            model = llmResult.Model ?? _options.Model,
            durationMs = llmResult.DurationMs
        });
    }

    /// <summary>
    /// Drafts a single section of a Tax Refund Justification Report (گزارش توجیهی) using strictly
    /// deterministic facts from ITaxRefundService.GenerateDefaultDraftAsync. Never mutates the case.
    /// </summary>
    [HttpPost("draft-justification-section")]
    [RequireModuleAccess("action_ai_draft_narrative")]
    public async Task<IActionResult> DraftJustificationSection(
        [FromBody] DraftJustificationSectionRequest request,
        CancellationToken ct)
    {
        if (request is null || request.CaseId == Guid.Empty || string.IsNullOrWhiteSpace(request.Section))
        {
            return BadRequest(new { error = "شناسه پرونده یا بخش گزارش توجیهی نامعتبر است." });
        }

        if (!JustificationSectionTitles.TryGetValue(request.Section.Trim(), out var sectionTitle))
        {
            return BadRequest(new { error = "بخش انتخاب‌شده برای گزارش توجیهی مجاز نیست." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var draftResult = await _taxRefundService.GenerateDefaultDraftAsync(request.CaseId, ct);
        if (draftResult.IsFailure || draftResult.Value is null)
        {
            return NotFound(new { error = draftResult.Error ?? "پرونده استرداد یافت نشد." });
        }

        var dto = draftResult.Value;
        var canonicalKey = JustificationSectionTitles.Keys
            .First(k => string.Equals(k, request.Section.Trim(), StringComparison.OrdinalIgnoreCase));

        var sectionFacts = canonicalKey switch
        {
            "auditExaminationFindings" => dto.AuditExaminationFindings,
            "legalGroundsAndReasoning" => dto.LegalGroundsAndReasoning,
            "inquiriesAndDebtClearanceSummary" => dto.InquiriesAndDebtClearanceSummary,
            "receiptsVerificationNotes" => dto.ReceiptsVerificationNotes,
            "auditorConclusion" => dto.AuditorConclusion,
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(sectionFacts))
        {
            return BadRequest(new { error = "داده مرجع کافی برای بازنویسی این بخش وجود ندارد." });
        }

        var redacted = PiiRedactor.Redact(sectionFacts);
        var inputHash = ComputeSha256Hex($"{JustificationPromptVersion}|{canonicalKey}|{redacted.RedactedText}");
        var systemPrompt =
            $"شما دستیار نگارش اداری اداره کل امور مالیاتی هستید. " +
            $"بند «{sectionTitle}» گزارش توجیهی استرداد را به یک پاراگراف رسمی، دقیق و مختصر فارسی (حداکثر ۱۲۰ کلمه) بازنویسی کنید. " +
            "قوانین الزامی: ۱) فقط از اعداد، تاریخ‌ها، مواد قانونی و شماره نامه‌های موجود در متن ورودی استفاده کنید. " +
            "۲) هیچ عدد، تاریخ یا شماره نامه‌ای اضافه نکنید. " +
            "۳) اگر نشانگری مانند [IBAN_REDACTED] یا [ID_REDACTED] وجود داشت آن را حفظ کنید. " +
            "۴) فقط متن نهایی پاراگراف را برگردانید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: redacted.RedactedText,
            numPredict: 250,
            temperature: 0.15,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: $"draft_justification:{canonicalKey}",
            model: llmResult.Model ?? _options.Model,
            inputHash: inputHash,
            promptSummary: redacted.RedactedText,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست؛ می‌توانید از دکمه تولید پیش‌نویس استفاده کنید.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, redacted.RedactedText);
        return Ok(new
        {
            section = canonicalKey,
            draft = llmResult.Content,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            model = llmResult.Model ?? _options.Model,
            durationMs = llmResult.DurationMs
        });
    }

    /// <summary>
    /// Summarizes an AuditLog diff into plain formal Persian while preserving [REDACTED] markers.
    /// Results are cached in LlmInteractionLogs.CachedResponse keyed by input hash + model tag.
    /// </summary>
    [HttpPost("summarize-audit-log")]
    [RequireModuleAccess("action_ai_audit_summary")]
    public async Task<IActionResult> SummarizeAuditLog(
        [FromBody] SummarizeAuditLogRequest request,
        CancellationToken ct)
    {
        if (request is null || request.AuditLogId == Guid.Empty)
        {
            return BadRequest(new { error = "شناسه لاگ امنیتی نامعتبر است." });
        }

        var log = await _dbContext.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.AuditLogId, ct);
        if (log is null)
        {
            return NotFound(new { error = "رکورد لاگ امنیتی یافت نشد." });
        }

        var rawFacts =
            $"کاربر: {log.Username ?? "سیستم"}\n" +
            $"عملیات: {log.Action}\n" +
            $"موجودیت: {log.EntityName} ({log.EntityId})\n" +
            $"زمان (UTC): {log.Timestamp:yyyy-MM-dd HH:mm:ss}\n" +
            $"فیلدهای تغییریافته: {log.AffectedColumns ?? "-"}\n" +
            $"مقادیر قبلی: {log.OldValues ?? "-"}\n" +
            $"مقادیر جدید: {log.NewValues ?? "-"}";

        var redacted = PiiRedactor.Redact(rawFacts);
        var model = _options.Model;
        var inputHash = ComputeSha256Hex($"audit_v1|{model}|{redacted.RedactedText}");

        var cached = await TryGetCachedResponseAsync("summarize_audit_log", inputHash, model, ct);
        if (!string.IsNullOrWhiteSpace(cached))
        {
            var cachedFidelity = NumericFidelityValidator.Validate(cached, redacted.RedactedText);
            return Ok(new
            {
                summary = cached,
                cached = true,
                warningUnmatchedNumbers = cachedFidelity.UnmatchedNumbers,
                model,
                durationMs = 0L
            });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        const string systemPrompt =
            "شما تحلیل‌گر امنیت سامانه اداره کل امور مالیاتی هستید. " +
            "تغییر ثبت‌شده در لاگ را در ۱ تا ۳ جمله رسمی، دقیق و خوانای فارسی خلاصه کنید. " +
            "قوانین الزامی: ۱) اگر نشانگر [REDACTED] یا [ID_REDACTED] یا [IBAN_REDACTED] وجود داشت آن را حدس نزنید، حذف نکنید و عیناً حفظ کنید. " +
            "۲) هیچ عدد، نام یا مقداری خارج از متن ورودی اضافه نکنید. " +
            "۳) فقط خلاصه نهایی را برگردانید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: redacted.RedactedText,
            numPredict: 200,
            temperature: 0.1,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "summarize_audit_log",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: redacted.RedactedText,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            cachedResponse: llmResult.Success ? llmResult.Content : null,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, redacted.RedactedText);
        return Ok(new
        {
            summary = llmResult.Content,
            cached = false,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            model = llmResult.Model ?? model,
            durationMs = llmResult.DurationMs
        });
    }

    /// <summary>
    /// Summarizes up to 25 pre-aggregated KPI items into a short Persian executive briefing.
    /// Never accepts raw taxpayer/employee table dumps. Cached by input hash + model tag.
    /// </summary>
    [HttpPost("summarize-kpi")]
    [RequireModuleAccess("action_ai_draft_narrative")]
    public async Task<IActionResult> SummarizeKpi(
        [FromBody] SummarizeKpiRequest request,
        CancellationToken ct)
    {
        if (request is null || request.Metrics is null || request.Metrics.Count == 0)
        {
            return BadRequest(new { error = "حداقل یک شاخص کلیدی برای خلاصه‌سازی الزامی است." });
        }

        if (request.Metrics.Count > 25)
        {
            return BadRequest(new { error = "حداکثر ۲۵ شاخص کلیدی تجمیعی در هر درخواست مجاز است." });
        }

        var lines = new List<string> { $"عنوان گزارش: {request.Title?.Trim() ?? "خلاصه مدیریتی"}" };
        foreach (var item in request.Metrics)
        {
            if (string.IsNullOrWhiteSpace(item.Label) && string.IsNullOrWhiteSpace(item.Value))
                continue;
            lines.Add($"- {item.Label?.Trim()}: {item.Value?.Trim()}");
        }

        var redacted = PiiRedactor.Redact(string.Join("\n", lines));
        var model = _options.Model;
        var inputHash = ComputeSha256Hex($"kpi_v1|{model}|{redacted.RedactedText}");

        var cached = await TryGetCachedResponseAsync("summarize_kpi", inputHash, model, ct);
        if (!string.IsNullOrWhiteSpace(cached))
        {
            var cachedFidelity = NumericFidelityValidator.Validate(cached, redacted.RedactedText);
            return Ok(new
            {
                summary = cached,
                cached = true,
                warningUnmatchedNumbers = cachedFidelity.UnmatchedNumbers,
                model,
                durationMs = 0L
            });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        const string systemPrompt =
            "شما تحلیل‌گر ارشد مدیریتی اداره کل امور مالیاتی هستید. " +
            "شاخص‌های تجمیعی داده‌شده را در ۳ تا ۵ نکته کوتاه و رسمی فارسی جمع‌بندی کنید. " +
            "قوانین الزامی: ۱) فقط از اعداد و مقادیر موجود در ورودی استفاده کنید و هیچ محاسبه یا عدد جدیدی اضافه نکنید. " +
            "۲) فقط متن نکات را بدون مقدمه یا توضیح اضافی برگردانید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: redacted.RedactedText,
            numPredict: 240,
            temperature: 0.15,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "summarize_kpi",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: redacted.RedactedText,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            cachedResponse: llmResult.Success ? llmResult.Content : null,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, redacted.RedactedText);
        return Ok(new
        {
            summary = llmResult.Content,
            cached = false,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            model = llmResult.Model ?? model,
            durationMs = llmResult.DurationMs
        });
    }

    private async Task<string?> TryGetCachedResponseAsync(
        string featureKey,
        string inputHash,
        string model,
        CancellationToken ct)
    {
        return await _dbContext.LlmInteractionLogs
            .AsNoTracking()
            .Where(x => x.FeatureKey == featureKey
                        && x.InputHash == inputHash
                        && x.Model == model
                        && x.Succeeded
                        && x.CachedResponse != null)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.CachedResponse)
            .FirstOrDefaultAsync(ct);
    }

    private async Task TryLogInteractionAsync(
        string featureKey,
        string? model,
        string inputHash,
        string promptSummary,
        long durationMs,
        bool succeeded,
        string? errorCode,
        CancellationToken ct,
        string? cachedResponse = null)
    {
        try
        {
            var userIdStr = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid? userId = Guid.TryParse(userIdStr, out var parsedId) ? parsedId : null;
            var truncated = promptSummary.Length > 500 ? promptSummary[..500] : promptSummary;
            var truncatedError = errorCode != null && errorCode.Length > 100 ? errorCode[..100] : errorCode;

            _dbContext.LlmInteractionLogs.Add(new LlmInteractionLog
            {
                UserId = userId,
                Username = User?.Identity?.Name,
                Role = User?.FindFirst(ClaimTypes.Role)?.Value,
                FeatureKey = featureKey,
                Model = model,
                InputHash = inputHash,
                PromptSummary = truncated,
                CachedResponse = cachedResponse,
                DurationMs = durationMs,
                Succeeded = succeeded,
                ErrorCode = truncatedError
            });

            await _dbContext.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist LlmInteractionLog for feature {FeatureKey}.", featureKey);
        }
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
