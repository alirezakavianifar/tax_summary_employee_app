using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;

namespace TaxSummary.Api.Controllers.Reporting;

/// <summary>
/// Controller for managing external SQL Server connections, inspecting tables/views,
/// and creating live SQL Server-backed Standard Reports.
/// </summary>
[Authorize]
[RequireModuleAccess("module_reporting")]
[EnableRateLimiting("GeneralPolicy")]
[ApiController]
[Route("api/reporting/sql-server")]
[Produces("application/json")]
public class SqlServerReportsController : ReportingControllerBase
{
    private readonly ISqlServerReportService _sqlServerReportService;
    private readonly IValidator<SaveSqlConnectionRequestDto> _connectionValidator;
    private readonly IValidator<CreateSqlServerReportRequestDto> _createReportValidator;
    private readonly IValidator<UpdateSqlRowRequestDto> _updateRowValidator;
    private readonly IValidator<InsertSqlRowRequestDto> _insertRowValidator;
    private readonly IValidator<DeleteSqlRowRequestDto> _deleteRowValidator;
    private readonly ILogger<SqlServerReportsController> _logger;

    public SqlServerReportsController(
        ISqlServerReportService sqlServerReportService,
        IValidator<SaveSqlConnectionRequestDto> connectionValidator,
        IValidator<CreateSqlServerReportRequestDto> createReportValidator,
        IValidator<UpdateSqlRowRequestDto> updateRowValidator,
        IValidator<InsertSqlRowRequestDto> insertRowValidator,
        IValidator<DeleteSqlRowRequestDto> deleteRowValidator,
        ILogger<SqlServerReportsController> logger)
    {
        _sqlServerReportService = sqlServerReportService ?? throw new ArgumentNullException(nameof(sqlServerReportService));
        _connectionValidator = connectionValidator ?? throw new ArgumentNullException(nameof(connectionValidator));
        _createReportValidator = createReportValidator ?? throw new ArgumentNullException(nameof(createReportValidator));
        _updateRowValidator = updateRowValidator ?? throw new ArgumentNullException(nameof(updateRowValidator));
        _insertRowValidator = insertRowValidator ?? throw new ArgumentNullException(nameof(insertRowValidator));
        _deleteRowValidator = deleteRowValidator ?? throw new ArgumentNullException(nameof(deleteRowValidator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// دریافت فهرست اتصالات ذخیره شده به SQL Server (بدون نمایش رمز عبور)
    /// </summary>
    [HttpGet("connections")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(List<ExternalSqlConnectionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ExternalSqlConnectionDto>>> GetConnections(CancellationToken ct)
    {
        var result = await _sqlServerReportService.GetConnectionsAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ثبت اتصال جدید به پایگاه داده SQL Server (همراه با رمزنگاری رمز عبور)
    /// </summary>
    [HttpPost("connections")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(ExternalSqlConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExternalSqlConnectionDto>> CreateConnection(
        [FromBody] SaveSqlConnectionRequestDto request,
        CancellationToken ct)
    {
        var validation = await _connectionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var userId = GetCurrentUserId();
        var result = await _sqlServerReportService.CreateConnectionAsync(request, userId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ویرایش اطلاعات اتصال ذخیره شده SQL Server
    /// </summary>
    [HttpPut("connections/{id:guid}")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(ExternalSqlConnectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExternalSqlConnectionDto>> UpdateConnection(
        [FromRoute] Guid id,
        [FromBody] SaveSqlConnectionRequestDto request,
        CancellationToken ct)
    {
        var validation = await _connectionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _sqlServerReportService.UpdateConnectionAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// حذف اتصال SQL Server (در صورت عدم وابستگی گزارش‌های فعال)
    /// </summary>
    [HttpDelete("connections/{id:guid}")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeleteConnection(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.DeleteConnectionAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "اتصال SQL Server با موفقیت حذف گردید." });
    }

    /// <summary>
    /// آزمایش برقراری ارتباط با SQL Server (به صورت مستقیم یا با شناسه اتصال ذخیره شده)
    /// </summary>
    [HttpPost("connections/test")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(TestSqlConnectionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TestSqlConnectionResultDto>> TestConnection(
        [FromBody] TestSqlConnectionRequestDto request,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.TestConnectionAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت فهرست جداول و نماها (Tables &amp; Views) در پایگاه داده SQL Server متصل
    /// </summary>
    [HttpGet("connections/{id:guid}/objects")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(List<SqlDatabaseObjectDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<SqlDatabaseObjectDto>>> ListObjects(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.ListObjectsAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// بررسی ساختار ستون‌ها و دریافت ۱۵ رکورد نمونه از جدول یا نمای انتخاب شده
    /// </summary>
    [HttpPost("inspect")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(SqlTableInspectionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlTableInspectionResultDto>> InspectObject(
        [FromBody] SqlTableInspectionRequestDto request,
        CancellationToken ct)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(GetCurrentUserRole(), "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "بررسی و اجرای کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه (Admin) مجاز است." });
        }

        var result = await _sqlServerReportService.InspectObjectAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ثبت گزارش زنده جدید متصل به جدول یا نمای SQL Server در کاتالوگ گزارش‌های استاندارد
    /// </summary>
    [HttpPost("create")]
    [RequireModuleAccess("action_reporting_create_sql_report")]
    [ProducesResponseType(typeof(ReportDefinitionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReportDefinitionDto>> CreateReport(
        [FromBody] CreateSqlServerReportRequestDto request,
        CancellationToken ct)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(GetCurrentUserRole(), "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "ایجاد گزارش با کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه (Admin) مجاز است." });
        }

        if (request.RowEditPolicy?.Enabled == true &&
            !string.Equals(GetCurrentUserRole(), "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "تنظیم و اعطای دسترسی تغییر سطرهای SQL Server صرفاً برای مدیر ارشد سامانه (Admin) مجاز است." });
        }

        var validation = await _createReportValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var userId = GetCurrentUserId();
        var result = await _sqlServerReportService.CreateSqlServerReportAsync(request, userId, GetCurrentUserRole(), ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت مقادیر یکتای ستون‌های فیلتر سریع جهت ساخت لیست‌های کشویی فیلتر گزارش
    /// </summary>
    [HttpGet("{reportCode}/filter-options")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(List<QuickFilterOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<QuickFilterOptionDto>>> GetQuickFilterOptions(
        [FromRoute] string reportCode,
        CancellationToken ct)
    {
        var userOffices = GetUserAssignedOfficeIds();
        var result = await _sqlServerReportService.GetQuickFilterOptionsAsync(reportCode, userOffices, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// همگام‌سازی ساختار ستون‌های گزارش با تغییرات جدول یا نمای SQL Server (حفظ عناوین فارسی موجود)
    /// </summary>
    [HttpPost("{reportCode}/sync-schema")]
    [RequireModuleAccess("action_reporting_edit_custom_dataset")]
    [ProducesResponseType(typeof(SqlSchemaSyncResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlSchemaSyncResultDto>> SyncSchema(
        [FromRoute] string reportCode,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.SyncSchemaAsync(reportCode, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// محاسبه شاخص‌های آماری (جمع/میانگین/حداقل/حداکثر) و تفکیک نموداری GROUP BY برای گزارش SQL Server
    /// </summary>
    [HttpPost("{reportCode}/summary")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(SqlServerReportSummaryResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlServerReportSummaryResultDto>> GetReportSummary(
        [FromRoute] string reportCode,
        [FromBody] SqlServerReportSummaryRequestDto request,
        CancellationToken ct)
    {
        var userOffices = GetUserAssignedOfficeIds();
        var result = await _sqlServerReportService.GetReportSummaryAsync(reportCode, request ?? new SqlServerReportSummaryRequestDto(), userOffices, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت مجوزهای تغییر سطر (ویرایش، افزودن، حذف) برای کاربر جاری در گزارش SQL Server
    /// </summary>
    [HttpGet("{reportCode}/edit-capabilities")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(SqlRowEditCapabilitiesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlRowEditCapabilitiesDto>> GetRowEditCapabilities(
        [FromRoute] string reportCode,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.GetRowEditCapabilitiesAsync(
            reportCode,
            GetCurrentUserId(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// ویرایش مقادیر یک سطر موجود در جدول SQL Server توسط کاربر مجاز
    /// </summary>
    [HttpPut("{reportCode}/rows")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(SqlRowMutationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlRowMutationResultDto>> UpdateRow(
        [FromRoute] string reportCode,
        [FromBody] UpdateSqlRowRequestDto request,
        CancellationToken ct)
    {
        var validation = await _updateRowValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _sqlServerReportService.UpdateRowAsync(
            reportCode,
            request,
            GetCurrentUserId(),
            GetCurrentUsername(),
            GetCurrentUserRole(),
            GetUserAssignedOfficeIds(),
            GetClientIpAddress(),
            Request.Headers.UserAgent.ToString(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// درج سطر جدید در جدول SQL Server توسط کاربر مجاز
    /// </summary>
    [HttpPost("{reportCode}/rows")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(SqlRowMutationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlRowMutationResultDto>> InsertRow(
        [FromRoute] string reportCode,
        [FromBody] InsertSqlRowRequestDto request,
        CancellationToken ct)
    {
        var validation = await _insertRowValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _sqlServerReportService.InsertRowAsync(
            reportCode,
            request,
            GetCurrentUserId(),
            GetCurrentUsername(),
            GetCurrentUserRole(),
            GetUserAssignedOfficeIds(),
            GetClientIpAddress(),
            Request.Headers.UserAgent.ToString(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// حذف یک سطر از جدول SQL Server توسط کاربر مجاز (با کلید اصلی)
    /// </summary>
    [HttpPost("{reportCode}/rows/delete")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(SqlRowMutationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SqlRowMutationResultDto>> DeleteRow(
        [FromRoute] string reportCode,
        [FromBody] DeleteSqlRowRequestDto request,
        CancellationToken ct)
    {
        var validation = await _deleteRowValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _sqlServerReportService.DeleteRowAsync(
            reportCode,
            request,
            GetCurrentUserId(),
            GetCurrentUsername(),
            GetCurrentUserRole(),
            GetUserAssignedOfficeIds(),
            GetClientIpAddress(),
            Request.Headers.UserAgent.ToString(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }
}
