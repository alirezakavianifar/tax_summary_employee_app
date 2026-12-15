using Microsoft.EntityFrameworkCore;
using TaxSummary.Domain.Entities.TaxDebt;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Repositories;

public class TaxDebtRepository : ITaxDebtRepository
{
    private readonly TaxSummaryDbContext _db;

    public TaxDebtRepository(TaxSummaryDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<List<TaxStatementDossier>> GetDossiersAsync(string? search, int take = 500, CancellationToken ct = default)
    {
        var query = _db.TaxStatementDossiers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.TaxpayerName.ToLower().Contains(term) ||
                (d.NationalId != null && d.NationalId.ToLower().Contains(term)) ||
                (d.TaxSource != null && d.TaxSource.ToLower().Contains(term)));
        }

        return await query
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .Take(Math.Clamp(take, 1, 2000))
            .ToListAsync(ct);
    }

    public async Task<TaxStatementDossier?> GetDossierWithEntriesAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.TaxStatementDossiers
            .Include(d => d.Entries.OrderBy(e => e.RowOrder))
            .FirstOrDefaultAsync(d => d.Id == id, ct);
    }

    public async Task<TaxStatementDossier?> GetDossierByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.TaxStatementDossiers.FirstOrDefaultAsync(d => d.Id == id, ct);
    }

    public async Task<TaxStatementDossier?> FindByNationalIdAsync(
        string nationalId,
        string? taxSource = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(nationalId)) return null;
        var nid = nationalId.Trim();

        var query = _db.TaxStatementDossiers
            .Where(d => d.NationalId == nid);

        if (!string.IsNullOrWhiteSpace(taxSource))
        {
            var ts = taxSource.Trim();
            var exact = await query
                .Where(d => d.TaxSource == ts)
                .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (exact != null) return exact;
        }

        return await query
            .OrderByDescending(d => d.UpdatedAt ?? d.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddDossierAsync(
        TaxStatementDossier dossier,
        IEnumerable<TaxStatementEntry> entries,
        CancellationToken ct = default)
    {
        await _db.TaxStatementDossiers.AddAsync(dossier, ct);
        await _db.TaxStatementEntries.AddRangeAsync(entries, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task ReplaceEntriesAsync(
        TaxStatementDossier dossier,
        IEnumerable<TaxStatementEntry> newEntries,
        CancellationToken ct = default)
    {
        var existing = await _db.TaxStatementEntries
            .Where(e => e.DossierId == dossier.Id)
            .ToListAsync(ct);

        if (existing.Count > 0)
            _db.TaxStatementEntries.RemoveRange(existing);

        await _db.TaxStatementEntries.AddRangeAsync(newEntries, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AppendEntriesAsync(
        TaxStatementDossier dossier,
        IEnumerable<TaxStatementEntry> additionalEntries,
        CancellationToken ct = default)
    {
        await _db.TaxStatementEntries.AddRangeAsync(additionalEntries, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateDossierAsync(TaxStatementDossier dossier, CancellationToken ct = default)
    {
        _db.TaxStatementDossiers.Update(dossier);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteDossierAsync(TaxStatementDossier dossier, CancellationToken ct = default)
    {
        _db.TaxStatementDossiers.Remove(dossier);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<int> DeleteDossiersBatchAsync(List<Guid> ids, CancellationToken ct = default)
    {
        if (ids == null || ids.Count == 0) return 0;
        var targets = await _db.TaxStatementDossiers
            .Where(d => ids.Contains(d.Id))
            .ToListAsync(ct);
        if (targets.Count == 0) return 0;
        _db.TaxStatementDossiers.RemoveRange(targets);
        await _db.SaveChangesAsync(ct);
        return targets.Count;
    }

    public async Task<List<TaxSqlStatementSource>> GetSqlSourcesAsync(CancellationToken ct = default)
    {
        return await _db.TaxSqlStatementSources
            .AsNoTracking()
            .OrderByDescending(s => s.UpdatedAt ?? s.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<TaxSqlStatementSource?> GetSqlSourceByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.TaxSqlStatementSources.FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task AddSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default)
    {
        await _db.TaxSqlStatementSources.AddAsync(source, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default)
    {
        _db.TaxSqlStatementSources.Update(source);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteSqlSourceAsync(TaxSqlStatementSource source, CancellationToken ct = default)
    {
        _db.TaxSqlStatementSources.Remove(source);
        await _db.SaveChangesAsync(ct);
    }
}
