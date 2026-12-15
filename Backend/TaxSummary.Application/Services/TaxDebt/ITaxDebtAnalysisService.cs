using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Domain.Common;

namespace TaxSummary.Application.Services.TaxDebt;

public interface ITaxDebtAnalysisService
{
    Task<Result<List<TaxStatementDossierSummaryDto>>> GetDossiersAsync(string? search, CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> GetDossierByIdAsync(Guid id, CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> ImportFromExcelOrCsvAsync(
        Stream stream,
        string fileName,
        Guid? userId,
        bool saveDossier = true,
        CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> ImportFromPdfAsync(
        Stream stream,
        string fileName,
        Guid? userId,
        bool saveDossier = true,
        CancellationToken ct = default);

    Task<Result<BatchImportResultDto>> ImportMultipleFilesAsync(
        IEnumerable<(Stream Stream, string FileName)> files,
        Guid? userId,
        bool saveDossier = true,
        bool splitByTaxpayer = true,
        string duplicateStrategy = "ReplaceByNationalId",
        CancellationToken ct = default);

    Task<Result<SqlStatementInspectionResponseDto>> InspectSqlSourceAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> ImportFromSqlServerAsync(
        SqlStatementImportRequestDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default);

    Task<Result<BatchImportResultDto>> ImportFromSqlServerBatchAsync(
        SqlStatementImportRequestDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default);

    Task<Result<List<TaxSqlStatementSourceDto>>> GetSqlSourcesAsync(CancellationToken ct = default);

    Task<Result<TaxSqlStatementSourceDto>> SaveSqlSourceAsync(
        SaveTaxSqlStatementSourceDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default);

    Task<Result<bool>> DeleteSqlSourceAsync(Guid id, CancellationToken ct = default);

    Task<Result<SqlTaxStatementDirectoryResultDto>> QuerySqlDirectoryAsync(
        SqlTaxStatementDirectoryRequestDto request,
        CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> LoadTaxpayerLiveFromSqlAsync(
        SqlLiveLoadTaxpayerRequestDto request,
        Guid? userId,
        CancellationToken ct = default);

    Task<Result<SqlSyncFromExcelPreviewDto>> PreviewSqlSyncFromExcelAsync(
        Guid sqlSourceId,
        Stream stream,
        string fileName,
        string scopeMode,
        CancellationToken ct = default);

    Task<Result<ExecuteSqlSyncFromExcelResultDto>> ExecuteSqlSyncFromExcelAsync(
        ExecuteSqlSyncFromExcelRequestDto request,
        Guid? userId,
        string username,
        string? ipAddress,
        CancellationToken ct = default);

    Task<Result<TaxStatementDossierDetailDto>> RefreshFromSqlServerAsync(
        Guid dossierId,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default);

    Task<Result<TaxStatementDossierSummaryDto>> UpdateDossierIdentityAsync(
        Guid id,
        UpdateTaxStatementIdentityDto request,
        CancellationToken ct = default);

    Task<Result<bool>> DeleteDossierAsync(Guid id, CancellationToken ct = default);

    Task<Result<int>> DeleteDossiersBatchAsync(List<Guid> ids, CancellationToken ct = default);

    Task<Result<(byte[] FileBytes, string FileName)>> ExportExcelAsync(
        TaxStatementExportRequestDto request,
        CancellationToken ct = default);
}
