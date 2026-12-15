using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;

namespace TaxSummary.Api.Controllers.Reporting;

/// <summary>
/// Controller for 3-Stage Taxpayer Drill-Down View (Directory -> Summary -> Detail A / Detail B)
/// </summary>
[Authorize]
[RequireModuleAccess("module_reporting")]
[EnableRateLimiting("GeneralPolicy")]
[ApiController]
[Route("api/reporting/standard/{code}/drilldown")]
[Produces("application/json")]
public class StandardReportDrilldownController : ReportingControllerBase
{
    private readonly ITaxpayerDrilldownService _drilldownService;

    public StandardReportDrilldownController(ITaxpayerDrilldownService drilldownService)
    {
        _drilldownService = drilldownService;
    }

    [HttpPost("directory")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(TaxpayerDirectoryResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaxpayerDirectoryResultDto>> GetDirectory(
        [FromRoute] string code,
        [FromBody] TaxpayerDirectoryQueryRequestDto? request,
        CancellationToken ct)
    {
        var result = await _drilldownService.GetDirectoryAsync(
            code,
            request ?? new TaxpayerDirectoryQueryRequestDto(),
            GetUserAssignedOfficeIds(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("summary")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(TaxpayerSummaryResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaxpayerSummaryResultDto>> GetSummary(
        [FromRoute] string code,
        [FromBody] TaxpayerSummaryQueryRequestDto? request,
        CancellationToken ct)
    {
        var result = await _drilldownService.GetSummaryAsync(
            code,
            request ?? new TaxpayerSummaryQueryRequestDto(),
            GetUserAssignedOfficeIds(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("details")]
    [RequireModuleAccess("action_reporting_standard_reports")]
    [ProducesResponseType(typeof(TaxpayerDetailResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaxpayerDetailResultDto>> GetDetails(
        [FromRoute] string code,
        [FromBody] TaxpayerDetailQueryRequestDto? request,
        CancellationToken ct)
    {
        var result = await _drilldownService.GetDetailsAsync(
            code,
            request ?? new TaxpayerDetailQueryRequestDto(),
            GetUserAssignedOfficeIds(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("export/csv")]
    [RequireModuleAccess("action_reporting_export")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportCsv(
        [FromRoute] string code,
        [FromBody] TaxpayerDrilldownExportRequestDto? request,
        CancellationToken ct)
    {
        var result = await _drilldownService.ExportCsvAsync(
            code,
            request ?? new TaxpayerDrilldownExportRequestDto(),
            GetUserAssignedOfficeIds(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return File(result.Value.Content, "text/csv; charset=utf-8", result.Value.FileName);
    }
}
