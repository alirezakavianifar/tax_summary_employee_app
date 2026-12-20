using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.Services;

namespace TaxSummary.Api.Controllers;

[ApiController]
[Route("api/payroll-workflow-settings")]
[EnableRateLimiting("GeneralPolicy")]
[Authorize]
public class PayrollWorkflowSettingsController : ControllerBase
{
    private readonly IPayrollWorkflowSettingsService _workflowService;

    public PayrollWorkflowSettingsController(IPayrollWorkflowSettingsService workflowService)
    {
        _workflowService = workflowService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<PayrollWorkflowStepDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PayrollWorkflowStepDto>>> GetAll(CancellationToken cancellationToken)
    {
        var steps = await _workflowService.GetAllStepsAsync(cancellationToken);
        return Ok(steps);
    }

    [HttpPut]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(List<PayrollWorkflowStepDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<PayrollWorkflowStepDto>>> Update(
        [FromBody] UpdatePayrollWorkflowStepsRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetCurrentUserId();
            var updated = await _workflowService.UpdateStepsAsync(request, userId, cancellationToken);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("reset")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(List<PayrollWorkflowStepDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PayrollWorkflowStepDto>>> ResetToDefaults(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var updated = await _workflowService.ResetToDefaultsAsync(userId, cancellationToken);
        return Ok(updated);
    }

    private Guid GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
    }
}
