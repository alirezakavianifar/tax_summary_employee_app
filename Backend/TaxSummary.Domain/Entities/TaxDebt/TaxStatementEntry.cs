namespace TaxSummary.Domain.Entities.TaxDebt;

/// <summary>
/// Canonical transaction ledger entry inside a Tax Statement Dossier.
/// ردیف تراکنش نرمال‌شده صورت وضعیت بدهی و بستانکاری مالیاتی
/// </summary>
public class TaxStatementEntry
{
    public Guid Id { get; private set; }
    public Guid DossierId { get; private set; }
    public int RowOrder { get; private set; }
    public string DebtType { get; private set; } = "-";
    public string TxnType { get; private set; } = "-";
    public string TaxYear { get; private set; } = "-";
    public string Period { get; private set; } = "-";
    public string Description { get; private set; } = "-";
    public string Entity { get; private set; } = "-";
    public string TxnId { get; private set; } = "-";
    public string ValueDate { get; private set; } = "-";
    public string ApplyDate { get; private set; } = "-";
    public string SettleMark { get; private set; } = "-";
    public string SettleDate { get; private set; } = "-";
    public string Direction { get; private set; } = "debit"; // "debit" | "credit"
    public decimal Amount { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }

    public TaxStatementDossier? Dossier { get; private set; }

    private TaxStatementEntry() { }

    public static TaxStatementEntry Create(
        Guid dossierId,
        int rowOrder,
        string? debtType,
        string? txnType,
        string? taxYear,
        string? period,
        string? description,
        string? entity,
        string? txnId,
        string? valueDate,
        string? applyDate,
        string? settleMark,
        string? settleDate,
        string direction,
        decimal amount,
        decimal debit,
        decimal credit)
    {
        static string CleanOrDash(string? s) =>
            string.IsNullOrWhiteSpace(s) || string.Equals(s.Trim(), "nan", StringComparison.OrdinalIgnoreCase)
                ? "-"
                : s.Trim();

        return new TaxStatementEntry
        {
            Id = Guid.NewGuid(),
            DossierId = dossierId,
            RowOrder = rowOrder,
            DebtType = CleanOrDash(debtType),
            TxnType = CleanOrDash(txnType),
            TaxYear = CleanOrDash(taxYear),
            Period = CleanOrDash(period),
            Description = CleanOrDash(description),
            Entity = CleanOrDash(entity),
            TxnId = CleanOrDash(txnId),
            ValueDate = CleanOrDash(valueDate),
            ApplyDate = CleanOrDash(applyDate),
            SettleMark = CleanOrDash(settleMark),
            SettleDate = CleanOrDash(settleDate),
            Direction = string.Equals(direction, "credit", StringComparison.OrdinalIgnoreCase) ? "credit" : "debit",
            Amount = amount,
            Debit = debit,
            Credit = credit
        };
    }
}
