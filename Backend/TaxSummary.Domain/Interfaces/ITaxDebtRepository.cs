using TaxSummary.Domain.Entities.TaxDebt;

namespace TaxSummary.Domain.Interfaces;

public interface ITaxDebtRepository
{
    Task<List<TaxStatementDossier>> GetDossiersAsync(string? search, int take = 500, CancellationToken ct = default);
    Task<TaxStatementDossier?> GetDossierWithEntriesAsync(Guid id, CancellationToken ct = default);
    Task<TaxStatementDossier?> GetDossierByIdAsync(Guid id, CancellationToken ct = default);
    Task<TaxStatementDossier?> FindByNationalIdAsync(string nationalId, string? taxSource = null, CancellationToken ct = default);
    Task AddDossierAsync(TaxStatementDossier dossier, IEnumerable<TaxStatementEntry> entries, CancellationToken ct = default);
    Task ReplaceEntriesAsync(TaxStatementDossier dossier, IEnumerable<TaxStatementEntry> newEntries, CancellationToken ct = default);
    Task AppendEntriesAsync(TaxStatementDossier dossier, IEnumerable<TaxStatementEntry> additionalEntries, CancellationToken ct = default);
    Task UpdateDossierAsync(TaxStatementDossier dossier, CancellationToken ct = default);
    Task DeleteDossierAsync(TaxStatementDossier dossier, CancellationToken ct = default);
    Task<int> DeleteDossiersBatchAsync(List<Guid> ids, CancellationToken ct = default);

    // Saved SQL Statement Sources
    Task<List<TaxSqlStatementSource>> GetSqlSourcesAsync(CancellationToken ct = default);
    Task<TaxSqlStatementSource?> GetSqlSourceByIdAsync(Guid id, CancellationToken ct = default);
    Task AddSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default);
    Task UpdateSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default);
    Task DeleteSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default);
}
