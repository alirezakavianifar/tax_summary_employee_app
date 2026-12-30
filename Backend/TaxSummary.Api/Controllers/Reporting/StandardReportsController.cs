using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Entities.Reporting;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Api.Controllers.Reporting;

/// <summary>
/// Controller for Standard Predefined Reporting Catalog, Parameterized Execution, and Excel Export
/// </summary>
[Authorize]
[RequireModuleAccess("module_reporting")]
[ApiController]
[Route("api/reporting/standard")]
[Produces("application/json")]
public class StandardReportsController : ReportingControllerBase
{
    private readonly IExecutiveReportingService _reportingService;
    private readonly IReportingRepository _reportingRepository;
    private readonly ILogger<StandardReportsController> _logger;
    private readonly TaxSummaryDbContext? _dbContext;

    public StandardReportsController(
        IExecutiveReportingService reportingService,
        IReportingRepository reportingRepository,
        ILogger<StandardReportsController> logger,
        TaxSummaryDbContext? dbContext = null)
    {
        _reportingService = reportingService ?? throw new ArgumentNullException(nameof(reportingService));
        _reportingRepository = reportingRepository ?? throw new ArgumentNullException(nameof(reportingRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbContext = dbContext;
    }

    /// <summary>
    /// فهرست گزارش‌های فعال و در دسترس کاربر جاری بر اساس نقش (همراه با امکان نمایش بایگانی برای مدیران)
    /// </summary>
    [HttpGet("catalog")]
    [ProducesResponseType(typeof(List<ReportDefinitionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ReportDefinitionDto>>> GetCatalog(
        [FromQuery] ReportDomainSource? source,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.GetCatalogAsync(role, source, includeInactive, ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        var userId = GetCurrentUserId();
        if (_dbContext != null && userId != Guid.Empty && result.Value.Count > 0)
        {
            var views = await _dbContext.UserReportViews
                .AsNoTracking()
                .Where(v => v.UserId == userId)
                .ToDictionaryAsync(v => v.ReportCode, v => v.LastViewedAtUtc, StringComparer.OrdinalIgnoreCase, ct);

            foreach (var dto in result.Value)
            {
                var effectiveUpdated = DateTime.SpecifyKind(
                    dto.Freshness?.EffectiveReferenceDate ?? dto.UpdatedAt ?? dto.CreatedAt,
                    DateTimeKind.Utc);

                if (!views.TryGetValue(dto.Code, out var lastViewedUtc))
                {
                    dto.IsUnseen = true;
                    dto.UnseenStatus = "new";
                    dto.LastViewedAt = null;
                }
                else
                {
                    var viewedUtc = DateTime.SpecifyKind(lastViewedUtc, DateTimeKind.Utc);
                    dto.LastViewedAt = viewedUtc;
                    if (effectiveUpdated > viewedUtc)
                    {
                        dto.IsUnseen = true;
                        dto.UnseenStatus = "updated";
                    }
                    else
                    {
                        dto.IsUnseen = false;
                        dto.UnseenStatus = null;
                    }
                }
            }
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// تغییر وضعیت فعال یا بایگانی گزارش توسط مدیر سامانه
    /// </summary>
    [HttpPatch("{code}/toggle-status")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ToggleReportStatus(
        [FromRoute] string code,
        [FromQuery] bool? isActive,
        CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.ToggleReportStatusAsync(code, isActive, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "وضعیت فعال/بایگانی گزارش با موفقیت تغییر یافت.", isActive = result.Value });
    }

    /// <summary>
    /// سنجاق کردن یا لغو سنجاق گزارش در بالای کاتالوگ توسط مدیر سامانه
    /// </summary>
    [HttpPatch("{code}/toggle-pin")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> ToggleReportPin(
        [FromRoute] string code,
        [FromQuery] bool? isPinned,
        CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.ToggleReportPinAsync(code, isPinned, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ذخیره ترتیب سفارشی نمایش گزارش‌ها در کاتالوگ توسط مدیر سامانه (کشیدن و رها کردن)
    /// </summary>
    [HttpPut("reorder")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(List<ReportDefinitionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ReportDefinitionDto>>> ReorderReports(
        [FromBody] ReorderReportsRequestDto request,
        CancellationToken ct)
    {
        if (request?.Items == null || request.Items.Count == 0)
            return BadRequest(new { error = "فهرست ترتیب گزارش‌ها ارسال نشده است." });

        var role = GetCurrentUserRole();
        var result = await _reportingService.ReorderReportsAsync(request, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// بازگردانی ترتیب نمایش گزارش‌ها به حالت پیش‌فرض سامانه توسط مدیر سامانه
    /// </summary>
    [HttpPost("reset-order")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetReportsOrder(CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.ResetReportsOrderAsync(role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "ترتیب نمایش گزارش‌ها به حالت پیش‌فرض بازگردانده شد." });
    }

    /// <summary>
    /// حذف کامل گزارش و جداول پایگاه داده مرتبط (مخصوص گزارش‌های سفارشی اکسل و گزارش‌های ساخته شده)
    /// </summary>
    [HttpDelete("{code}")]
    [RequireModuleAccess("action_reporting_delete_custom_dataset")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeleteReport(
        [FromRoute] string code,
        CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.DeleteReportAsync(code, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = $"گزارش '{code}' و داده‌های مربوطه با موفقیت حذف گردید." });
    }

    /// <summary>
    /// اجرای گزارش استاندارد با اعمال فیلترها و دریافت خروجی جدول داده با صفحه‌بندی
    /// </summary>
    [HttpPost("{code}/execute")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(ReportExecutionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportExecutionResultDto>> ExecuteReport(
        [FromRoute] string code,
        [FromBody] ReportFilterParametersDto parameters,
        CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var userAssignedOffices = GetUserAssignedOfficeIds();
        var role = GetCurrentUserRole();

        var result = await _reportingService.ExecuteStandardReportAsync(code, parameters, userAssignedOffices, role, ct);
        stopwatch.Stop();

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        // Record execution metric in audit ledger
        await LogExecutionMetricAsync(code, stopwatch.ElapsedMilliseconds, result.Value.TotalRowCount, parameters, ct: ct);

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت داشبورد جامع شاخص‌های کلیدی عملکرد (Executive KPI) برای گزارش استاندارد
    /// </summary>
    [HttpGet("{code}/kpi")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(ReportExecutiveKpiDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportExecutiveKpiDto>> GetReportKpi(
        [FromRoute] string code,
        CancellationToken ct)
    {
        var userAssignedOffices = GetUserAssignedOfficeIds();
        var result = await _reportingService.GetStandardReportKpiOverviewAsync(code, userAssignedOffices, ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// صدور فایل گزارش استاندارد به صورت فایل اکسل چندبرگی استاندارد با فرمول (EPPlus 7 RTL)
    /// </summary>
    [HttpPost("{code}/export/excel")]
    [RequireModuleAccess("action_reporting_export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportExcel(
        [FromRoute] string code,
        [FromBody] ReportFilterParametersDto parameters,
        CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var userAssignedOffices = GetUserAssignedOfficeIds();
        var role = GetCurrentUserRole();

        var result = await _reportingService.ExportStandardReportAsync(code, parameters, ExportFormat.Excel, userAssignedOffices, role, ct);
        stopwatch.Stop();

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        await LogExecutionMetricAsync(code, stopwatch.ElapsedMilliseconds, -1, parameters, exportFormat: "Excel", ct: ct);

        var fileName = $"{code}_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(result.Value, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>
    /// به‌روزرسانی تنظیمات نمایش زبانه‌ها و نوع کارنامه گزارش (قابل استفاده برای گزارش‌های سیستمی، اکسل و SQL Server)
    /// </summary>
    [HttpPatch("{code}/view-settings")]
    [RequireModuleAccess("action_reporting_edit_custom_dataset")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> UpdateViewSettings(
        [FromRoute] string code,
        [FromBody] ReportViewSettingsDto request,
        CancellationToken ct)
    {
        if (request == null)
            return BadRequest(new { error = "تنظیمات نمایش نامعتبر است." });

        var role = GetCurrentUserRole();
        var result = await _reportingService.UpdateReportViewSettingsAsync(code, request, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ویرایش درجا عنوان و توضیحات گزارش (مخصوص مدیر سیستم)
    /// </summary>
    [HttpPatch("{code}/metadata")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> UpdateReportMetadata(
        [FromRoute] string code,
        [FromBody] UpdateReportMetadataRequestDto request,
        CancellationToken ct)
    {
        if (request == null)
            return BadRequest(new { error = "داده‌های عنوان و توضیحات نامعتبر است." });

        var result = await _reportingService.UpdateReportMetadataAsync(code, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// تغییر دسته‌بندی و حوزه موضوعی گزارش (انتقال با کشیدن و رها کردن در کاتالوگ - مخصوص مدیر سیستم)
    /// </summary>
    [HttpPatch("{code}/category")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> UpdateReportCategory(
        [FromRoute] string code,
        [FromBody] UpdateReportCategoryAssignmentDto request,
        CancellationToken ct)
    {
        if (request == null || request.CategoryId <= 0)
            return BadRequest(new { error = "شناسه دسته‌بندی مقصد نامعتبر است." });

        var result = await _reportingService.UpdateReportCategoryAsync(code, request.CategoryId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت فهرست هشدارهای گزارش‌های نیازمند بروزرسانی یا در آستانه انقضا (مخصوص مدیر سامانه)
    /// </summary>
    [HttpGet("admin-freshness-alerts")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(AdminReportFreshnessSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminReportFreshnessSummaryDto>> GetAdminFreshnessAlerts(CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.GetAdminFreshnessAlertsAsync(role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// تایید بروزرسانی یا بازبینی گزارش و بازنشانی شمارنده تازگی داده‌ها (مخصوص مدیر سامانه)
    /// </summary>
    [HttpPost("{code}/mark-refreshed")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> MarkReportRefreshed(
        [FromRoute] string code,
        [FromBody] MarkReportRefreshedRequestDto? request,
        CancellationToken ct)
    {
        var role = GetCurrentUserRole();
        var result = await _reportingService.MarkReportRefreshedAsync(code, request, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ثبت زمان آخرین مشاهده گزارش برای کاربر جاری (جهت رفع نشانگر دیده‌نشده / بروزرسانی جدید)
    /// </summary>
    [HttpPost("{code}/mark-viewed")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkReportViewed(
        [FromRoute] string code,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
            return BadRequest(new { error = "کد گزارش نامعتبر است." });

        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
            return Unauthorized(new { error = "شناسه کاربر نامعتبر است." });

        if (_dbContext == null)
            return Ok(new { reportCode = code.Trim(), lastViewedAt = DateTime.UtcNow });

        var normalizedCode = code.Trim();
        var now = DateTime.UtcNow;

        var existing = await _dbContext.UserReportViews
            .FirstOrDefaultAsync(v => v.UserId == userId && v.ReportCode == normalizedCode, ct);

        if (existing == null)
        {
            _dbContext.UserReportViews.Add(UserReportView.Create(userId, normalizedCode, now));
        }
        else
        {
            existing.MarkViewed(now);
        }

        await _dbContext.SaveChangesAsync(ct);
        return Ok(new { reportCode = normalizedCode, lastViewedAt = now });
    }

    /// <summary>
    /// تنظیم دوره بروزرسانی، معافیت یا تعویق موقت هشدار تازگی گزارش (مخصوص مدیر سامانه)
    /// </summary>
    [HttpPatch("{code}/freshness-settings")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> UpdateReportFreshnessSettings(
        [FromRoute] string code,
        [FromBody] UpdateReportFreshnessSettingsRequestDto request,
        CancellationToken ct)
    {
        if (request == null)
            return BadRequest(new { error = "اطلاعات تنظیمات تازگی گزارش ارسال نشده است." });

        var role = GetCurrentUserRole();
        var result = await _reportingService.UpdateReportFreshnessSettingsAsync(code, request, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    private async Task LogExecutionMetricAsync(
        string reportCode, 
        long durationMs, 
        int rowCount, 
        ReportFilterParametersDto parameters, 
        string? exportFormat = null,
        CancellationToken ct = default)
    {
        try
        {
            var userId = GetCurrentUserId();
            var username = GetCurrentUsername();
            var ip = GetClientIpAddress();

            var filterSummary = $"Dept:{parameters.Department}, Cycle:{parameters.PayrollCycleId}, Dates:{parameters.ShamsiDateFrom}-{parameters.ShamsiDateTo}";
            var log = ReportExecutionLog.Record(null, reportCode, userId, username, durationMs, rowCount, filterSummary, exportFormat, ip);
            await _reportingRepository.LogExecutionAsync(log, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record report execution log for {ReportCode}", reportCode);
        }
    }
}
