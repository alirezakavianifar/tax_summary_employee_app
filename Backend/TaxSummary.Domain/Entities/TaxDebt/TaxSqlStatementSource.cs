namespace TaxSummary.Domain.Entities.TaxDebt;

/// <summary>
/// Saved external SQL Server source profile (connection + table/query + canonical column mapping)
/// enabling multi-taxpayer directory browsing, live single-taxpayer analysis, and selective Excel-to-SQL sync.
/// منبع ذخیره شده SQL Server برای دایرکتوری زنده و بروزرسانی انتخابی صورت وضعیت مؤدیان
/// </summary>
public class TaxSqlStatementSource
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public Guid ConnectionId { get; private set; }
    public string QueryMode { get; private set; } = "TableOrView"; // "TableOrView" | "CustomSelect"
    public string SchemaName { get; private set; } = "dbo";
    public string ObjectName { get; private set; } = string.Empty;
    public string? CustomSqlQuery { get; private set; }
    public string ColumnMappingJson { get; private set; } = "{}";
    public Guid? CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public User? CreatedByUser { get; private set; }

    private TaxSqlStatementSource() { }

    public static TaxSqlStatementSource Create(
        string title,
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        string columnMappingJson,
        Guid? createdByUserId)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان منبع SQL الزامی است.", nameof(title));

        var now = DateTime.UtcNow;
        return new TaxSqlStatementSource
        {
            Id = Guid.NewGuid(),
            Title = title.Trim(),
            ConnectionId = connectionId,
            QueryMode = string.Equals(queryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase)
                ? "CustomSelect"
                : "TableOrView",
            SchemaName = string.IsNullOrWhiteSpace(schemaName) ? "dbo" : schemaName.Trim(),
            ObjectName = objectName?.Trim() ?? string.Empty,
            CustomSqlQuery = string.IsNullOrWhiteSpace(customSqlQuery) ? null : customSqlQuery.Trim(),
            ColumnMappingJson = string.IsNullOrWhiteSpace(columnMappingJson) ? "{}" : columnMappingJson,
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string title,
        string columnMappingJson,
        string? customSqlQuery = null)
    {
        if (!string.IsNullOrWhiteSpace(title))
            Title = title.Trim();
        if (!string.IsNullOrWhiteSpace(columnMappingJson))
            ColumnMappingJson = columnMappingJson;
        if (customSqlQuery != null)
            CustomSqlQuery = string.IsNullOrWhiteSpace(customSqlQuery) ? null : customSqlQuery.Trim();
        UpdatedAt = DateTime.UtcNow;
    }
}
