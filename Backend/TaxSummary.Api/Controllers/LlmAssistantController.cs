using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using TaxSummary.Infrastructure.Services.Reporting;

namespace TaxSummary.Api.Controllers;

public sealed record DraftStatusRequest(Guid ReportId);
public sealed record DraftJustificationSectionRequest(Guid CaseId, string Section);
public sealed record SummarizeAuditLogRequest(Guid AuditLogId);
public sealed record KpiMetricItemDto(string Label, string Value);
public sealed record SummarizeKpiRequest(string Title, List<KpiMetricItemDto> Metrics);
public sealed record CatalogSemanticSearchRequest(string Query, int TopK = 8);
public sealed record SuggestPivotRequest(string ReportCode, string Query);
public sealed record ColumnMappingCandidateDto(string FieldName, string Header, string? Sample = null);
public sealed record SuggestColumnMappingRequest(List<ColumnMappingCandidateDto> Columns);
public sealed record RagPageDto(string Label, string Text);
public sealed record RagIndexDocumentRequest(string DocId, string Title, List<RagPageDto> Pages);
public sealed record RagSearchRequest(string Query, int TopK = 3, bool Summarize = false);
public sealed record AuditorCoachingRequest(
    string AuditorName,
    int? FiscalYear = null,
    string? ReportCode = null,
    string? GroupBy = null,
    int? ShamsiYear = null,
    int? ShamsiMonth = null);
public sealed record ExtractDocumentMetadataRequest(Guid CaseId, Guid DocumentId);
public sealed record ExtractedDocumentMetadataDto(
    string? LetterNumber,
    string? IssueDateJalali,
    string? IssuingAuthority,
    long? AmountRials,
    string? DocumentTypeSuggestion,
    string? ShortSummary,
    int PageCount,
    bool LooksScanned,
    List<string> Warnings,
    string? Model,
    long DurationMs,
    bool ExtractedByLlm);
public sealed record ClassifyTaxDebtCreditsRequest(List<CreditClassificationCandidateDto> Items);
public sealed record SuggestTaxDebtSqlMappingRequest(List<TaxStatementSqlMappingCandidateDto> Columns);
public sealed record PayrollCycleBriefingRequest(Guid CycleId);
public sealed record PayrollRuleQaRequest(string Question);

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

    private const string CatalogSourceType = "report_catalog";
    private const double MinCatalogSimilarityScore = 0.20;
    private const string LegalCircularSourceType = "legal_circular";
    private const double MinRagSimilarityScore = 0.20;

    private readonly ILlmProvider _llm;
    private readonly OllamaOptions _options;
    private readonly IEmployeeReportService _employeeReportService;
    private readonly ITaxRefundService _taxRefundService;
    private readonly IExecutiveReportingService _executiveReportingService;
    private readonly IAuditorPerformanceService _auditorPerformanceService;
    private readonly TaxSummaryDbContext _dbContext;
    private readonly ILogger<LlmAssistantController> _logger;

    public LlmAssistantController(
        ILlmProvider llm,
        IOptions<OllamaOptions> options,
        IEmployeeReportService employeeReportService,
        ITaxRefundService taxRefundService,
        IExecutiveReportingService executiveReportingService,
        IAuditorPerformanceService auditorPerformanceService,
        TaxSummaryDbContext dbContext,
        ILogger<LlmAssistantController> logger)
    {
        _llm = llm;
        _options = options.Value;
        _employeeReportService = employeeReportService;
        _taxRefundService = taxRefundService;
        _executiveReportingService = executiveReportingService;
        _auditorPerformanceService = auditorPerformanceService;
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

    /// <summary>
    /// Indexes active report catalog metadata into SQLite LlmEmbeddingEntries using qwen3-embedding:0.6b.
    /// Skips unchanged reports whose (ContentHash, Model) already matches.
    /// </summary>
    [HttpPost("catalog-reindex")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ReindexCatalog(CancellationToken ct)
    {
        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var catalogResult = await _executiveReportingService.GetCatalogAsync("Admin", null, includeInactive: false, ct);
        if (catalogResult.IsFailure || catalogResult.Value is null)
        {
            return BadRequest(new { error = catalogResult.Error ?? "خطا در خواندن فهرست گزارش‌ها." });
        }

        var model = _options.EmbeddingModel;
        var existingEntries = await _dbContext.LlmEmbeddingEntries
            .Where(x => x.SourceType == CatalogSourceType && x.Model == model)
            .ToDictionaryAsync(x => x.SourceKey, StringComparer.OrdinalIgnoreCase, ct);

        int indexed = 0, skipped = 0, failed = 0;
        foreach (var report in catalogResult.Value)
        {
            var colLabels = report.Columns is { Count: > 0 }
                ? string.Join("، ", report.Columns.Select(c => c.PersianLabel).Where(l => !string.IsNullOrWhiteSpace(l)).Take(30))
                : string.Empty;
            var docText = $"{report.Title}\n{report.Description}\n{report.Category}\n{colLabels}".Trim();
            var contentHash = ComputeSha256Hex($"cat_v1|{model}|{docText}");

            if (existingEntries.TryGetValue(report.Code, out var existing) &&
                string.Equals(existing.ContentHash, contentHash, StringComparison.Ordinal))
            {
                skipped++;
                continue;
            }

            var embedResult = await _llm.EmbedAsync(docText, ct);
            if (!embedResult.Success || embedResult.Vector.Length == 0)
            {
                failed++;
                continue;
            }

            var normalized = VectorSimilarity.Normalize(embedResult.Vector);
            var blob = VectorSimilarity.ToBytes(normalized);

            if (existing is not null)
            {
                existing.ContentHash = contentHash;
                existing.Dimensions = normalized.Length;
                existing.VectorBlob = blob;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                _dbContext.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
                {
                    SourceType = CatalogSourceType,
                    SourceKey = report.Code,
                    ContentHash = contentHash,
                    Model = model,
                    Dimensions = normalized.Length,
                    VectorBlob = blob,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            indexed++;
        }

        if (indexed > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        return Ok(new { indexed, skipped, failed, model });
    }

    /// <summary>
    /// Performs local CPU cosine-similarity search strictly over reports authorized for the caller's role.
    /// Unauthorized report codes can never leak from LlmEmbeddingEntries.
    /// </summary>
    [HttpPost("catalog-search")]
    [RequireModuleAccess("action_ai_assistant")]
    public async Task<IActionResult> SearchCatalog(
        [FromBody] CatalogSemanticSearchRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new { error = "متن جستجو الزامی است." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var topK = Math.Clamp(request.TopK, 1, 20);
        var userRole = User?.FindFirst(ClaimTypes.Role)?.Value;
        var catalogResult = await _executiveReportingService.GetCatalogAsync(userRole, null, includeInactive: false, ct);
        if (catalogResult.IsFailure || catalogResult.Value is null)
        {
            return BadRequest(new { error = catalogResult.Error ?? "خطا در دریافت گزارش‌های مجاز." });
        }

        var authorizedByCode = catalogResult.Value
            .ToDictionary(r => r.Code, r => r, StringComparer.OrdinalIgnoreCase);
        if (authorizedByCode.Count == 0)
        {
            return Ok(new { results = Array.Empty<object>(), model = _options.EmbeddingModel });
        }

        var queryEmbed = await _llm.EmbedAsync(request.Query.Trim(), ct);
        if (!queryEmbed.Success || queryEmbed.Vector.Length == 0)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس تولید بردار معنایی موقتاً در دسترس نیست."
            });
        }

        var queryVec = VectorSimilarity.Normalize(queryEmbed.Vector);
        var model = _options.EmbeddingModel;
        var stored = await _dbContext.LlmEmbeddingEntries
            .AsNoTracking()
            .Where(x => x.SourceType == CatalogSourceType && x.Model == model)
            .ToListAsync(ct);

        var matches = stored
            .Where(e => authorizedByCode.ContainsKey(e.SourceKey))
            .Select(e =>
            {
                var report = authorizedByCode[e.SourceKey];
                var score = VectorSimilarity.CosineSimilarity(queryVec, VectorSimilarity.FromBytes(e.VectorBlob));
                return new
                {
                    code = report.Code,
                    title = report.Title,
                    description = report.Description,
                    score = Math.Round(score, 4)
                };
            })
            .Where(x => x.score >= MinCatalogSimilarityScore)
            .OrderByDescending(x => x.score)
            .Take(topK)
            .ToList();

        return Ok(new { results = matches, model });
    }

    private const string PivotSuggestionSchemaJson = """
    {
      "type": "object",
      "properties": {
        "supported": { "type": "boolean" },
        "rowFields": { "type": "array", "items": { "type": "string" } },
        "columnField": { "type": ["string", "null"] },
        "values": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "field": { "type": "string" },
              "aggregation": { "type": "string", "enum": ["Count", "CountDistinct", "Sum", "Average", "Min", "Max"] },
              "showAs": { "type": "string", "enum": ["Value", "PercentOfGrandTotal", "PercentOfRowTotal", "PercentOfColumnTotal"] }
            },
            "required": ["field", "aggregation"]
          }
        },
        "filters": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "field": { "type": "string" },
              "values": { "type": "array", "items": { "type": "string" } },
              "dateGranularity": { "type": ["string", "null"], "enum": ["exact", "year", "yearMonth", null] }
            },
            "required": ["field", "values"]
          }
        },
        "explanationFa": { "type": "string" }
      },
      "required": ["supported", "rowFields", "values", "filters", "explanationFa"]
    }
    """;

    /// <summary>
    /// Converts a Persian natural-language reporting request into a strictly allowlist-validated
    /// PivotQueryRequestDto using Ollama's JSON schema format constraint. Never generates or runs SQL.
    /// </summary>
    [HttpPost("suggest-pivot")]
    [RequireModuleAccess("action_ai_nl_reporting")]
    public async Task<IActionResult> SuggestPivot(
        [FromBody] SuggestPivotRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ReportCode) || string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new { error = "کد گزارش و متن درخواست الزامی است." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var userRole = User?.FindFirst(ClaimTypes.Role)?.Value;
        var catalogResult = await _executiveReportingService.GetCatalogAsync(userRole, null, includeInactive: false, ct);
        if (catalogResult.IsFailure || catalogResult.Value is null)
        {
            return BadRequest(new { error = catalogResult.Error ?? "خطا در دریافت فهرست گزارش‌ها." });
        }

        var report = catalogResult.Value.FirstOrDefault(r =>
            string.Equals(r.Code, request.ReportCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (report is null)
        {
            return NotFound(new { error = "گزارش یافت نشد یا دسترسی به آن مجاز نیست." });
        }

        var allowedFields = (report.Columns ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.FieldName))
            .Take(60)
            .Select(c => new
            {
                field = c.FieldName,
                label = c.PersianLabel,
                type = c.DataType
            })
            .ToList();

        var redactedQuery = PiiRedactor.Redact(request.Query.Trim());
        var userPayload = JsonSerializer.Serialize(new
        {
            ALLOWED_FIELDS = allowedFields,
            REQUEST = redactedQuery.RedactedText
        });
        var inputHash = ComputeSha256Hex($"pivot_v1|{report.Code}|{userPayload}");

        const string systemPrompt =
            "You convert Persian tax reporting requests into a strict JSON pivot specification. " +
            "Rules: 1) Use ONLY field names from ALLOWED_FIELDS (or '_row_count' for Count values). Never invent fields or SQL. " +
            "2) Allowed aggregations: Count, CountDistinct, Sum, Average, Min, Max. " +
            "3) If the request cannot be mapped safely, set supported=false and explain briefly in Persian. " +
            "4) Return JSON matching the schema only.";

        using var schemaDoc = JsonDocument.Parse(PivotSuggestionSchemaJson);
        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: userPayload,
            jsonSchemaFormat: schemaDoc.RootElement.Clone(),
            numPredict: 320,
            temperature: 0.0,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "suggest_pivot",
            model: llmResult.Model ?? _options.Model,
            inputHash: inputHash,
            promptSummary: $"{report.Code}: {redactedQuery.RedactedText}",
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        LlmPivotSuggestionRawDto? raw = null;
        try
        {
            raw = JsonSerializer.Deserialize<LlmPivotSuggestionRawDto>(
                llmResult.Content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return Ok(new
            {
                supported = false,
                pivotRequest = (object?)null,
                explanationFa = "خروجی هوش مصنوعی قالب JSON معتبر نداشت.",
                rejectedFields = Array.Empty<string>(),
                model = llmResult.Model ?? _options.Model,
                durationMs = llmResult.DurationMs
            });
        }

        var validated = PivotSuggestionValidator.Validate(raw, report.Columns);
        return Ok(new
        {
            supported = validated.Supported,
            pivotRequest = validated.PivotRequest,
            explanationFa = validated.ExplanationFa,
            rejectedFields = validated.RejectedFields,
            model = llmResult.Model ?? _options.Model,
            durationMs = llmResult.DurationMs
        });
    }

    private const string ColumnMappingSchemaJson = """
    {
      "type": "object",
      "properties": {
        "mappings": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "fieldName": { "type": "string" },
              "suggestedRole": { "type": "string" },
              "confidence": { "type": "number" },
              "reasonFa": { "type": "string" }
            },
            "required": ["fieldName", "suggestedRole", "confidence", "reasonFa"]
          }
        }
      },
      "required": ["mappings"]
    }
    """;

    /// <summary>
    /// Hybrid semantic column header mapper: runs deterministic SemanticAuditFieldMapper first
    /// and sends ONLY unmapped headers (with optional redacted sample) to local Ollama.
    /// Returns human-confirmation-only suggestions.
    /// </summary>
    [HttpPost("suggest-column-mapping")]
    [RequireModuleAccess("action_ai_nl_reporting")]
    public async Task<IActionResult> SuggestColumnMapping(
        [FromBody] SuggestColumnMappingRequest request,
        CancellationToken ct)
    {
        if (request?.Columns is null || request.Columns.Count == 0)
        {
            return BadRequest(new { error = "حداقل یک ستون برای پیشنهاد نگاشت الزامی است." });
        }

        if (request.Columns.Count > 60)
        {
            return BadRequest(new { error = "حداکثر ۶۰ ستون در هر درخواست مجاز است." });
        }

        var datasetColumns = request.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.FieldName))
            .Select(c => new CustomDatasetColumnDto
            {
                FieldName = c.FieldName.Trim(),
                OriginalHeader = c.Header?.Trim() ?? string.Empty,
                PersianLabel = c.Header?.Trim() ?? string.Empty
            })
            .ToList();

        var mapper = SemanticAuditFieldMapper.FromColumns(datasetColumns);
        var deterministic = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void Register(string? field, string role)
        {
            if (!string.IsNullOrWhiteSpace(field) && !deterministic.ContainsKey(field))
                deterministic[field] = role;
        }

        Register(mapper.AuditorNameField, "auditor_name");
        Register(mapper.AuditorNationalIdField, "auditor_national_id");
        Register(mapper.SupervisorNameField, "supervisor_name");
        Register(mapper.SupervisorNationalIdField, "supervisor_national_id");
        Register(mapper.TaxpayerTinField, "taxpayer_tin");
        Register(mapper.OfficeNameField, "office_name");
        Register(mapper.TaxSourceField, "tax_source");
        Register(mapper.CaseTypeField, "case_type");
        Register(mapper.DeclaredTaxField, "declared_tax");
        Register(mapper.AssessedTaxField, "assessed_tax");
        Register(mapper.FinalTaxField, "final_tax");
        Register(mapper.AssignmentDateField, "assignment_date");
        Register(mapper.NoticeDateField, "notice_date");
        Register(mapper.FinalNoticeDateField, "final_notice_date");
        Register(mapper.RiskLevelField, "risk_level");
        Register(mapper.AuditStatusField, "audit_status");
        Register(mapper.CurrentStatusField, "current_status");
        Register(mapper.DeclarationIdField, "declaration_id");
        Register(mapper.ImportanceTypeField, "importance_type");
        Register(mapper.FinalizationSourceField, "finalization_source");

        var merged = deterministic
            .Select(kv => new ColumnMappingResultItem(
                FieldName: kv.Key,
                SuggestedRole: kv.Value,
                Confidence: 1.0,
                Source: "deterministic",
                ReasonFa: "تشخیص قطعی بر اساس قوانین سامانه"))
            .ToList();

        var unmapped = request.Columns
            .Where(c => !string.IsNullOrWhiteSpace(c.FieldName) && !deterministic.ContainsKey(c.FieldName.Trim()))
            .Take(30)
            .Select(c => new
            {
                fieldName = c.FieldName.Trim(),
                header = c.Header?.Trim() ?? string.Empty,
                sample = string.IsNullOrWhiteSpace(c.Sample) ? null : PiiRedactor.Redact(c.Sample.Trim()).RedactedText
            })
            .ToList();

        if (unmapped.Count == 0)
        {
            return Ok(new
            {
                mappings = merged,
                deterministicCount = merged.Count,
                llmSuggestedCount = 0,
                model = _options.Model,
                durationMs = 0L
            });
        }

        if (!_options.Enabled)
        {
            return Ok(new
            {
                mappings = merged,
                deterministicCount = merged.Count,
                llmSuggestedCount = 0,
                model = _options.Model,
                durationMs = 0L
            });
        }

        var userPayload = JsonSerializer.Serialize(new
        {
            ALLOWED_ROLES = ColumnMappingSuggestionValidator.AllowedRoles.OrderBy(x => x).ToArray(),
            UNMAPPED_COLUMNS = unmapped
        });
        var inputHash = ComputeSha256Hex($"colmap_v1|{userPayload}");

        const string systemPrompt =
            "Map unmapped Persian Excel/SQL column headers to the best semantic role from ALLOWED_ROLES. " +
            "Use 'unknown' if confidence is below 0.6. Do not invent role names. Return JSON only.";

        using var schemaDoc = JsonDocument.Parse(ColumnMappingSchemaJson);
        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: userPayload,
            jsonSchemaFormat: schemaDoc.RootElement.Clone(),
            numPredict: 320,
            temperature: 0.0,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "suggest_column_mapping",
            model: llmResult.Model ?? _options.Model,
            inputHash: inputHash,
            promptSummary: $"Unmapped columns: {unmapped.Count}",
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        var llmSuggestions = new List<ColumnMappingResultItem>();
        if (llmResult.Success)
        {
            try
            {
                var raw = JsonSerializer.Deserialize<LlmColumnMappingRawResponseDto>(
                    llmResult.Content,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var unmappedSet = unmapped.Select(u => u.fieldName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                llmSuggestions = ColumnMappingSuggestionValidator.Validate(raw, unmappedSet);
            }
            catch (JsonException)
            {
                // Keep deterministic results intact if LLM output could not be parsed
            }
        }

        merged.AddRange(llmSuggestions);
        return Ok(new
        {
            mappings = merged,
            deterministicCount = deterministic.Count,
            llmSuggestedCount = llmSuggestions.Count,
            model = llmResult.Model ?? _options.Model,
            durationMs = llmResult.DurationMs
        });
    }

    /// <summary>
    /// Chunks and embeds an approved regulatory document or circular (e.g., Articles 242/243 ق.م.م)
    /// into SQLite LlmEmbeddingEntries for offline retrieval-first RAG. Skips unchanged chunks.
    /// </summary>
    [HttpPost("rag/index-document")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RagIndexDocument(
        [FromBody] RagIndexDocumentRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.DocId) || string.IsNullOrWhiteSpace(request.Title) || request.Pages is null || request.Pages.Count == 0)
        {
            return BadRequest(new { error = "شناسه سند، عنوان و حداقل یک صفحه/بخش الزامی است." });
        }

        if (request.Pages.Count > 100)
        {
            return BadRequest(new { error = "حداکثر ۱۰۰ صفحه در هر درخواست نمایه‌سازی مجاز است." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var model = _options.EmbeddingModel;
        var docId = request.DocId.Trim();
        var title = request.Title.Trim();
        var existingEntries = await _dbContext.LlmEmbeddingEntries
            .Where(x => x.SourceType == LegalCircularSourceType && x.Model == model && x.SourceKey.StartsWith(docId + "#"))
            .ToDictionaryAsync(x => x.SourceKey, StringComparer.OrdinalIgnoreCase, ct);

        int indexed = 0, skipped = 0, failed = 0;
        for (var pIdx = 0; pIdx < request.Pages.Count; pIdx++)
        {
            var page = request.Pages[pIdx];
            var baseLabel = string.IsNullOrWhiteSpace(page.Label) ? $"صفحه {pIdx + 1}" : page.Label.Trim();
            var chunks = LlmLegalChunker.Chunk(page.Text, baseLabel);

            foreach (var chunk in chunks)
            {
                var sourceKey = $"{docId}#{pIdx + 1}#{chunk.Index}";
                var contentHash = ComputeSha256Hex($"rag_v1|{model}|{title}|{chunk.ClauseLabel}|{chunk.Text}");

                if (existingEntries.TryGetValue(sourceKey, out var existing) &&
                    string.Equals(existing.ContentHash, contentHash, StringComparison.Ordinal))
                {
                    skipped++;
                    continue;
                }

                var embedResult = await _llm.EmbedAsync($"{title}\n{chunk.ClauseLabel}\n{chunk.Text}", ct);
                if (!embedResult.Success || embedResult.Vector.Length == 0)
                {
                    failed++;
                    continue;
                }

                var normalized = VectorSimilarity.Normalize(embedResult.Vector);
                var blob = VectorSimilarity.ToBytes(normalized);
                var excerpt = chunk.Text.Length > 1950 ? chunk.Text[..1950] : chunk.Text;

                if (existing is not null)
                {
                    existing.ContentHash = contentHash;
                    existing.Dimensions = normalized.Length;
                    existing.VectorBlob = blob;
                    existing.Title = title;
                    existing.ClauseLabel = chunk.ClauseLabel;
                    existing.TextExcerpt = excerpt;
                    existing.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    _dbContext.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
                    {
                        SourceType = LegalCircularSourceType,
                        SourceKey = sourceKey,
                        ContentHash = contentHash,
                        Model = model,
                        Dimensions = normalized.Length,
                        VectorBlob = blob,
                        Title = title,
                        ClauseLabel = chunk.ClauseLabel,
                        TextExcerpt = excerpt,
                        UpdatedAt = DateTime.UtcNow
                    });
                }

                indexed++;
            }
        }

        if (indexed > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        return Ok(new { indexed, skipped, failed, model });
    }

    /// <summary>
    /// Retrieval-first local RAG over indexed tax laws/circulars.
    /// Always returns exact source citations first; calls qwen3:14b only when summarize=true.
    /// </summary>
    [HttpPost("rag/search")]
    [RequireModuleAccess("action_ai_assistant")]
    public async Task<IActionResult> RagSearch(
        [FromBody] RagSearchRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new { error = "متن پرسش الزامی است." });
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var topK = Math.Clamp(request.TopK, 1, 8);
        var queryEmbed = await _llm.EmbedAsync(request.Query.Trim(), ct);
        if (!queryEmbed.Success || queryEmbed.Vector.Length == 0)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس تولید بردار معنایی موقتاً در دسترس نیست."
            });
        }

        var queryVec = VectorSimilarity.Normalize(queryEmbed.Vector);
        var embedModel = _options.EmbeddingModel;
        var stored = await _dbContext.LlmEmbeddingEntries
            .AsNoTracking()
            .Where(x => x.SourceType == LegalCircularSourceType && x.Model == embedModel)
            .ToListAsync(ct);

        var citations = stored
            .Select(e => new
            {
                sourceKey = e.SourceKey,
                title = e.Title ?? string.Empty,
                clauseLabel = e.ClauseLabel ?? string.Empty,
                excerpt = e.TextExcerpt ?? string.Empty,
                score = Math.Round(VectorSimilarity.CosineSimilarity(queryVec, VectorSimilarity.FromBytes(e.VectorBlob)), 4)
            })
            .Where(x => x.score >= MinRagSimilarityScore)
            .OrderByDescending(x => x.score)
            .Take(topK)
            .ToList();

        if (!request.Summarize || citations.Count == 0)
        {
            return Ok(new
            {
                citations,
                answer = (string?)null,
                warningUnmatchedNumbers = Array.Empty<string>(),
                embeddingModel = embedModel,
                chatModel = (string?)null,
                durationMs = 0L
            });
        }

        var contextText = string.Join(
            "\n\n",
            citations.Select((c, idx) => $"[{idx + 1}] {c.title} ({c.clauseLabel}):\n{c.excerpt}"));
        var userPrompt = $"پرسش:\n{request.Query.Trim()}\n\nمستندات بازیابی‌شده:\n{contextText}";
        var inputHash = ComputeSha256Hex($"rag_ans_v1|{request.Query.Trim()}|{contextText}");

        const string systemPrompt =
            "شما مشاور حقوقی مالیاتی هستید. صرفاً بر اساس «مستندات بازیابی‌شده» زیر، پرسش را در ۲ تا ۴ جمله رسمی فارسی پاسخ دهید. " +
            "قوانین الزامی: ۱) به شماره منبع (مانند [1]) ارجاع دهید. " +
            "۲) هیچ ماده قانونی، عدد یا حکمی خارج از مستندات اضافه نکنید. " +
            "۳) اگر پاسخ در مستندات وجود ندارد، صراحتاً اعلام کنید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: userPrompt,
            numPredict: 260,
            temperature: 0.1,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "rag_answer",
            model: llmResult.Model ?? _options.Model,
            inputHash: inputHash,
            promptSummary: request.Query.Trim(),
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        if (!llmResult.Success)
        {
            return Ok(new
            {
                citations,
                answer = (string?)null,
                warningUnmatchedNumbers = Array.Empty<string>(),
                embeddingModel = embedModel,
                chatModel = _options.Model,
                durationMs = llmResult.DurationMs,
                summarizeError = "خلاصه‌سازی موقتاً در دسترس نیست؛ مستندات اصلی در بالا نمایش داده شده‌اند."
            });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, contextText);
        return Ok(new
        {
            citations,
            answer = llmResult.Content,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            embeddingModel = embedModel,
            chatModel = llmResult.Model ?? _options.Model,
            durationMs = llmResult.DurationMs
        });
    }

    /// <summary>
    /// Generates a short Persian 360-degree coaching paragraph grounded strictly in the deterministic
    /// SRS scorecard from IAuditorPerformanceService. Cached in LlmInteractionLogs by input hash.
    /// </summary>
    [HttpPost("auditor-coaching")]
    [RequireModuleAccess("action_ai_draft_narrative")]
    public async Task<IActionResult> AuditorCoaching(
        [FromBody] AuditorCoachingRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.AuditorName))
        {
            return BadRequest(new { error = "نام حسابرس، سرممیز یا اداره الزامی است." });
        }

        var scorecardResult = await _auditorPerformanceService.GetAuditorSrsScorecardAsync(
            request.AuditorName.Trim(),
            request.FiscalYear,
            request.ReportCode,
            ct,
            request.GroupBy,
            request.ShamsiYear,
            request.ShamsiMonth);

        if (scorecardResult.IsFailure || scorecardResult.Value is null)
        {
            return NotFound(new { error = scorecardResult.Error ?? "کارنامه عملکرد یافت نشد." });
        }

        var sc = scorecardResult.Value;
        var topPositive = sc.Indicators
            .Where(i => !i.IsNegative && i.TotalPoints > 0)
            .OrderByDescending(i => i.TotalPoints)
            .Take(3)
            .Select(i => $"{i.IndicatorCode} ({i.IndicatorTitle}): +{i.TotalPoints}")
            .ToList();
        var topNegative = sc.Indicators
            .Where(i => i.IsNegative && i.TotalPoints < 0)
            .OrderBy(i => i.TotalPoints)
            .Take(3)
            .Select(i => $"{i.IndicatorCode} ({i.IndicatorTitle}): {i.TotalPoints}")
            .ToList();

        var facts =
            $"دوره: {sc.PeriodLabelFa ?? "کل دوره"}\n" +
            $"تعداد پرونده: {sc.TotalCases}\n" +
            $"امتیاز کل: {sc.TotalScore}\n" +
            $"امتیازات مثبت: {sc.TotalPositivePoints}\n" +
            $"کسورات منفی: {sc.TotalNegativeDeductions}\n" +
            $"رتبه استانی: {sc.ProvincialRank}\n" +
            $"سطح عملکرد: {sc.PerformanceTier} ({sc.TierTitleFa})\n" +
            $"نقاط قوت: {(topPositive.Count > 0 ? string.Join("، ", topPositive) : "-")}\n" +
            $"موارد نیازمند بهبود: {(topNegative.Count > 0 ? string.Join("، ", topNegative) : "-")}";

        var model = _options.Model;
        var inputHash = ComputeSha256Hex($"coaching_v1|{model}|{sc.AuditorName}|{facts}");

        var cached = await TryGetCachedResponseAsync("auditor_coaching", inputHash, model, ct);
        if (!string.IsNullOrWhiteSpace(cached))
        {
            var cachedFidelity = NumericFidelityValidator.Validate(cached, facts);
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
            "شما مشاور ارشد ارزیابی عملکرد اداره کل امور مالیاتی هستید. " +
            "بر اساس آمار کارنامه زیر یک بند کوتاه، حرفه‌ای و سازنده فارسی (حداکثر ۱۲۰ کلمه) شامل نقاط قوت و اولویت بهبود بنویسید. " +
            "قوانین الزامی: ۱) فقط از اعداد و شاخص‌های موجود در ورودی استفاده کنید و هیچ امتیاز یا عددی محاسبه یا اضافه نکنید. " +
            "۲) فقط متن نهایی پاراگراف را برگردانید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: facts,
            numPredict: 260,
            temperature: 0.15,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "auditor_coaching",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: facts,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct,
            cachedResponse: llmResult.Success ? llmResult.Content : null);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, facts);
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
    /// Extracts structured metadata candidates from a Tax Refund supporting PDF using PdfPig
    /// and local Ollama qwen3:14b. Never auto-saves or modifies database records.
    /// </summary>
    [HttpPost("extract-document-metadata")]
    public async Task<IActionResult> ExtractDocumentMetadata(
        [FromBody] ExtractDocumentMetadataRequest request,
        CancellationToken ct)
    {
        if (request == null || request.CaseId == Guid.Empty || request.DocumentId == Guid.Empty)
        {
            return BadRequest(new { error = "شناسه پرونده و سند الزامی است." });
        }

        var streamResult = await _taxRefundService.GetDocumentStreamAsync(request.CaseId, request.DocumentId, ct);
        if (streamResult.IsFailure)
        {
            return NotFound(new { error = streamResult.Error ?? "سند پیوست یافت نشد." });
        }

        DocumentTextExtractionResult extracted;
        await using (streamResult.Value.Stream)
        {
            extracted = RefundDocumentTextExtractor.ExtractFromStream(streamResult.Value.Stream);
        }

        if (extracted.LooksScanned)
        {
            var warnings = new List<string>();
            if (!string.IsNullOrWhiteSpace(extracted.Warning))
            {
                warnings.Add(extracted.Warning);
            }

            return Ok(new ExtractedDocumentMetadataDto(
                LetterNumber: null,
                IssueDateJalali: null,
                IssuingAuthority: null,
                AmountRials: null,
                DocumentTypeSuggestion: null,
                ShortSummary: null,
                PageCount: extracted.PageCount,
                LooksScanned: true,
                Warnings: warnings,
                Model: null,
                DurationMs: 0,
                ExtractedByLlm: false));
        }

        if (!_options.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
            });
        }

        var redactedText = PiiRedactor.Redact(extracted.Text).RedactedText;
        var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3:14b" : _options.Model;
        var inputHash = ComputeSha256Hex($"doc_meta:v1:{model}:{request.DocumentId}:{redactedText}");

        const string systemPrompt =
            "شما استخراج‌کننده دقیق فراداده از اسناد رسمی اداره کل امور مالیاتی هستید. " +
            "فقط یک شیء JSON معتبر بدون هیچ متن اضافه برگردانید با این کلیدها: " +
            "{\"letterNumber\": string|null, \"issueDateJalali\": string|null, \"issuingAuthority\": string|null, \"amountRials\": number|null, \"documentTypeSuggestion\": string|null, \"shortSummary\": string|null}. " +
            "قوانین الزامی: ۱) اگر مقداری در متن وجود ندارد null قرار دهید. ۲) هیچ عدد یا تاریخ جدیدی اختراع نکنید. ۳) shortSummary حداکثر دو جمله کوتاه فارسی باشد.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: redactedText,
            numPredict: 260,
            temperature: 0.0,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "extract_document_metadata",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: $"case={request.CaseId} doc={request.DocumentId} pages={extracted.PageCount} chars={extracted.Text.Length}",
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct);

        if (!llmResult.Success)
        {
            var message = llmResult.Error == "LLM_BUSY"
                ? "سرویس هوش مصنوعی موقتاً مشغول است؛ لطفاً چند لحظه بعد تلاش کنید."
                : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = message });
        }

        var warningsList = new List<string>();
        string? letterNumber = null;
        string? issueDateJalali = null;
        string? issuingAuthority = null;
        long? amountRials = null;
        string? documentTypeSuggestion = null;
        string? shortSummary = null;

        try
        {
            var cleanedJson = StripCodeFences(llmResult.Content);
            using var jsonDoc = JsonDocument.Parse(cleanedJson);
            var root = jsonDoc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                letterNumber = GetOptionalString(root, "letterNumber");
                issueDateJalali = GetOptionalString(root, "issueDateJalali");
                issuingAuthority = GetOptionalString(root, "issuingAuthority");
                documentTypeSuggestion = GetOptionalString(root, "documentTypeSuggestion");
                shortSummary = GetOptionalString(root, "shortSummary");

                if (root.TryGetProperty("amountRials", out var amtEl))
                {
                    if (amtEl.ValueKind == JsonValueKind.Number && amtEl.TryGetInt64(out var amt))
                    {
                        amountRials = amt;
                    }
                    else if (amtEl.ValueKind == JsonValueKind.String && long.TryParse(amtEl.GetString()?.Replace(",", ""), out var parsedAmt))
                    {
                        amountRials = parsedAmt;
                    }
                }
            }
            else
            {
                warningsList.Add("پاسخ هوش مصنوعی ساختار JSON معتبر نداشت.");
            }
        }
        catch (JsonException)
        {
            warningsList.Add("تحلیل ساختار JSON پاسخ هوش مصنوعی ناموفق بود؛ لطفاً دوباره تلاش کنید.");
        }

        // Numeric fidelity check against extracted PDF text
        var candidateNumbersText = string.Join(" ", new[]
        {
            letterNumber,
            issueDateJalali,
            amountRials?.ToString()
        }.Where(s => !string.IsNullOrWhiteSpace(s)));

        if (!string.IsNullOrWhiteSpace(candidateNumbersText))
        {
            var fidelity = NumericFidelityValidator.Validate(candidateNumbersText, extracted.Text);
            if (fidelity.UnmatchedNumbers.Count > 0)
            {
                warningsList.Add($"مقادیر عددی نیازمند تطبیق دستی با متن سند: {string.Join("، ", fidelity.UnmatchedNumbers)}");
            }
        }

        return Ok(new ExtractedDocumentMetadataDto(
            LetterNumber: letterNumber,
            IssueDateJalali: issueDateJalali,
            IssuingAuthority: issuingAuthority,
            AmountRials: amountRials,
            DocumentTypeSuggestion: documentTypeSuggestion,
            ShortSummary: shortSummary,
            PageCount: extracted.PageCount,
            LooksScanned: false,
            Warnings: warningsList,
            Model: llmResult.Model ?? model,
            DurationMs: llmResult.DurationMs,
            ExtractedByLlm: true));
    }

    /// <summary>
    /// Hybrid Tax Debt credit/offset classifier. Deterministic regex matches bypass the LLM completely;
    /// only deduplicated unclassified descriptions are sent to local qwen3:14b as advisory suggestions.
    /// </summary>
    [HttpPost("tax-debt/classify-credits")]
    public async Task<IActionResult> ClassifyTaxDebtCredits(
        [FromBody] ClassifyTaxDebtCreditsRequest request,
        CancellationToken ct)
    {
        if (request?.Items == null || request.Items.Count == 0)
        {
            return BadRequest(new { error = "فهرست ردیف‌ها خالی است." });
        }

        var results = new List<CreditClassificationResultItemDto>();
        var unclassifiedUnique = new Dictionary<string, CreditClassificationCandidateDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in request.Items)
        {
            var key = TaxDebtLlmClassifier.BuildCreditKey(item.TxnType, item.Desc);
            var (matched, cat, reason) = TaxDebtLlmClassifier.MatchDeterministicCreditRule(
                item.TxnType, item.Desc, item.SettleMark, item.SettleDate);

            if (matched)
            {
                results.Add(new CreditClassificationResultItemDto(
                    Key: key,
                    TxnType: item.TxnType,
                    Desc: item.Desc,
                    SuggestedCategory: cat,
                    Confidence: 1.0,
                    Source: "deterministic",
                    ReasonFa: reason));
            }
            else if (!unclassifiedUnique.ContainsKey(key)
                     && unclassifiedUnique.Count < TaxDebtLlmClassifier.MaxUnclassifiedCreditsPerBatch)
            {
                unclassifiedUnique[key] = item;
            }
        }

        var deterministicCount = results.Count;
        var llmCount = 0;
        long durationMs = 0;
        string? usedModel = null;

        if (unclassifiedUnique.Count > 0)
        {
            if (!_options.Enabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
                });
            }

            var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3:14b" : _options.Model;
            usedModel = model;

            var payloadLines = unclassifiedUnique.Select(kv => new
            {
                key = kv.Key,
                txnType = PiiRedactor.Redact(kv.Value.TxnType ?? string.Empty).RedactedText,
                desc = PiiRedactor.Redact(kv.Value.Desc ?? string.Empty).RedactedText
            }).ToList();

            var userPrompt = JsonSerializer.Serialize(new { items = payloadLines });
            var inputHash = ComputeSha256Hex($"td_credit:v1:{model}:{userPrompt}");

            const string systemPrompt =
                "شما تحلیل‌گر حسابداری مالیاتی هستید. برای هر مورد فقط یکی از دو دسته 'payment' (پرداخت نقدی/بانکی/تسویه واقعی) یا 'offset' (تهاتر/تعدیل/تخصیص مجدد/سایر) را پیشنهاد دهید. " +
                "فقط JSON معتبر با ساختار زیر برگردانید: {\"items\": [{\"key\": string, \"category\": \"payment\"|\"offset\", \"confidence\": number, \"reasonFa\": string}]}.";

            var llmResult = await _llm.ChatAsync(
                systemPrompt: systemPrompt,
                userPrompt: userPrompt,
                numPredict: 450,
                temperature: 0.0,
                think: false,
                ct: ct);

            durationMs = llmResult.DurationMs;
            usedModel = llmResult.Model ?? model;

            await TryLogInteractionAsync(
                featureKey: "tax_debt_classify_credits",
                model: usedModel,
                inputHash: inputHash,
                promptSummary: $"det={deterministicCount} unclass={unclassifiedUnique.Count}",
                durationMs: durationMs,
                succeeded: llmResult.Success,
                errorCode: llmResult.Error,
                ct: ct);

            if (!llmResult.Success)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    error = llmResult.Error == "LLM_BUSY"
                        ? "سرویس هوش مصنوعی موقتاً مشغول است."
                        : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست."
                });
            }

            var parsed = TaxDebtLlmClassifier.ParseCreditSuggestions(llmResult.Content);
            foreach (var kv in unclassifiedUnique)
            {
                if (parsed.TryGetValue(kv.Key, out var suggestion))
                {
                    results.Add(new CreditClassificationResultItemDto(
                        kv.Key, kv.Value.TxnType, kv.Value.Desc,
                        suggestion.Category, suggestion.Confidence, "llm", suggestion.ReasonFa));
                    llmCount++;
                }
            }
        }

        return Ok(new
        {
            items = results,
            deterministicCount,
            llmSuggestedCount = llmCount,
            uniqueUnclassifiedCount = unclassifiedUnique.Count,
            model = usedModel,
            durationMs
        });
    }

    /// <summary>
    /// 18-field canonical Tax Statement SQL/Excel column mapping fallback.
    /// Deterministic alias matches bypass the LLM completely; LLM suggestions are allowlist-validated.
    /// </summary>
    [HttpPost("tax-debt/suggest-sql-mapping")]
    public async Task<IActionResult> SuggestTaxDebtSqlMapping(
        [FromBody] SuggestTaxDebtSqlMappingRequest request,
        CancellationToken ct)
    {
        if (request?.Columns == null || request.Columns.Count == 0)
        {
            return BadRequest(new { error = "فهرست ستون‌ها خالی است." });
        }

        var mappings = new List<TaxStatementSqlMappingResultItemDto>();
        var unmapped = new List<TaxStatementSqlMappingCandidateDto>();

        foreach (var col in request.Columns)
        {
            var (matched, canonicalField) = TaxDebtLlmClassifier.MatchDeterministicSqlColumn(col.ColumnName);
            if (matched)
            {
                mappings.Add(new TaxStatementSqlMappingResultItemDto(
                    col.ColumnName, canonicalField, 1.0, "deterministic", "تطبیق قطعی با نام استاندارد ستون"));
            }
            else if (unmapped.Count < TaxDebtLlmClassifier.MaxUnmappedColumnsPerBatch)
            {
                unmapped.Add(col);
            }
        }

        var deterministicCount = mappings.Count;
        var llmCount = 0;
        var rejectedColumns = new List<string>();
        long durationMs = 0;
        string? usedModel = null;

        if (unmapped.Count > 0)
        {
            if (!_options.Enabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    error = "سرویس هوش مصنوعی محلی در حال حاضر غیرفعال است."
                });
            }

            var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3:14b" : _options.Model;
            usedModel = model;
            var allowedCols = unmapped.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var payload = unmapped.Select(c => new
            {
                columnName = c.ColumnName,
                sample = string.IsNullOrWhiteSpace(c.Sample) ? null : PiiRedactor.Redact(c.Sample).RedactedText
            }).ToList();

            var userPrompt = JsonSerializer.Serialize(new
            {
                allowedTargetFields = TaxDebtLlmClassifier.CanonicalSqlFields.Keys,
                columns = payload
            });
            var inputHash = ComputeSha256Hex($"td_sqlmap:v1:{model}:{userPrompt}");

            const string systemPrompt =
                "شما متخصص نگاشت ستون‌های صورت وضعیت مالیاتی به ۱۸ فیلد استاندارد هستید. " +
                "هر ستون را فقط به یکی از کلیدهای allowedTargetFields نگاشت کنید و اگر تطبیق معتبری نیست آن را نادیده بگیرید. " +
                "فقط JSON معتبر با ساختار زیر برگردانید: {\"mappings\": [{\"columnName\": string, \"suggestedField\": string, \"confidence\": number, \"reasonFa\": string}]}.";

            var llmResult = await _llm.ChatAsync(
                systemPrompt: systemPrompt,
                userPrompt: userPrompt,
                numPredict: 450,
                temperature: 0.0,
                think: false,
                ct: ct);

            durationMs = llmResult.DurationMs;
            usedModel = llmResult.Model ?? model;

            await TryLogInteractionAsync(
                featureKey: "tax_debt_sql_mapping",
                model: usedModel,
                inputHash: inputHash,
                promptSummary: $"det={deterministicCount} unmapped={unmapped.Count}",
                durationMs: durationMs,
                succeeded: llmResult.Success,
                errorCode: llmResult.Error,
                ct: ct);

            if (!llmResult.Success)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    error = llmResult.Error == "LLM_BUSY"
                        ? "سرویس هوش مصنوعی موقتاً مشغول است."
                        : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست."
                });
            }

            var (accepted, rejected) = TaxDebtLlmClassifier.ParseSqlMappingSuggestions(llmResult.Content, allowedCols);
            mappings.AddRange(accepted);
            rejectedColumns.AddRange(rejected);
            llmCount = accepted.Count;
        }

        return Ok(new
        {
            mappings,
            deterministicCount,
            llmSuggestedCount = llmCount,
            rejectedColumns,
            model = usedModel,
            durationMs
        });
    }

    /// <summary>
    /// Read-only pre-finalization anomaly briefing for a PayrollCycle grounded in live DB counts
    /// and active PayrollValidationRules. Never mutates cycle or department statuses.
    /// </summary>
    [HttpPost("payroll/cycle-briefing")]
    public async Task<IActionResult> GetPayrollCycleBriefing(
        [FromBody] PayrollCycleBriefingRequest request,
        CancellationToken ct)
    {
        if (request == null || request.CycleId == Guid.Empty)
        {
            return BadRequest(new { error = "شناسه دوره حقوق و اضافه کار نامعتبر است." });
        }

        var cycle = await _dbContext.PayrollCycles
            .AsNoTracking()
            .Include(c => c.DepartmentEntries)
            .FirstOrDefaultAsync(c => c.Id == request.CycleId, ct);

        if (cycle == null)
        {
            return NotFound(new { error = "دوره حقوق و اضافه کار یافت نشد." });
        }

        var rules = await _dbContext.PayrollValidationRules
            .AsNoTracking()
            .OrderByDescending(r => r.UpdatedAt)
            .FirstOrDefaultAsync(ct) ?? PayrollValidationRules.CreateDefault();

        var totalDepts = cycle.DepartmentEntries.Count;
        var pendingCount = cycle.DepartmentEntries.Count(d => d.Status == PayrollDepartmentStatus.Pending);
        var approvedCount = cycle.DepartmentEntries.Count(d => d.Status == PayrollDepartmentStatus.Approved);
        var rejectedCount = cycle.DepartmentEntries.Count(d => !string.IsNullOrWhiteSpace(d.RejectionReason));
        var otherCount = Math.Max(0, totalDepts - pendingCount - approvedCount);

        var facts =
            $"دوره: {cycle.Title} ({cycle.FiscalYear}/{cycle.FiscalMonth:00}) - وضعیت: {cycle.Status}\n" +
            $"تعداد کل ادارات: {totalDepts} | تاییدشده: {approvedCount} | در انتظار ارسال: {pendingCount} | سایر وضعیت‌ها: {otherCount} | دارای یادداشت رد/اصلاح: {rejectedCount}\n" +
            $"قوانین فعال: سقف اضافه کار استاندارد {rules.MaxOvertimeHoursStandard} ساعت، سقف مشاغل کارگری {rules.MaxOvertimeHoursLabor} ساعت، سقف درصد رفاهی {rules.MaxWelfarePercentage} درصد.";

        var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3:14b" : _options.Model;
        var inputHash = ComputeSha256Hex($"payroll_brief:v1:{model}:{facts}");

        var cached = await TryGetCachedResponseAsync("payroll_cycle_briefing", inputHash, model, ct);
        if (cached != null)
        {
            var cachedFidelity = NumericFidelityValidator.Validate(cached, facts);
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
            "شما مشاور کنترل پیش از نهایی‌سازی حقوق و اضافه کار هستید. " +
            "بر اساس آمار زیر یک گزارش کوتاه فارسی (حداکثر ۱۲۰ کلمه) درباره آمادگی نهایی‌سازی و موارد نیازمند بررسی بنویسید. " +
            "قوانین الزامی: ۱) فقط از اعداد ورودی استفاده کنید و هیچ عدد جدیدی نسازید. ۲) هیچ تغییر وضعیتی را به عنوان انجام‌شده اعلام نکنید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: facts,
            numPredict: 260,
            temperature: 0.1,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "payroll_cycle_briefing",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: facts,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct,
            cachedResponse: llmResult.Success ? llmResult.Content : null);

        if (!llmResult.Success)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = llmResult.Error == "LLM_BUSY"
                    ? "سرویس هوش مصنوعی موقتاً مشغول است."
                    : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست."
            });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, facts);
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
    /// Answers Persian questions about the currently active PayrollValidationRules.
    /// Grounded strictly in authoritative DB rule values; never modifies rules or cycles.
    /// </summary>
    [HttpPost("payroll/rule-qa")]
    public async Task<IActionResult> AskPayrollRuleQuestion(
        [FromBody] PayrollRuleQaRequest request,
        CancellationToken ct)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new { error = "متن پرسش الزامی است." });
        }

        var rules = await _dbContext.PayrollValidationRules
            .AsNoTracking()
            .OrderByDescending(r => r.UpdatedAt)
            .FirstOrDefaultAsync(ct) ?? PayrollValidationRules.CreateDefault();

        var ruleFacts =
            $"سقف اضافه کار استاندارد: {rules.MaxOvertimeHoursStandard} ساعت\n" +
            $"سقف اضافه کار مشاغل کارگری: {rules.MaxOvertimeHoursLabor} ساعت\n" +
            $"آستانه حداقل اضافه کار فعال است: {(rules.EnableMinOvertimeThreshold ? $"بله ({rules.MinOvertimeHoursThreshold} ساعت)" : "خیر")}\n" +
            $"اجبار به عدد صحیح برای اضافه کار: {(rules.RequireIntegerOvertime ? "بله" : "خیر")}\n" +
            $"سقف درصد رفاهی مجاز: {rules.MaxWelfarePercentage} درصد\n" +
            $"آستانه حداقل درصد رفاهی فعال است: {(rules.EnableMinWelfareThreshold ? $"بله ({rules.MinWelfarePercentageThreshold} درصد)" : "خیر")}";

        var redactedQuestion = PiiRedactor.Redact(request.Question.Trim()).RedactedText;
        var userPrompt = $"قوانین معتبر فعلی:\n{ruleFacts}\n\nپرسش کاربر:\n{redactedQuestion}";

        var model = string.IsNullOrWhiteSpace(_options.Model) ? "qwen3:14b" : _options.Model;
        var inputHash = ComputeSha256Hex($"payroll_rule_qa:v1:{model}:{userPrompt}");

        var cached = await TryGetCachedResponseAsync("payroll_rule_qa", inputHash, model, ct);
        if (cached != null)
        {
            var cachedFidelity = NumericFidelityValidator.Validate(cached, ruleFacts + " " + redactedQuestion);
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
            "شما راهنمای قوانین اعتبارسنجی حقوق و اضافه کار هستید. فقط بر اساس قوانین معتبر فعلی به پرسش کاربر پاسخ کوتاه و دقیق فارسی (حداکثر ۱۰۰ کلمه) بدهید. " +
            "هیچ عددی را تغییر ندهید یا قانون جدیدی اضافه نکنید.";

        var llmResult = await _llm.ChatAsync(
            systemPrompt: systemPrompt,
            userPrompt: userPrompt,
            numPredict: 220,
            temperature: 0.0,
            think: false,
            ct: ct);

        await TryLogInteractionAsync(
            featureKey: "payroll_rule_qa",
            model: llmResult.Model ?? model,
            inputHash: inputHash,
            promptSummary: redactedQuestion,
            durationMs: llmResult.DurationMs,
            succeeded: llmResult.Success,
            errorCode: llmResult.Error,
            ct: ct,
            cachedResponse: llmResult.Success ? llmResult.Content : null);

        if (!llmResult.Success)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = llmResult.Error == "LLM_BUSY"
                    ? "سرویس هوش مصنوعی موقتاً مشغول است."
                    : "سرویس هوش مصنوعی محلی موقتاً در دسترس نیست."
            });
        }

        var fidelity = NumericFidelityValidator.Validate(llmResult.Content, ruleFacts + " " + redactedQuestion);
        return Ok(new
        {
            summary = llmResult.Content,
            cached = false,
            warningUnmatchedNumbers = fidelity.UnmatchedNumbers,
            model = llmResult.Model ?? model,
            durationMs = llmResult.DurationMs
        });
    }

    private static string StripCodeFences(string raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            if (firstNewLine >= 0)
            {
                trimmed = trimmed[(firstNewLine + 1)..];
            }
            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3];
            }
            trimmed = trimmed.Trim();
        }
        var firstBrace = trimmed.IndexOf('{');
        var lastBrace = trimmed.LastIndexOf('}');
        if (firstBrace >= 0 && lastBrace > firstBrace)
        {
            return trimmed[firstBrace..(lastBrace + 1)];
        }
        return trimmed;
    }

    private static string? GetOptionalString(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out var el) || el.ValueKind != JsonValueKind.String)
        {
            return null;
        }
        var val = el.GetString()?.Trim();
        return string.IsNullOrWhiteSpace(val) ? null : val;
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
