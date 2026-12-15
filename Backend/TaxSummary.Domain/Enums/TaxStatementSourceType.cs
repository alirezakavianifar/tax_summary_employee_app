namespace TaxSummary.Domain.Enums;

/// <summary>
/// Ingestion source type for a Tax Statement Dossier
/// منبع ورودی پرونده صورت وضعیت مالیاتی
/// </summary>
public enum TaxStatementSourceType
{
    Excel = 1,
    Csv = 2,
    Pdf = 3,
    SqlServer = 4
}
