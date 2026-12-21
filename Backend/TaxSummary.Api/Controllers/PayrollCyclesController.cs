using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using TaxSummary.Application.DTOs.PayrollCycle;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.Services;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Api.Controllers;

/// <summary>
/// API controller for collaborative multi-department payroll cycles
/// </summary>
[Authorize]
[RequireModuleAccess("module_payroll")]
[ApiController]
[Route("api/payroll/cycles")]
[Produces("application/json")]
public class PayrollCyclesController : ControllerBase
{
    private readonly IPayrollCycleService _cycleService;
    private readonly IMenuSettingsRepository _menuSettingsRepository;
    private readonly TaxSummaryDbContext _dbContext;
    private readonly ILogger<PayrollCyclesController> _logger;

    public PayrollCyclesController(
        IPayrollCycleService cycleService,
        IMenuSettingsRepository menuSettingsRepository,
        TaxSummaryDbContext dbContext,
        ILogger<PayrollCyclesController> logger)
    {
        _cycleService = cycleService ?? throw new ArgumentNullException(nameof(cycleService));
        _menuSettingsRepository = menuSettingsRepository ?? throw new ArgumentNullException(nameof(menuSettingsRepository));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Create a new collaborative payroll cycle by uploading base files
    /// </summary>
    [HttpPost]
    [RequireModuleAccess("action_payroll_create_cycle")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(PayrollCycleSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollCycleSummaryDto>> CreateCycle(
        [FromForm] string title,
        [FromForm] string processType,
        [FromForm] int fiscalYear,
        [FromForm] int fiscalMonth,
        [FromForm] DateTime? deadline,
        [FromForm] string? notes,
        IFormFile? ezafe,
        IFormFile? refahi,
        IFormFile? nim,
        IFormFile? coefficients,
        IFormFile? deptMapping,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(title))
            return BadRequest(new { error = "عنوان دوره الزامی است" });

        var userId = GetCurrentUserId();

        try
        {
            Stream? ezafeStream = ezafe?.OpenReadStream();
            Stream? refahiStream = refahi?.OpenReadStream();
            Stream? nimStream = nim?.OpenReadStream();
            Stream? coefStream = coefficients?.OpenReadStream();
            Stream? deptStream = deptMapping?.OpenReadStream();

            var result = await _cycleService.CreateCycleAsync(
                title,
                processType,
                fiscalYear,
                fiscalMonth,
                userId,
                deadline,
                notes,
                ezafeStream,
                refahiStream,
                coefStream,
                deptStream,
                nimStream,
                cancellationToken);

            ezafeStream?.Dispose();
            refahiStream?.Dispose();
            nimStream?.Dispose();
            coefStream?.Dispose();
            deptStream?.Dispose();

            return CreatedAtAction(nameof(GetCycleById), new { id = result.Id }, result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating payroll cycle: {Title}", title);
            return BadRequest(new { error = "خطا در ایجاد دوره محاسبه: " + ex.Message });
        }
    }

    /// <summary>
    /// Get list of all payroll cycles with optional search and filtering
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<PayrollCycleSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<PayrollCycleSummaryDto>>> GetCycles(
        [FromQuery] PayrollCycleFilterDto? filter,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();
        var list = await _cycleService.GetCyclesAsync(filter, userId, role, cancellationToken);
        return Ok(list);
    }

    /// <summary>
    /// Get details of a specific payroll cycle (Admin or Manager)
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PayrollCycleDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayrollCycleDetailDto>> GetCycleById(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();
        var cycle = await _cycleService.GetCycleByIdAsync(id, userId, role, cancellationToken);
        if (cycle == null) return NotFound(new { error = "دوره محاسبه یافت نشد" });
        return Ok(cycle);
    }

    /// <summary>
    /// Get department entry with all employee items
    /// </summary>
    [HttpGet("departments/{departmentEntryId:guid}")]
    [ProducesResponseType(typeof(PayrollDepartmentEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayrollDepartmentEntryDto>> GetDepartmentEntryById(
        Guid departmentEntryId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var dept = await _cycleService.GetDepartmentEntryByIdAsync(departmentEntryId, userId, role, cancellationToken);
            if (dept == null) return NotFound(new { error = "رکورد اداره یافت نشد" });
            return Ok(dept);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get department entries for the currently logged in officer
    /// </summary>
    [HttpGet("my-departments")]
    [ProducesResponseType(typeof(IEnumerable<PayrollDepartmentEntrySummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<PayrollDepartmentEntrySummaryDto>>> GetMyDepartmentEntries(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var entries = await _cycleService.GetDepartmentEntriesForOfficerAsync(userId, cancellationToken);
        return Ok(entries);
    }

    /// <summary>
    /// Save draft adjustments for a department
    /// </summary>
    [HttpPut("departments/{departmentEntryId:guid}/draft")]
    [ProducesResponseType(typeof(PayrollDepartmentEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollDepartmentEntryDto>> SaveDraft(
        Guid departmentEntryId,
        [FromBody] SaveDepartmentDraftDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var result = await _cycleService.SaveDepartmentDraftAsync(departmentEntryId, dto, userId, role, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Submit department entry to Admin for approval
    /// </summary>
    [HttpPost("departments/{departmentEntryId:guid}/submit")]
    [ProducesResponseType(typeof(PayrollDepartmentEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollDepartmentEntryDto>> SubmitDepartment(
        Guid departmentEntryId,
        [FromBody] SubmitDepartmentDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var result = await _cycleService.SubmitDepartmentAsync(departmentEntryId, dto, userId, role, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Review (Approve or Reject) department entry
    /// </summary>
    [HttpPost("departments/{departmentEntryId:guid}/review")]
    [Authorize]
    [ProducesResponseType(typeof(PayrollDepartmentEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollDepartmentEntryDto>> ReviewDepartment(
        Guid departmentEntryId,
        [FromBody] ReviewDepartmentDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();

        try
        {
            var result = await _cycleService.ReviewDepartmentAsync(departmentEntryId, dto, userId, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Send draft payroll cycle to offices (opens it for submissions)
    /// </summary>
    [HttpPost("{id:guid}/send-to-offices")]
    [RequireModuleAccess("action_payroll_cycles")]
    [ProducesResponseType(typeof(PayrollCycleDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollCycleDetailDto>> SendCycleToOffices(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var result = await _cycleService.SendCycleToOfficesAsync(id, userId, role, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Adjust overall cycle overtime and welfare totals (with proportional department scaling)
    /// </summary>
    [HttpPut("{id:guid}/adjust-totals")]
    [RequireModuleAccess("action_payroll_cycles")]
    [ProducesResponseType(typeof(PayrollCycleDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollCycleDetailDto>> AdjustCycleTotals(
        Guid id,
        [FromBody] AdjustCycleTotalsDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var result = await _cycleService.AdjustCycleTotalsAsync(id, dto, userId, role, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Tweak individual department base cap, overtime, and welfare amounts
    /// </summary>
    [HttpPut("departments/{departmentEntryId:guid}/tweak-values")]
    [RequireModuleAccess("action_payroll_cycles")]
    [ProducesResponseType(typeof(PayrollDepartmentEntrySummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PayrollDepartmentEntrySummaryDto>> TweakDepartmentValues(
        Guid departmentEntryId,
        [FromBody] TweakDepartmentValuesDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        try
        {
            var result = await _cycleService.TweakDepartmentValuesAsync(departmentEntryId, dto, userId, role, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Finalize entire payroll cycle
    /// </summary>
    [HttpPost("{id:guid}/finalize")]
    [RequireModuleAccess("action_payroll_cycles")]
    [ProducesResponseType(typeof(PayrollCycleDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayrollCycleDetailDto>> FinalizeCycle(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var result = await _cycleService.FinalizeCycleAsync(id, userId, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Delete payroll cycle
    /// </summary>
    [HttpDelete("{id:guid}")]
    [RequireModuleAccess("action_payroll_delete_cycle")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCycle(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        await _cycleService.DeleteCycleAsync(id, userId, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Export single department Excel sheet
    /// </summary>
    [HttpGet("departments/{departmentEntryId:guid}/export")]
    public async Task<IActionResult> ExportDepartmentExcel(Guid departmentEntryId, CancellationToken cancellationToken)
    {
        var bytes = await _cycleService.ExportDepartmentExcelAsync(departmentEntryId, cancellationToken);
        var filename = $"department_payroll_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }

    /// <summary>
    /// Import single department Excel sheet
    /// </summary>
    [HttpPost("departments/{departmentEntryId:guid}/import")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<PayrollDepartmentEntryDto>> ImportDepartmentExcel(
        Guid departmentEntryId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "فایل اکسل انتخاب نشده است" });

        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        using var stream = file.OpenReadStream();
        var result = await _cycleService.ImportDepartmentExcelAsync(departmentEntryId, stream, userId, role, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Export master consolidated Excel for entire cycle (multi-sheet by default, or single-sheet when singleSheet=true).
    /// Access is governed dynamically by MenuSettings keys:
    /// action_payroll_export_master_multi / action_payroll_export_master_single.
    /// </summary>
    [HttpGet("{id:guid}/export-master")]
    [Authorize]
    public async Task<IActionResult> ExportMasterExcel(
        Guid id,
        [FromQuery] bool singleSheet = false,
        CancellationToken cancellationToken = default)
    {
        var role = GetCurrentUserRole();
        if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var actionKey = singleSheet
                ? "action_payroll_export_master_single"
                : "action_payroll_export_master_multi";
            var setting = await _menuSettingsRepository.GetByKeyAsync(actionKey, cancellationToken);
            if (setting != null && (!setting.IsVisible || !setting.IsRoleAllowed(role)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = $"دسترسی به «{setting.Title}» برای نقش کاربری شما ({role}) مجاز نمی‌باشد.",
                    moduleKey = actionKey
                });
            }
        }

        var bytes = await _cycleService.ExportMasterExcelAsync(id, singleSheet, cancellationToken);
        var suffix = singleSheet ? "single_sheet" : "multi_sheet";
        var filename = $"payroll_master_{suffix}_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }

    /// <summary>
    /// Export grouped/pivot summary Excel aggregated by office for entire cycle.
    /// Access governed by MenuSettings key: action_payroll_export_master_pivot.
    /// </summary>
    [HttpGet("{id:guid}/export-pivot")]
    [Authorize]
    public async Task<IActionResult> ExportPivotExcel(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var role = GetCurrentUserRole();
        if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            const string actionKey = "action_payroll_export_master_pivot";
            var setting = await _menuSettingsRepository.GetByKeyAsync(actionKey, cancellationToken);
            if (setting != null && (!setting.IsVisible || !setting.IsRoleAllowed(role)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = $"دسترسی به «{setting.Title}» برای نقش کاربری شما ({role}) مجاز نمی‌باشد.",
                    moduleKey = actionKey
                });
            }
        }

        var bytes = await _cycleService.ExportPivotExcelAsync(id, cancellationToken);
        var filename = $"payroll_pivot_summary_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }

    /// <summary>
    /// Get persisted column labels, visibility, and KPI source bindings for /payroll/cycles/[id]
    /// </summary>
    [HttpGet("table-config")]
    [Authorize]
    [ProducesResponseType(typeof(PayrollCycleTableConfigDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayrollCycleTableConfigDto>> GetTableConfig(CancellationToken cancellationToken)
    {
        var row = await _dbContext.PayrollCycleTableConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == PayrollCycleTableConfig.DefaultKey, cancellationToken);

        if (row == null || string.IsNullOrWhiteSpace(row.ConfigJson))
        {
            return Ok(PayrollCycleTableConfigDto.CreateDefault());
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<PayrollCycleTableConfigDto>(row.ConfigJson);
            if (parsed == null) return Ok(PayrollCycleTableConfigDto.CreateDefault());
            // Backfill any newly added default columns (e.g. baseWelfareCap) into older saved configs
            var defaults = PayrollCycleTableConfigDto.CreateDefault();
            foreach (var defCol in defaults.Columns)
            {
                var existingCol = parsed.Columns.FirstOrDefault(c => c.Key.Equals(defCol.Key, StringComparison.OrdinalIgnoreCase));
                if (existingCol == null)
                {
                    parsed.Columns.Add(defCol);
                }
                else if (defCol.Key == "baseBudgetCap" && existingCol.Label == "سقف بودجه مصوب (ریال)")
                {
                    existingCol.Label = defCol.Label;
                }
            }
            return Ok(parsed);
        }
        catch
        {
            return Ok(PayrollCycleTableConfigDto.CreateDefault());
        }
    }

    /// <summary>
    /// Save persisted column labels, visibility, and KPI source bindings for /payroll/cycles/[id] (Admin only)
    /// </summary>
    [HttpPut("table-config")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PayrollCycleTableConfigDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayrollCycleTableConfigDto>> SaveTableConfig(
        [FromBody] PayrollCycleTableConfigDto dto,
        CancellationToken cancellationToken)
    {
        if (dto == null || dto.Columns == null || dto.Columns.Count == 0)
        {
            return BadRequest(new { error = "تنظیمات ستون‌ها نامعتبر است." });
        }

        // Always keep departmentName and actions visible
        foreach (var col in dto.Columns)
        {
            if (col.Key is "departmentName" or "actions")
                col.Visible = true;
        }

        var json = JsonSerializer.Serialize(dto);
        var userId = GetCurrentUserId();
        var existing = await _dbContext.PayrollCycleTableConfigs
            .FirstOrDefaultAsync(x => x.Id == PayrollCycleTableConfig.DefaultKey, cancellationToken);

        if (existing == null)
        {
            await _dbContext.PayrollCycleTableConfigs.AddAsync(
                PayrollCycleTableConfig.Create(json, userId),
                cancellationToken);
        }
        else
        {
            existing.Update(json, userId);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(dto);
    }

    private Guid GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub") ?? User.FindFirst("id");
        return claim != null && Guid.TryParse(claim.Value, out var id) ? id : Guid.Empty;
    }

    private string GetCurrentUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value ?? "Employee";
    }
}
