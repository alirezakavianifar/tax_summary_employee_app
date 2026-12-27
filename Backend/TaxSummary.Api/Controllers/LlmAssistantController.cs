using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;

namespace TaxSummary.Api.Controllers;

public sealed record DraftStatusRequest(Guid ReportId);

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

    private readonly ILlmProvider _llm;
    private readonly OllamaOptions _options;
    private readonly IEmployeeReportService _employeeReportService;
    private readonly TaxSummaryDbContext _dbContext;
    private readonly ILogger<LlmAssistantController> _logger;

    public LlmAssistantController(
        ILlmProvider llm,
        IOptions<OllamaOptions> options,
        IEmployeeReportService employeeReportService,
        TaxSummaryDbContext dbContext,
        ILogger<LlmAssistantController> logger)
    {
        _llm = llm;
        _options = options.Value;
        _employeeReportService = employeeReportService;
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

    private async Task TryLogInteractionAsync(
        string featureKey,
        string? model,
        string inputHash,
        string promptSummary,
        long durationMs,
        bool succeeded,
        string? errorCode,
        CancellationToken ct)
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
