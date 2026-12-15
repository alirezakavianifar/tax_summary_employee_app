using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Domain.Common;

namespace TaxSummary.Application.Services.Reporting;

public interface ISqlServerReportService
{
    Task<Result<List<ExternalSqlConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default);

    Task<Result<ExternalSqlConnectionDto>> CreateConnectionAsync(
        SaveSqlConnectionRequestDto request,
        Guid? createdByUserId,
        CancellationToken ct = default);

    Task<Result<ExternalSqlConnectionDto>> UpdateConnectionAsync(
        Guid id,
        SaveSqlConnectionRequestDto request,
        CancellationToken ct = default);

    Task<Result<bool>> DeleteConnectionAsync(Guid id, CancellationToken ct = default);

    Task<Result<TestSqlConnectionResultDto>> TestConnectionAsync(
        TestSqlConnectionRequestDto request,
        CancellationToken ct = default);

    Task<Result<List<SqlDatabaseObjectDto>>> ListObjectsAsync(
        Guid connectionId,
        CancellationToken ct = default);

    Task<Result<SqlTableInspectionResultDto>> InspectObjectAsync(
        SqlTableInspectionRequestDto request,
        CancellationToken ct = default);

    Task<Result<ReportDefinitionDto>> CreateSqlServerReportAsync(
        CreateSqlServerReportRequestDto request,
        Guid? createdByUserId,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<(List<Dictionary<string, object?>> Rows, Dictionary<string, object?> Summary, int TotalCount)>> QuerySqlServerReportAsync(
        string reportCode,
        ReportFilterParametersDto parameters,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<List<QuickFilterOptionDto>>> GetQuickFilterOptionsAsync(
        string reportCode,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<SqlSchemaSyncResultDto>> SyncSchemaAsync(
        string reportCode,
        CancellationToken ct = default);

    Task<Result<SqlServerReportSummaryResultDto>> GetReportSummaryAsync(
        string reportCode,
        SqlServerReportSummaryRequestDto request,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<PivotGroupedDataPayloadDto>> QuerySqlServerPivotAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<ReportColumnMetadataDto> columns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<List<string>>> GetSqlServerFieldDistinctValuesAsync(
        string reportCode,
        PivotFieldValuesRequestDto request,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<TaxpayerDirectoryResultDto>> QuerySqlServerDrilldownDirectoryAsync(
        string reportCode,
        TaxpayerDirectoryQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<TaxpayerSummaryResultDto>> QuerySqlServerDrilldownSummaryAsync(
        string reportCode,
        TaxpayerSummaryQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<TaxpayerDetailResultDto>> QuerySqlServerDrilldownDetailsAsync(
        string reportCode,
        TaxpayerDetailQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default);

    Task<Result<SqlRowEditCapabilitiesDto>> GetRowEditCapabilitiesAsync(
        string reportCode,
        Guid userId,
        string? userRole,
        CancellationToken ct = default);

    Task<Result<SqlRowMutationResultDto>> UpdateRowAsync(
        string reportCode,
        UpdateSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default);

    Task<Result<SqlRowMutationResultDto>> InsertRowAsync(
        string reportCode,
        InsertSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default);

    Task<Result<SqlRowMutationResultDto>> DeleteRowAsync(
        string reportCode,
        DeleteSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default);

    Task<Result<(List<string> Columns, List<Dictionary<string, object?>> Rows)>> ExecuteReadOnlyRawQueryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        string? filterColumn,
        string? filterValue,
        int maxRows = 10000,
        CancellationToken ct = default);

    Task<Result<(List<string> Columns, List<Dictionary<string, object?>> Rows)>> ExecuteReadOnlyMultiFilterQueryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        string? filterColumn,
        List<string>? filterValues,
        int maxRows = 50000,
        CancellationToken ct = default);

    Task<Result<SqlTaxStatementDirectoryResultDto>> QueryTaxStatementDirectoryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        Dictionary<string, string> columnMapping,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<Result<SqlSyncFromExcelPreviewDto>> PreviewTaxStatementSqlSyncAsync(
        Guid sqlSourceId,
        string sqlSourceTitle,
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        Dictionary<string, string> columnMapping,
        string scopeMode,
        List<TaxStatementEntryDto> parsedEntries,
        CancellationToken ct = default);

    Task<Result<ExecuteSqlSyncFromExcelResultDto>> ExecuteTaxStatementSqlSyncAsync(
        Guid connectionId,
        string schemaName,
        string objectName,
        Dictionary<string, string> columnMapping,
        string scopeMode,
        List<string> confirmedNationalIds,
        List<TaxStatementEntryDto> entries,
        Guid? userId,
        string username,
        string? ipAddress,
        CancellationToken ct = default);
}
