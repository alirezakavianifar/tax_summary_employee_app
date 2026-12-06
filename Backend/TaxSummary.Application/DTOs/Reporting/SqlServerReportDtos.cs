using System;
using System.Collections.Generic;

namespace TaxSummary.Application.DTOs.Reporting;

public class ExternalSqlConnectionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ServerAddress { get; set; } = string.Empty;
    public int? Port { get; set; }
    public string DatabaseName { get; set; } = string.Empty;
    public string AuthType { get; set; } = "SqlAuth";
    public string? Username { get; set; }
    public bool HasPassword { get; set; }
    public bool EncryptConnection { get; set; } = true;
    public bool TrustServerCertificate { get; set; } = true;
    public int ConnectionTimeoutSeconds { get; set; } = 15;
    public bool IsActive { get; set; } = true;
    public DateTime? LastTestedAt { get; set; }
    public bool? LastTestSuccess { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class SaveSqlConnectionRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string ServerAddress { get; set; } = string.Empty;
    public int? Port { get; set; }
    public string DatabaseName { get; set; } = string.Empty;
    public string AuthType { get; set; } = "SqlAuth";
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool EncryptConnection { get; set; } = true;
    public bool TrustServerCertificate { get; set; } = true;
    public int ConnectionTimeoutSeconds { get; set; } = 15;
}

public class TestSqlConnectionRequestDto
{
    public Guid? ConnectionId { get; set; }
    public string? ServerAddress { get; set; }
    public int? Port { get; set; }
    public string? DatabaseName { get; set; }
    public string AuthType { get; set; } = "SqlAuth";
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool EncryptConnection { get; set; } = true;
    public bool TrustServerCertificate { get; set; } = true;
    public int ConnectionTimeoutSeconds { get; set; } = 15;
}

public class TestSqlConnectionResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ServerVersion { get; set; }
    public long LatencyMs { get; set; }
}

public class SqlDatabaseObjectDto
{
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string ObjectType { get; set; } = "TABLE"; // "TABLE" | "VIEW"
    public long? EstimatedRowCount { get; set; }
}

public class SqlTableInspectionRequestDto
{
    public Guid ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView"; // "TableOrView" | "CustomSelect"
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string? CustomSqlQuery { get; set; }
    public int SampleRowsCount { get; set; } = 15;
}

public class SqlTableInspectionResultDto
{
    public Guid ConnectionId { get; set; }
    public string ConnectionName { get; set; } = string.Empty;
    public string QueryMode { get; set; } = "TableOrView";
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string ObjectType { get; set; } = "TABLE";
    public string? CustomSqlQuery { get; set; }
    public long TotalEstimatedRows { get; set; }
    public string SuggestedReportCode { get; set; } = string.Empty;
    public string SuggestedReportTitle { get; set; } = string.Empty;
    public List<string> PrimaryKeyColumns { get; set; } = new();
    public bool CanConfigureRowEditing { get; set; }
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public List<Dictionary<string, object?>> SampleRows { get; set; } = new();
}

public class CreateSqlServerReportRequestDto
{
    public Guid ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView"; // "TableOrView" | "CustomSelect"
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string ObjectType { get; set; } = "TABLE";
    public string? CustomSqlQuery { get; set; }
    public List<DynamicFilterConditionDto> BaseFilters { get; set; } = new();
    public string? OfficeScopeColumnName { get; set; }
    public string ReportCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DomainSource { get; set; }
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public List<string> QuickFilterColumns { get; set; } = new();
    public string? DefaultSortField { get; set; }
    public bool DefaultSortDescending { get; set; }
    public string? RequiredRole { get; set; }
    public int? ValidityDays { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public ReportViewSettingsDto? ViewSettings { get; set; }
    public SqlRowEditPolicyDto? RowEditPolicy { get; set; }
}

public class SqlServerReportSourceConfigDto
{
    public Guid ConnectionId { get; set; }
    public string ConnectionName { get; set; } = string.Empty;
    public string QueryMode { get; set; } = "TableOrView"; // "TableOrView" | "CustomSelect"
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string ObjectType { get; set; } = "TABLE";
    public string? CustomSqlQuery { get; set; }
    public List<DynamicFilterConditionDto> BaseFilters { get; set; } = new();
    public string? OfficeScopeColumnName { get; set; }
    public int CommandTimeoutSeconds { get; set; } = 30;
    public SqlRowEditPolicyDto? RowEditPolicy { get; set; }
}

public class SqlRowEditPolicyDto
{
    public bool Enabled { get; set; }
    public bool AllowUpdate { get; set; }
    public bool AllowInsert { get; set; }
    public bool AllowDelete { get; set; }
    public List<string> PrimaryKeyColumns { get; set; } = new();
    public List<string> AllowedRoles { get; set; } = new();
    public List<Guid> AllowedUserIds { get; set; } = new();
}

public class SqlRowEditCapabilitiesDto
{
    public bool IsSupported { get; set; }
    public bool Enabled { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanInsert { get; set; }
    public bool CanDelete { get; set; }
    public List<string> PrimaryKeyFields { get; set; } = new();
    public string? DisabledReason { get; set; }
}

public class UpdateSqlRowRequestDto
{
    public Dictionary<string, object?> KeyValues { get; set; } = new();
    public Dictionary<string, object?> Changes { get; set; } = new();
}

public class InsertSqlRowRequestDto
{
    public Dictionary<string, object?> Values { get; set; } = new();
}

public class DeleteSqlRowRequestDto
{
    public Dictionary<string, object?> KeyValues { get; set; } = new();
}

public class SqlRowMutationResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, object?>? Row { get; set; }
    public int AffectedRows { get; set; }
}

public class QuickFilterOptionDto
{
    public string FieldName { get; set; } = string.Empty;
    public string PersianLabel { get; set; } = string.Empty;
    public List<string> Values { get; set; } = new();
}

public class SqlSchemaSyncResultDto
{
    public int AddedCount { get; set; }
    public int RemovedCount { get; set; }
    public List<string> AddedColumns { get; set; } = new();
    public List<string> RemovedColumns { get; set; } = new();
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
}

public class SqlServerReportSummaryRequestDto
{
    public string? GroupByField { get; set; }
    public ReportFilterParametersDto FilterParameters { get; set; } = new();
}

public class SqlNumericSummaryMetricDto
{
    public string FieldName { get; set; } = string.Empty;
    public string PersianLabel { get; set; } = string.Empty;
    public string DataType { get; set; } = "number";
    public decimal Sum { get; set; }
    public decimal Average { get; set; }
    public decimal Min { get; set; }
    public decimal Max { get; set; }
}

public class SqlGroupBreakdownItemDto
{
    public string GroupValue { get; set; } = string.Empty;
    public long RowCount { get; set; }
    public double Percentage { get; set; }
    public decimal? PrimaryMetricSum { get; set; }
}

public class SqlServerReportSummaryResultDto
{
    public int TotalRowCount { get; set; }
    public List<SqlNumericSummaryMetricDto> KpiMetrics { get; set; } = new();
    public string? GroupByField { get; set; }
    public string? GroupByPersianLabel { get; set; }
    public string? PrimaryMetricLabel { get; set; }
    public List<SqlGroupBreakdownItemDto> Groups { get; set; } = new();
}
