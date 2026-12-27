using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;

namespace TaxSummary.Api.Controllers.Reporting;

[ApiController]
[Route("api/reporting/auditors")]
[Authorize]
[Produces("application/json")]
public class AuditorPerformanceController : ReportingControllerBase
{
    private readonly IAuditorPerformanceService _performanceService;
    private readonly IAuditorVerificationExcelService _verificationExcelService;
    private readonly ILogger<AuditorPerformanceController> _logger;

    public AuditorPerformanceController(
        IAuditorPerformanceService performanceService,
        IAuditorVerificationExcelService verificationExcelService,
        ILogger<AuditorPerformanceController> logger)
    {
        _performanceService = performanceService ?? throw new ArgumentNullException(nameof(performanceService));
        _verificationExcelService = verificationExcelService ?? throw new ArgumentNullException(nameof(verificationExcelService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// دریافت تمامی شاخص‌های ارزیابی عملکرد حسابرسان
    /// </summary>
    [HttpGet("metrics")]
    public async Task<ActionResult<List<AuditorPerformanceMetricDto>>> GetMetrics(
        [FromQuery] bool includeInactive = false, 
        CancellationToken ct = default)
    {
        var result = await _performanceService.GetMetricDefinitionsAsync(includeInactive, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ایجاد یا ویرایش تعریف یک شاخص ارزیابی توسط مدیر
    /// </summary>
    [HttpPost("metrics")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    public async Task<ActionResult<AuditorPerformanceMetricDto>> SaveMetric(
        [FromBody] SaveAuditorMetricRequestDto request, 
        CancellationToken ct = default)
    {
        if (request == null)
            return BadRequest(new { error = "داده‌های شاخص نامعتبر است" });

        var result = await _performanceService.SaveMetricDefinitionAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// تغییر وضعیت فعال/غیرفعال بودن یک شاخص
    /// </summary>
    [HttpPatch("metrics/{id:guid}/toggle")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    public async Task<ActionResult> ToggleMetricStatus(
        Guid id, 
        [FromBody] ToggleMetricStatusRequest request, 
        CancellationToken ct = default)
    {
        var result = await _performanceService.ToggleMetricStatusAsync(id, request.IsActive, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, isActive = request.IsActive });
    }

    /// <summary>
    /// حذف یک شاخص تعریف‌شده توسط مدیر
    /// </summary>
    [HttpDelete("metrics/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteMetric(Guid id, CancellationToken ct = default)
    {
        var result = await _performanceService.DeleteMetricDefinitionAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true });
    }

    /// <summary>
    /// دریافت فهرست منابع داده ارزیابی حسابرسی (پایگاه داده اصلی و گزارش‌های اکسل بارگذاری‌شده)
    /// </summary>
    [HttpGet("sources")]
    public async Task<ActionResult<List<AuditDataSourceDto>>> GetAuditSources(CancellationToken ct = default)
    {
        var result = await _performanceService.GetAuditReportSourcesAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// شبیه‌سازی و پیش‌نمایش زنده اثر یک فرمول یا وزن جدید بر پرونده‌های سنیم یا گزارش اکسل
    /// </summary>
    [HttpPost("metrics/simulate")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    public async Task<ActionResult<AuditorMetricsSimulationResultDto>> SimulateMetric(
        [FromBody] SaveAuditorMetricRequestDto request, 
        [FromQuery] int? fiscalYear = null, 
        [FromQuery] string? reportCode = null,
        CancellationToken ct = default)
    {
        var result = await _performanceService.SimulateMetricAsync(request, fiscalYear, reportCode, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت فهرست سال‌ها و ماه‌های شمسی دارای پرونده جهت ارزیابی ماهانه
    /// </summary>
    [HttpGet("periods")]
    public async Task<ActionResult<AuditPeriodsResponseDto>> GetAvailablePeriods(
        [FromQuery] string? reportCode = null,
        [FromQuery] string? officeName = null,
        [FromQuery] string? groupBy = null,
        CancellationToken ct = default)
    {
        var result = await _performanceService.GetAvailableAuditPeriodsAsync(reportCode, officeName, groupBy, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ارزیابی و رتبه‌بندی کلیه حسابرسان بر اساس شاخص‌های فعال (پایگاه داده یا گزارش اکسل)
    /// </summary>
    [HttpGet("evaluation")]
    public async Task<ActionResult<List<AuditorScorecardDto>>> EvaluateAuditors(
        [FromQuery] int? fiscalYear = null, 
        [FromQuery] string? officeName = null, 
        [FromQuery] string? reportCode = null,
        [FromQuery] string? groupBy = null,
        [FromQuery] int? shamsiYear = null,
        [FromQuery] int? shamsiMonth = null,
        CancellationToken ct = default)
    {
        var periodError = ValidateShamsiPeriod(shamsiYear, shamsiMonth);
        if (periodError != null) return BadRequest(new { error = periodError });

        var result = await _performanceService.EvaluateAuditorsAsync(fiscalYear, officeName, reportCode, ct, groupBy, shamsiYear, shamsiMonth);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت کارنامه جامع و پرونده ۳۶۰ درجه عملکرد یک حسابرس
    /// </summary>
    [HttpGet("profile/{auditorName}")]
    public async Task<ActionResult<Auditor360ProfileDto>> GetAuditorProfile(
        string auditorName, 
        [FromQuery] int? fiscalYear = null, 
        [FromQuery] string? reportCode = null,
        [FromQuery] string? groupBy = null,
        [FromQuery] int? shamsiYear = null,
        [FromQuery] int? shamsiMonth = null,
        CancellationToken ct = default)
    {
        var periodError = ValidateShamsiPeriod(shamsiYear, shamsiMonth);
        if (periodError != null) return BadRequest(new { error = periodError });

        var result = await _performanceService.GetAuditor360ProfileAsync(auditorName, fiscalYear, reportCode, ct, groupBy, shamsiYear, shamsiMonth);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت پیکربندی فعال و ماتریس اوزان امتیازی دستورالعمل ارزیابی عملکرد (SRS)
    /// </summary>
    [HttpGet("srs/rules")]
    public async Task<ActionResult<SrsRuleSetConfigDto>> GetSrsRules(CancellationToken ct = default)
    {
        var result = await _performanceService.GetSrsRuleConfigurationAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ذخیره و به‌روزرسانی پیکربندی قواعد و ماتریس اوزان دستورالعمل ارزیابی عملکرد
    /// </summary>
    [HttpPut("srs/rules")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    public async Task<ActionResult<SrsRuleSetConfigDto>> SaveSrsRules(
        [FromBody] SaveSrsRuleConfigRequestDto request, 
        CancellationToken ct = default)
    {
        if (request == null)
            return BadRequest(new { error = "داده‌های پیکربندی بخشنامه نامعتبر است" });

        var result = await _performanceService.SaveSrsRuleConfigurationAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// بازنشانی قواعد و ماتریس اوزان به مقادیر پیش‌فرض مصوب بخشنامه ارزیابی عملکرد
    /// </summary>
    [HttpPost("srs/rules/reset")]
    [Authorize(Roles = "Admin,DirectorGeneral")]
    public async Task<ActionResult<SrsRuleSetConfigDto>> ResetSrsRules(CancellationToken ct = default)
    {
        var result = await _performanceService.ResetSrsRuleConfigurationAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ارزیابی و رتبه‌بندی استانی حسابرسان بر اساس قواعد امتیازی دستورالعمل ارزیابی عملکرد (SRS)
    /// </summary>
    [HttpGet("srs/evaluation")]
    public async Task<ActionResult<List<SrsEmployeeScorecardDto>>> EvaluateAuditorsSrs(
        [FromQuery] int? fiscalYear = null, 
        [FromQuery] string? officeName = null, 
        [FromQuery] string? reportCode = null,
        [FromQuery] string? groupBy = null,
        [FromQuery] int? shamsiYear = null,
        [FromQuery] int? shamsiMonth = null,
        CancellationToken ct = default)
    {
        var periodError = ValidateShamsiPeriod(shamsiYear, shamsiMonth);
        if (periodError != null) return BadRequest(new { error = periodError });

        var result = await _performanceService.EvaluateAuditorsSrsAsync(fiscalYear, officeName, reportCode, ct, groupBy, shamsiYear, shamsiMonth);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت کارنامه تفصیلی و جدول ماتریسی ۸ در ۷ یک حسابرس بر اساس دستورالعمل ارزیابی عملکرد
    /// </summary>
    [HttpGet("srs/scorecard/{auditorName}")]
    public async Task<ActionResult<SrsEmployeeScorecardDto>> GetAuditorSrsScorecard(
        string auditorName, 
        [FromQuery] int? fiscalYear = null, 
        [FromQuery] string? reportCode = null,
        [FromQuery] string? groupBy = null,
        [FromQuery] int? shamsiYear = null,
        [FromQuery] int? shamsiMonth = null,
        CancellationToken ct = default)
    {
        var periodError = ValidateShamsiPeriod(shamsiYear, shamsiMonth);
        if (periodError != null) return BadRequest(new { error = periodError });

        var result = await _performanceService.GetAuditorSrsScorecardAsync(auditorName, fiscalYear, reportCode, ct, groupBy, shamsiYear, shamsiMonth);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// همگام‌سازی پرونده‌های ۳۰۰ پرونده مهم و ۱۰۰ پرونده از فایل اکسل سنیم در پایگاه داده
    /// </summary>
    [HttpPost("srs/sync-300-cases")]
    [Authorize(Roles = "Admin,DirectorGeneral")]
    public async Task<ActionResult> Sync300Cases(CancellationToken ct = default)
    {
        var result = await _performanceService.Sync300CasesFromExcelAsync(null, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "همگام‌سازی ۳۰۰ پرونده مهم با موفقیت انجام شد", updatedCount = result.Value });
    }

    /// <summary>
    /// پیش‌نمایش و بررسی فایل اکسل پرونده‌های مهم پیش از ثبت نهایی
    /// </summary>
    [HttpPost("srs/inspect-important-cases")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    public async Task<ActionResult<ImportantCasesInspectionResultDto>> InspectImportantCases(
        IFormFile file, 
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "فایل اکسل انتخاب نشده یا خالی است." });

        using var stream = file.OpenReadStream();
        var result = await _performanceService.InspectImportantCasesExcelAsync(stream, file.FileName, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// بارگذاری و برچسب‌گذاری پرونده‌های مهم از فایل اکسل به همراه تنظیم عنوان و برچسب دلخواه
    /// </summary>
    [HttpPost("srs/upload-important-cases")]
    [Authorize(Roles = "Admin,DirectorGeneral")]
    public async Task<ActionResult<ImportantCasesUploadResultDto>> UploadImportantCases(
        [FromForm] UploadImportantCasesFormRequest form,
        CancellationToken ct = default)
    {
        if (form.File == null || form.File.Length == 0)
            return BadRequest(new { error = "فایل اکسل انتخاب نشده یا خالی است." });

        using var stream = form.File.OpenReadStream();
        var result = await _performanceService.UploadImportantCasesExcelAsync(
            stream, 
            form.File.FileName, 
            form.CustomLabel, 
            form.CustomTag, 
            form.TinColumn, 
            form.AllRowsAreImportant, 
            form.ReplaceExisting, 
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دانلود فایل اکسل دوبرگه‌ای راستی‌آزمایی رتبه‌بندی عملکرد حسابرسان (داده‌های خام + فرمول‌های زنده رتبه‌بندی)
    /// </summary>
    [HttpGet("srs/export-verification-excel")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportVerificationExcel(
        [FromQuery] int? fiscalYear = null,
        [FromQuery] string? officeName = null,
        [FromQuery] string? reportCode = null,
        [FromQuery] string? groupBy = null,
        [FromQuery] int? shamsiYear = null,
        [FromQuery] int? shamsiMonth = null,
        CancellationToken ct = default)
    {
        var periodError = ValidateShamsiPeriod(shamsiYear, shamsiMonth);
        if (periodError != null) return BadRequest(new { error = periodError });

        var result = await _verificationExcelService.ExportVerificationExcelAsync(fiscalYear, officeName, reportCode, ct, groupBy, shamsiYear, shamsiMonth);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        var prefix = string.Equals(groupBy, "supervisor", StringComparison.OrdinalIgnoreCase)
            ? "Supervisor_SRS_Verification"
            : string.Equals(groupBy, "office", StringComparison.OrdinalIgnoreCase)
                ? "Office_SRS_Verification"
                : "Auditor_SRS_Verification";
        var periodSuffix = shamsiYear.HasValue && shamsiMonth.HasValue
            ? $"_{shamsiYear.Value:0000}_{shamsiMonth.Value:00}"
            : shamsiYear.HasValue
                ? $"_{shamsiYear.Value:0000}"
                : shamsiMonth.HasValue
                    ? $"_M{shamsiMonth.Value:00}"
                    : string.Empty;
        string fileName = $"{prefix}{periodSuffix}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        return File(result.Value, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private static string? ValidateShamsiPeriod(int? shamsiYear, int? shamsiMonth)
    {
        if (shamsiYear.HasValue && (shamsiYear.Value < 1300 || shamsiYear.Value > 1500))
            return "سال شمسی نامعتبر است (محدوده مجاز: ۱۳۰۰ تا ۱۵۰۰).";
        if (shamsiMonth.HasValue && (shamsiMonth.Value < 1 || shamsiMonth.Value > 12))
            return "ماه شمسی نامعتبر است (محدوده مجاز: ۱ تا ۱۲).";
        return null;
    }

    /// <summary>
    /// بارگذاری مستقیم فایل اکسل خام سنیم و دریافت بلافاصله فایل اکسل راستی‌آزمایی (داده‌های خام + فرمول‌های رتبه‌بندی)
    /// </summary>
    [HttpPost("srs/upload-and-export-verification")]
    [Authorize(Roles = "Admin,DirectorGeneral,Manager")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadAndExportVerification(
        IFormFile file,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "فایل اکسل انتخاب نشده یا خالی است." });

        using var stream = file.OpenReadStream();
        var result = await _verificationExcelService.GenerateVerificationExcelFromStreamAsync(stream, file.FileName, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        string safeName = Path.GetFileNameWithoutExtension(file.FileName);
        string fileName = $"Sanim_Verification_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        return File(result.Value, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}

public class ToggleMetricStatusRequest
{
    public bool IsActive { get; set; }
}

public class UploadImportantCasesFormRequest
{
    public IFormFile File { get; set; } = null!;
    public string? CustomLabel { get; set; }
    public string? CustomTag { get; set; }
    public string? TinColumn { get; set; }
    public bool AllRowsAreImportant { get; set; } = false;
    public bool ReplaceExisting { get; set; } = false;
}
