using TaxSummary.Domain.Enums;

namespace TaxSummary.Application.DTOs.TaxDebt;

public class TaxStatementEntryDto
{
    public Guid? Id { get; set; }
    public int RowOrder { get; set; }
    public string DebtType { get; set; } = "-";
    public string TxnType { get; set; } = "-";
    public string Year { get; set; } = "-";
    public string Period { get; set; } = "-";
    public string Desc { get; set; } = "-";
    public string Entity { get; set; } = "-";
    public string TxnId { get; set; } = "-";
    public string ValueDate { get; set; } = "-";
    public string ApplyDate { get; set; } = "-";
    public string SettleMark { get; set; } = "-";
    public string SettleDate { get; set; } = "-";
    public string Dir { get; set; } = "debit";
    public decimal Amount { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }

    // Optional per-row taxpayer identity tags (used during multi-taxpayer splitting & Excel->SQL sync)
    public string? RowNationalId { get; set; }
    public string? RowTaxpayerName { get; set; }
    public string? RowTaxSource { get; set; }
}

public class TaxStatementDossierSummaryDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string TaxpayerName { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? EconomicCode { get; set; }
    public string? TaxSource { get; set; }
    public string? TaxOffice { get; set; }
    public string? YearsSpan { get; set; }
    public TaxStatementSourceType SourceType { get; set; }
    public string SourceTypeLabel { get; set; } = string.Empty;
    public string? SourceFileName { get; set; }
    public Guid? SqlConnectionId { get; set; }
    public int TotalRowCount { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal NetBalance { get; set; }
    public decimal CalculatedPenaltyTotal { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class TaxStatementDossierDetailDto : TaxStatementDossierSummaryDto
{
    public string? SqlSourceConfigJson { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<TaxStatementEntryDto> Entries { get; set; } = new();
}

public class UpdateTaxStatementIdentityDto
{
    public string TaxpayerName { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? EconomicCode { get; set; }
    public string? TaxSource { get; set; }
    public string? TaxOffice { get; set; }
}

public class SqlStatementImportRequestDto
{
    public Guid ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView"; // "TableOrView" | "CustomSelect"
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string? CustomSqlQuery { get; set; }

    /// <summary>
    /// Maps canonical field names (debtType, txnType, year, period, amount, debit, credit, dir,
    /// valueDate, applyDate, settleMark, settleDate, desc, entity, txnId, taxpayerName, nationalId, taxSource)
    /// to SQL column names.
    /// </summary>
    public Dictionary<string, string> ColumnMapping { get; set; } = new();

    public string? FilterColumn { get; set; }
    public string? FilterValue { get; set; }
    public int MaxRows { get; set; } = 0; // 0 = fetch all rows (no TOP cap)

    public bool SaveDossier { get; set; } = true;
    public bool SplitByTaxpayer { get; set; } = true;
    public string DuplicateStrategy { get; set; } = "ReplaceByNationalId"; // "CreateNew" | "ReplaceByNationalId" | "AppendByNationalId"
    public List<string>? SelectedNationalIds { get; set; }
    public string? TaxpayerName { get; set; }
    public string? NationalId { get; set; }
    public string? TaxSource { get; set; }
}

public class BatchImportItemOutcomeDto
{
    public string SourceName { get; set; } = string.Empty;
    public string TaxpayerName { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? TaxSource { get; set; }
    public bool Success { get; set; }
    public string Action { get; set; } = "Created"; // "Created" | "Replaced" | "Appended" | "Preview" | "Failed"
    public int RowCount { get; set; }
    public string? Error { get; set; }
    public TaxStatementDossierSummaryDto? Dossier { get; set; }
}

public class BatchImportResultDto
{
    public int TotalItemsProcessed { get; set; }
    public int DossiersCreated { get; set; }
    public int DossiersUpdated { get; set; }
    public int FailedCount { get; set; }
    public int TotalRowsFetched { get; set; }
    public bool IsTruncated { get; set; }
    public string? TruncationWarning { get; set; }
    public List<BatchImportItemOutcomeDto> Outcomes { get; set; } = new();
    public TaxStatementDossierDetailDto? PrimaryDossier { get; set; }
}

public class SaveTaxSqlStatementSourceDto
{
    public string Title { get; set; } = string.Empty;
    public Guid ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView";
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string? CustomSqlQuery { get; set; }
    public Dictionary<string, string> ColumnMapping { get; set; } = new();
}

public class TaxSqlStatementSourceDto : SaveTaxSqlStatementSourceDto
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class SqlTaxStatementDirectoryRequestDto
{
    public Guid? SqlSourceId { get; set; }
    public Guid? ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView";
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string? CustomSqlQuery { get; set; }
    public Dictionary<string, string>? ColumnMapping { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class SqlTaxStatementDirectoryItemDto
{
    public string NationalId { get; set; } = string.Empty;
    public string TaxpayerName { get; set; } = string.Empty;
    public string? TaxSource { get; set; }
    public int RowCount { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal NetBalance { get; set; }
}

public class SqlTaxStatementDirectoryResultDto
{
    public int TotalTaxpayers { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public List<SqlTaxStatementDirectoryItemDto> Items { get; set; } = new();
}

public class SqlLiveLoadTaxpayerRequestDto
{
    public Guid? SqlSourceId { get; set; }
    public Guid? ConnectionId { get; set; }
    public string QueryMode { get; set; } = "TableOrView";
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public string? CustomSqlQuery { get; set; }
    public Dictionary<string, string>? ColumnMapping { get; set; }
    public string NationalId { get; set; } = string.Empty;
    public string? TaxpayerName { get; set; }
    public string? TaxSource { get; set; }
    public bool SaveDossier { get; set; } = false;
    public string DuplicateStrategy { get; set; } = "ReplaceByNationalId";
}

public class SqlSyncFromExcelPreviewItemDto
{
    public string NationalId { get; set; } = string.Empty;
    public string TaxpayerName { get; set; } = string.Empty;
    public string? TaxSource { get; set; }
    public int ExistingSqlRowCount { get; set; }
    public decimal ExistingSqlDebit { get; set; }
    public decimal ExistingSqlCredit { get; set; }
    public int IncomingExcelRowCount { get; set; }
    public decimal IncomingExcelDebit { get; set; }
    public decimal IncomingExcelCredit { get; set; }
}

public class SqlSyncFromExcelPreviewDto
{
    public Guid SqlSourceId { get; set; }
    public string SqlSourceTitle { get; set; } = string.Empty;
    public string TargetTable { get; set; } = string.Empty;
    public string ScopeMode { get; set; } = "NationalIdOnly"; // "NationalIdOnly" | "NationalIdAndTaxSource"
    public int TotalExcelRows { get; set; }
    public int UnaffectedSqlNationalIdsCount { get; set; }
    public int UnaffectedSqlRowCount { get; set; }
    public List<string> WritableColumns { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<SqlSyncFromExcelPreviewItemDto> Items { get; set; } = new();
    public List<TaxStatementEntryDto> ParsedEntries { get; set; } = new();
}

public class ExecuteSqlSyncFromExcelRequestDto
{
    public Guid SqlSourceId { get; set; }
    public string ScopeMode { get; set; } = "NationalIdOnly"; // "NationalIdOnly" | "NationalIdAndTaxSource"
    public List<string> ConfirmedNationalIds { get; set; } = new();
    public List<TaxStatementEntryDto> Entries { get; set; } = new();
    public bool AlsoUpdateLocalDossiers { get; set; } = true;
}

public class ExecuteSqlSyncFromExcelResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int AffectedNationalIdsCount { get; set; }
    public int DeletedSqlRows { get; set; }
    public int InsertedSqlRows { get; set; }
    public int LocalDossiersUpdated { get; set; }
}

public class BatchDeleteDossiersRequestDto
{
    public List<Guid> Ids { get; set; } = new();
}

public class SqlStatementInspectionResponseDto
{
    public Guid ConnectionId { get; set; }
    public string ConnectionName { get; set; } = string.Empty;
    public string QueryMode { get; set; } = "TableOrView";
    public string SchemaName { get; set; } = "dbo";
    public string ObjectName { get; set; } = string.Empty;
    public long TotalEstimatedRows { get; set; }
    public List<string> AvailableColumns { get; set; } = new();
    public Dictionary<string, string> SuggestedMapping { get; set; } = new();
    public List<Dictionary<string, object?>> SampleRows { get; set; } = new();
}

public class TaxStatementExportRequestDto
{
    public Guid? DossierId { get; set; }
    public string GroupBy { get; set; } = "debtType";
    public string? YearFilter { get; set; }
    public string? Search { get; set; }
    public string SortBy { get; set; } = "customOrder";
    public List<string> SelectedGroupKeys { get; set; } = new();
    public string ExportScope { get; set; } = "full"; // "full" | "penalty" | "allrows"

    // Optional inline payload when exporting unsaved / stateless analysis
    public UpdateTaxStatementIdentityDto? Identity { get; set; }
    public string? YearsSpan { get; set; }
    public List<TaxStatementEntryDto>? Entries { get; set; }
}

public class TaxDebtGroupSummaryDto
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal CreditOffset { get; set; }
    public decimal CreditPayment { get; set; }
    public decimal Net { get; set; }
    public string LastPaymentDate { get; set; } = string.Empty;
    public List<TaxStatementEntryDto> Items { get; set; } = new();
}

public class TaxDebtPenaltyMonthDto
{
    public int Index { get; set; }
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public int Days { get; set; }
    public decimal Penalty { get; set; }
}

public class TaxDebtPenaltyGroupDto
{
    public string Year { get; set; } = "-";
    public string Period { get; set; } = "-";
    public string DebtType { get; set; } = string.Empty;
    public decimal BaseAmount { get; set; }
    public string StartDate { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public bool EndDateIsToday { get; set; }
    public int DelayDays { get; set; }
    public int DelayMonths { get; set; }
    public int RemainingDays { get; set; }
    public decimal Rate { get; set; }
    public string RateLabel { get; set; } = string.Empty;
    public decimal Penalty { get; set; }
    public List<TaxDebtPenaltyMonthDto> MonthlyRows { get; set; } = new();
}
