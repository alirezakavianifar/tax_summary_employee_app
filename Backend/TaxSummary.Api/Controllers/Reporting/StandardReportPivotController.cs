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
/// Controller for Excel-like interactive Pivot Table execution, distinct slicer value lookup,
/// and RTL Excel Pivot export across all Standard, Excel, and SQL Server reports.
/// </summary>
[Authorize]
[RequireModuleAccess("module_reporting")]
[EnableRateLimiting("GeneralPolicy")]
[ApiController]
[Route("api/reporting/standard/{code}/pivot")]
[Produces("application/json")]
public class StandardReportPivotController : ReportingControllerBase
{
    private readonly IPivotReportingService _pivotService;
    private readonly IValidator<PivotQueryRequestDto> _pivotValidator;
    private readonly IValidator<PivotFieldValuesRequestDto> _fieldValuesValidator;
    private readonly ILogger<StandardReportPivotController> _logger;

    public StandardReportPivotController(
        IPivotReportingService pivotService,
        IValidator<PivotQueryRequestDto> pivotValidator,
        IValidator<PivotFieldValuesRequestDto> fieldValuesValidator,
        ILogger<StandardReportPivotController> logger)
    {
        _pivotService = pivotService ?? throw new ArgumentNullException(nameof(pivotService));
        _pivotValidator = pivotValidator ?? throw new ArgumentNullException(nameof(pivotValidator));
        _fieldValuesValidator = fieldValuesValidator ?? throw new ArgumentNullException(nameof(fieldValuesValidator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// اجرای کوئری چندبعدی جدول محوری (Pivot) بر روی کل رکوردهای فیلترشده گزارش
    /// </summary>
    [HttpPost]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(PivotExecutionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PivotExecutionResultDto>> ExecutePivot(
        [FromRoute] string code,
        [FromBody] PivotQueryRequestDto request,
        CancellationToken ct)
    {
        var validation = await _pivotValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var officeIds = GetUserAssignedOfficeIds();
        var role = GetCurrentUserRole();

        var result = await _pivotService.ExecutePivotAsync(code, request, officeIds, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// دریافت مقادیر یکتای یک ستون جهت فیلتر چندانتخابی (Slicer) در جدول محوری
    /// </summary>
    [HttpPost("field-values")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<string>>> GetFieldValues(
        [FromRoute] string code,
        [FromBody] PivotFieldValuesRequestDto request,
        CancellationToken ct)
    {
        var validation = await _fieldValuesValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var officeIds = GetUserAssignedOfficeIds();
        var role = GetCurrentUserRole();

        var result = await _pivotService.GetFieldDistinctValuesAsync(code, request, officeIds, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// صدور خروجی اکسل جدول محوری (فرمت‌بندی راست‌به‌چپ با فرمول جمع کل + گزینه اختیاری PivotTable بومی اکسل)
    /// </summary>
    [HttpPost("export/excel")]
    [RequireModuleAccess("action_reporting_export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportPivotExcel(
        [FromRoute] string code,
        [FromBody] PivotQueryRequestDto request,
        CancellationToken ct)
    {
        var validation = await _pivotValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var officeIds = GetUserAssignedOfficeIds();
        var role = GetCurrentUserRole();

        var result = await _pivotService.ExportPivotToExcelAsync(code, request, officeIds, role, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        var fileName = $"{code}_Pivot_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(result.Value, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
