using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Application.Services.TaxDebt;

namespace TaxSummary.Api.Controllers;

/// <summary>
/// Controller for Tax Debt &amp; Statement Analysis Workbench (میزکار صورت وضعیت مالیاتی)
/// Supports multi-file Excel/CSV &amp; PDF batch ingestion, multi-taxpayer SQL Server directory &amp; live loading,
/// selective Excel-to-SQL Server sync-back, penalty calculations, and EPPlus RTL Excel export.
/// </summary>
[Authorize]
[RequireModuleAccess("module_tax_debt")]
[EnableRateLimiting("GeneralPolicy")]
[ApiController]
[Route("api/tax-debt")]
[Produces("application/json")]
public class TaxDebtController : ControllerBase
{
    private readonly ITaxDebtAnalysisService _taxDebtService;
    private readonly ISqlServerReportService _sqlServerReportService;
    private readonly IValidator<UpdateTaxStatementIdentityDto> _identityValidator;
    private readonly IValidator<SqlStatementImportRequestDto> _sqlImportValidator;
    private readonly IValidator<SaveTaxSqlStatementSourceDto> _sqlSourceValidator;
    private readonly IValidator<ExecuteSqlSyncFromExcelRequestDto> _sqlSyncValidator;
    private readonly ILogger<TaxDebtController> _logger;

    private const long MaxUploadSizeBytes = 30 * 1024 * 1024; // 30 MB per file

    public TaxDebtController(
        ITaxDebtAnalysisService taxDebtService,
        ISqlServerReportService sqlServerReportService,
        IValidator<UpdateTaxStatementIdentityDto> identityValidator,
        IValidator<SqlStatementImportRequestDto> sqlImportValidator,
        IValidator<SaveTaxSqlStatementSourceDto> sqlSourceValidator,
        IValidator<ExecuteSqlSyncFromExcelRequestDto> sqlSyncValidator,
        ILogger<TaxDebtController> logger)
    {
        _taxDebtService = taxDebtService ?? throw new ArgumentNullException(nameof(taxDebtService));
        _sqlServerReportService = sqlServerReportService ?? throw new ArgumentNullException(nameof(sqlServerReportService));
        _identityValidator = identityValidator ?? throw new ArgumentNullException(nameof(identityValidator));
        _sqlImportValidator = sqlImportValidator ?? throw new ArgumentNullException(nameof(sqlImportValidator));
        _sqlSourceValidator = sqlSourceValidator ?? throw new ArgumentNullException(nameof(sqlSourceValidator));
        _sqlSyncValidator = sqlSyncValidator ?? throw new ArgumentNullException(nameof(sqlSyncValidator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("dossiers")]
    [ProducesResponseType(typeof(List<TaxStatementDossierSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TaxStatementDossierSummaryDto>>> GetDossiers(
        [FromQuery] string? search,
        CancellationToken ct)
    {
        var result = await _taxDebtService.GetDossiersAsync(search, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpGet("dossiers/{id:guid}")]
    [ProducesResponseType(typeof(TaxStatementDossierDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaxStatementDossierDetailDto>> GetDossierById(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var result = await _taxDebtService.GetDossierByIdAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("import/file")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [ProducesResponseType(typeof(TaxStatementDossierDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaxStatementDossierDetailDto>> ImportFile(
        IFormFile file,
        [FromQuery] bool saveDossier = true,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "لطفاً یک فایل معتبر انتخاب نمایید." });

        if (file.Length > MaxUploadSizeBytes)
            return BadRequest(new { error = "حجم فایل نباید بیشتر از ۳۰ مگابایت باشد." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var userId = GetCurrentUserId();

        await using var stream = file.OpenReadStream();
        if (ext is ".xlsx" or ".csv")
        {
            var res = await _taxDebtService.ImportFromExcelOrCsvAsync(stream, file.FileName, userId, saveDossier, ct);
            if (res.IsFailure) return BadRequest(new { error = res.Error });
            return Ok(res.Value);
        }

        if (ext == ".pdf")
        {
            var res = await _taxDebtService.ImportFromPdfAsync(stream, file.FileName, userId, saveDossier, ct);
            if (res.IsFailure) return BadRequest(new { error = res.Error });
            return Ok(res.Value);
        }

        return BadRequest(new { error = "فقط فایل‌های اکسل (.xlsx)، CSV (.csv) و PDF (.pdf) پشتیبانی می‌شوند." });
    }

    [HttpPost("import/files")]
    [RequestSizeLimit(100 * 1024 * 1024)] // 100 MB total batch
    [ProducesResponseType(typeof(BatchImportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BatchImportResultDto>> ImportMultipleFiles(
        [FromForm] List<IFormFile> files,
        [FromQuery] bool saveDossier = true,
        [FromQuery] bool splitByTaxpayer = true,
        [FromQuery] string duplicateStrategy = "ReplaceByNationalId",
        CancellationToken ct = default)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { error = "حداقل یک فایل باید انتخاب شود." });

        var openedStreams = new List<(Stream Stream, string FileName)>();
        try
        {
            foreach (var f in files)
            {
                if (f.Length == 0) continue;
                if (f.Length > MaxUploadSizeBytes)
                    return BadRequest(new { error = $"حجم فایل «{f.FileName}» نباید بیشتر از ۳۰ مگابایت باشد." });

                openedStreams.Add((f.OpenReadStream(), f.FileName));
            }

            if (openedStreams.Count == 0)
                return BadRequest(new { error = "تمام فایل‌های انتخاب‌شده خالی هستند." });

            var result = await _taxDebtService.ImportMultipleFilesAsync(
                openedStreams,
                GetCurrentUserId(),
                saveDossier,
                splitByTaxpayer,
                duplicateStrategy,
                ct);

            if (result.IsFailure)
                return BadRequest(new { error = result.Error });

            return Ok(result.Value);
        }
        finally
        {
            foreach (var (s, _) in openedStreams)
                await s.DisposeAsync();
        }
    }

    [HttpGet("sql/connections")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(List<ExternalSqlConnectionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ExternalSqlConnectionDto>>> GetSqlConnections(CancellationToken ct)
    {
        var result = await _sqlServerReportService.GetConnectionsAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpGet("sql/connections/{id:guid}/objects")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(List<SqlDatabaseObjectDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<SqlDatabaseObjectDto>>> ListSqlObjects(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var result = await _sqlServerReportService.ListObjectsAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("sql/inspect")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(SqlStatementInspectionResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SqlStatementInspectionResponseDto>> InspectSqlSource(
        [FromBody] SqlTableInspectionRequestDto request,
        CancellationToken ct)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(GetCurrentUserRole(), "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "بررسی و اجرای کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه (Admin) مجاز است." });
        }

        var result = await _taxDebtService.InspectSqlSourceAsync(
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("import/sql")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(TaxStatementDossierDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TaxStatementDossierDetailDto>> ImportFromSql(
        [FromBody] SqlStatementImportRequestDto request,
        CancellationToken ct)
    {
        var validation = await _sqlImportValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _taxDebtService.ImportFromSqlServerAsync(
            request,
            GetCurrentUserId(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("import/sql-batch")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(BatchImportResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BatchImportResultDto>> ImportFromSqlBatch(
        [FromBody] SqlStatementImportRequestDto request,
        CancellationToken ct)
    {
        var validation = await _sqlImportValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _taxDebtService.ImportFromSqlServerBatchAsync(
            request,
            GetCurrentUserId(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpGet("sql/sources")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(List<TaxSqlStatementSourceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TaxSqlStatementSourceDto>>> GetSqlSources(CancellationToken ct)
    {
        var result = await _taxDebtService.GetSqlSourcesAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("sql/sources")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(TaxSqlStatementSourceDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TaxSqlStatementSourceDto>> SaveSqlSource(
        [FromBody] SaveTaxSqlStatementSourceDto request,
        CancellationToken ct)
    {
        var validation = await _sqlSourceValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _taxDebtService.SaveSqlSourceAsync(request, GetCurrentUserId(), GetCurrentUserRole(), ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpDelete("sql/sources/{id:guid}")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    public async Task<IActionResult> DeleteSqlSource([FromRoute] Guid id, CancellationToken ct)
    {
        var result = await _taxDebtService.DeleteSqlSourceAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "منبع SQL با موفقیت حذف شد." });
    }

    [HttpPost("sql/directory")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(SqlTaxStatementDirectoryResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SqlTaxStatementDirectoryResultDto>> QuerySqlDirectory(
        [FromBody] SqlTaxStatementDirectoryRequestDto request,
        CancellationToken ct)
    {
        var result = await _taxDebtService.QuerySqlDirectoryAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("sql/live-load")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(TaxStatementDossierDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TaxStatementDossierDetailDto>> LoadTaxpayerLiveFromSql(
        [FromBody] SqlLiveLoadTaxpayerRequestDto request,
        CancellationToken ct)
    {
        var result = await _taxDebtService.LoadTaxpayerLiveFromSqlAsync(request, GetCurrentUserId(), ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("sql/sync-from-excel/preview")]
    [RequireModuleAccess("action_tax_debt_sql_write")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [ProducesResponseType(typeof(SqlSyncFromExcelPreviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SqlSyncFromExcelPreviewDto>> PreviewSqlSyncFromExcel(
        [FromForm] Guid sqlSourceId,
        [FromForm] IFormFile file,
        [FromForm] string scopeMode = "NationalIdOnly",
        CancellationToken ct = default)
    {
        if (sqlSourceId == Guid.Empty)
            return BadRequest(new { error = "انتخاب منبع SQL Server الزامی است." });
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "لطفاً فایل اکسل یا CSV را انتخاب کنید." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".xlsx" or ".csv"))
            return BadRequest(new { error = "برای بروزرسانی SQL Server فقط فایل‌های اکسل (.xlsx) و CSV پشتیبانی می‌شوند." });

        await using var stream = file.OpenReadStream();
        var result = await _taxDebtService.PreviewSqlSyncFromExcelAsync(sqlSourceId, stream, file.FileName, scopeMode, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("sql/sync-from-excel/execute")]
    [RequireModuleAccess("action_tax_debt_sql_write")]
    [ProducesResponseType(typeof(ExecuteSqlSyncFromExcelResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExecuteSqlSyncFromExcelResultDto>> ExecuteSqlSyncFromExcel(
        [FromBody] ExecuteSqlSyncFromExcelRequestDto request,
        CancellationToken ct)
    {
        var validation = await _sqlSyncValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var username = User.FindFirst("username")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value ?? "unknown";

        var result = await _taxDebtService.ExecuteSqlSyncFromExcelAsync(
            request,
            GetCurrentUserId(),
            username,
            ip,
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPost("dossiers/{id:guid}/refresh-sql")]
    [RequireModuleAccess("action_tax_debt_import_sql")]
    [ProducesResponseType(typeof(TaxStatementDossierDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TaxStatementDossierDetailDto>> RefreshFromSql(
        [FromRoute] Guid id,
        CancellationToken ct)
    {
        var result = await _taxDebtService.RefreshFromSqlServerAsync(
            id,
            GetCurrentUserId(),
            GetCurrentUserRole(),
            ct);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpPatch("dossiers/{id:guid}/identity")]
    [ProducesResponseType(typeof(TaxStatementDossierSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TaxStatementDossierSummaryDto>> UpdateIdentity(
        [FromRoute] Guid id,
        [FromBody] UpdateTaxStatementIdentityDto request,
        CancellationToken ct)
    {
        var validation = await _identityValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return BadRequest(new { error = validation.Errors[0].ErrorMessage });

        var result = await _taxDebtService.UpdateDossierIdentityAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    [HttpDelete("dossiers/{id:guid}")]
    [RequireModuleAccess("action_tax_debt_delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteDossier([FromRoute] Guid id, CancellationToken ct)
    {
        var result = await _taxDebtService.DeleteDossierAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "پرونده صورت وضعیت با موفقیت حذف گردید." });
    }

    [HttpPost("dossiers/batch-delete")]
    [RequireModuleAccess("action_tax_debt_delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteDossiersBatch(
        [FromBody] BatchDeleteDossiersRequestDto request,
        CancellationToken ct)
    {
        var result = await _taxDebtService.DeleteDossiersBatchAsync(request.Ids, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { deletedCount = result.Value, message = $"{result.Value} پرونده با موفقیت حذف گردید." });
    }

    [HttpPost("export/excel")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportExcel(
        [FromBody] TaxStatementExportRequestDto request,
        CancellationToken ct)
    {
        var result = await _taxDebtService.ExportExcelAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        var (bytes, fileName) = result.Value;
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value
                    ?? User.FindFirst("id")?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }

    private string? GetCurrentUserRole() => User.FindFirst(ClaimTypes.Role)?.Value;
}
