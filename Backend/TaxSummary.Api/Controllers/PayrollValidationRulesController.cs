using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.Services;

namespace TaxSummary.Api.Controllers;

[ApiController]
[Route("api/payroll-validation-rules")]
[EnableRateLimiting("GeneralPolicy")]
[Authorize]
public class PayrollValidationRulesController : ControllerBase
{
    private readonly IPayrollValidationRulesService _rulesService;

    public PayrollValidationRulesController(IPayrollValidationRulesService rulesService)
    {
        _rulesService = rulesService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PayrollValidationRulesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayrollValidationRulesDto>> GetRules(CancellationToken cancellationToken)
    {
        var rules = await _rulesService.GetRulesAsync(cancellationToken);
        return Ok(rules);
    }

    [HttpPut]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PayrollValidationRulesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollValidationRulesDto>> UpdateRules(
        [FromBody] UpdatePayrollValidationRulesRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetCurrentUserId();
            var updated = await _rulesService.UpdateRulesAsync(request, userId, cancellationToken);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("reset")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PayrollValidationRulesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayrollValidationRulesDto>> ResetToDefaults(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var updated = await _rulesService.ResetToDefaultsAsync(userId, cancellationToken);
        return Ok(updated);
    }

    private Guid GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
    }
}
