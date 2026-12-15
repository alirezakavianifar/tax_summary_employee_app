using TaxSummary.Domain.Enums;

namespace TaxSummary.Domain.Entities.TaxDebt;

/// <summary>
/// Represents an analyzed taxpayer debt &amp; credit statement dossier imported from Excel/CSV, PDF, or SQL Server.
/// پرونده تحلیل بدهی و صورت وضعیت مالیاتی مؤدی
/// </summary>
public class TaxStatementDossier
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string TaxpayerName { get; private set; } = string.Empty;
    public string? NationalId { get; private set; }
    public string? EconomicCode { get; private set; }
    public string? TaxSource { get; private set; }
    public string? TaxOffice { get; private set; }
    public string? YearsSpan { get; private set; }
    public TaxStatementSourceType SourceType { get; private set; }
    public string? SourceFileName { get; private set; }
    public Guid? SqlConnectionId { get; private set; }
    public string? SqlSourceConfigJson { get; private set; }
    public int TotalRowCount { get; private set; }
    public decimal TotalDebit { get; private set; }
    public decimal TotalCredit { get; private set; }
    public decimal NetBalance { get; private set; }
    public decimal CalculatedPenaltyTotal { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public User? CreatedByUser { get; private set; }
    public ICollection<TaxStatementEntry> Entries { get; private set; } = new List<TaxStatementEntry>();

    private TaxStatementDossier() { }

    public static TaxStatementDossier Create(
        string taxpayerName,
        string? nationalId,
        string? economicCode,
        string? taxSource,
        string? taxOffice,
        string? yearsSpan,
        TaxStatementSourceType sourceType,
        string? sourceFileName,
        Guid? sqlConnectionId,
        string? sqlSourceConfigJson,
        Guid? createdByUserId)
    {
        var cleanName = string.IsNullOrWhiteSpace(taxpayerName)
            ? "پرونده مالیاتی بارگذاری‌شده"
            : taxpayerName.Trim();

        var now = DateTime.UtcNow;
        return new TaxStatementDossier
        {
            Id = Guid.NewGuid(),
            Title = cleanName,
            TaxpayerName = cleanName,
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            EconomicCode = string.IsNullOrWhiteSpace(economicCode) ? null : economicCode.Trim(),
            TaxSource = string.IsNullOrWhiteSpace(taxSource) ? null : taxSource.Trim(),
            TaxOffice = string.IsNullOrWhiteSpace(taxOffice) ? null : taxOffice.Trim(),
            YearsSpan = string.IsNullOrWhiteSpace(yearsSpan) ? null : yearsSpan.Trim(),
            SourceType = sourceType,
            SourceFileName = string.IsNullOrWhiteSpace(sourceFileName) ? null : sourceFileName.Trim(),
            SqlConnectionId = sqlConnectionId,
            SqlSourceConfigJson = sqlSourceConfigJson,
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void UpdateIdentity(
        string taxpayerName,
        string? nationalId,
        string? economicCode,
        string? taxSource,
        string? taxOffice)
    {
        var cleanName = string.IsNullOrWhiteSpace(taxpayerName)
            ? "پرونده مالیاتی بارگذاری‌شده"
            : taxpayerName.Trim();

        Title = cleanName;
        TaxpayerName = cleanName;
        NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
        EconomicCode = string.IsNullOrWhiteSpace(economicCode) ? null : economicCode.Trim();
        TaxSource = string.IsNullOrWhiteSpace(taxSource) ? null : taxSource.Trim();
        TaxOffice = string.IsNullOrWhiteSpace(taxOffice) ? null : taxOffice.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateTotals(
        int totalRowCount,
        decimal totalDebit,
        decimal totalCredit,
        decimal calculatedPenaltyTotal,
        string? yearsSpan)
    {
        TotalRowCount = totalRowCount;
        TotalDebit = totalDebit;
        TotalCredit = totalCredit;
        NetBalance = totalDebit - totalCredit;
        CalculatedPenaltyTotal = calculatedPenaltyTotal;
        if (!string.IsNullOrWhiteSpace(yearsSpan))
            YearsSpan = yearsSpan.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateSqlSyncMetadata(Guid? sqlConnectionId, string? sqlSourceConfigJson)
    {
        SqlConnectionId = sqlConnectionId;
        SqlSourceConfigJson = sqlSourceConfigJson;
        UpdatedAt = DateTime.UtcNow;
    }
}
