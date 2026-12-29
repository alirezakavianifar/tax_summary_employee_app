using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs.Office;
using TaxSummary.Application.Services;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services;

public class OfficeService : IOfficeService
{
    private readonly TaxSummaryDbContext _context;

    public OfficeService(TaxSummaryDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IEnumerable<OfficeDto>> GetAllOfficesAsync(CancellationToken cancellationToken = default)
    {
        var offices = await _context.Offices
            .AsNoTracking()
            .OrderBy(o => o.Code)
            .ToListAsync(cancellationToken);

        var empCounts = await _context.Employees
            .Where(e => e.OfficeId != null)
            .GroupBy(e => e.OfficeId!.Value)
            .Select(g => new { OfficeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficeId, x => x.Count, cancellationToken);

        var userCounts = await _context.UserOffices
            .GroupBy(uo => uo.OfficeId)
            .Select(g => new { OfficeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficeId, x => x.Count, cancellationToken);

        var refundCounts = await _context.TaxRefundCases
            .Where(r => r.OfficeId != null)
            .GroupBy(r => r.OfficeId!.Value)
            .Select(g => new { OfficeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficeId, x => x.Count, cancellationToken);

        var auditCounts = await _context.SanimAuditAssessments
            .Where(s => s.OfficeId != null)
            .GroupBy(s => s.OfficeId!.Value)
            .Select(g => new { OfficeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficeId, x => x.Count, cancellationToken);

        var presetCounts = await _context.SavedReportPresets
            .Where(p => p.OfficeId != null)
            .GroupBy(p => p.OfficeId!.Value)
            .Select(g => new { OfficeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfficeId, x => x.Count, cancellationToken);

        return offices.Select(o => MapToDto(
            o,
            empCounts.GetValueOrDefault(o.Id, 0),
            userCounts.GetValueOrDefault(o.Id, 0),
            refundCounts.GetValueOrDefault(o.Id, 0),
            auditCounts.GetValueOrDefault(o.Id, 0),
            presetCounts.GetValueOrDefault(o.Id, 0)));
    }

    public async Task<OfficeDto?> GetOfficeByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var office = await _context.Offices
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (office == null) return null;

        var empCount = await _context.Employees.CountAsync(e => e.OfficeId == id, cancellationToken);
        var userCount = await _context.UserOffices.CountAsync(uo => uo.OfficeId == id, cancellationToken);
        var refundCount = await _context.TaxRefundCases.CountAsync(r => r.OfficeId == id, cancellationToken);
        var auditCount = await _context.SanimAuditAssessments.CountAsync(s => s.OfficeId == id, cancellationToken);
        var presetCount = await _context.SavedReportPresets.CountAsync(p => p.OfficeId == id, cancellationToken);

        return MapToDto(office, empCount, userCount, refundCount, auditCount, presetCount);
    }

    public async Task<OfficeDto> CreateOfficeAsync(CreateOfficeRequestDto dto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Code))
            throw new ArgumentException("کد اداره الزامی است", nameof(dto.Code));

        var normalizedCode = dto.Code.Trim();
        var exists = await _context.Offices.AnyAsync(o => o.Code.ToLower() == normalizedCode.ToLower(), cancellationToken);
        if (exists)
            throw new InvalidOperationException($"اداره با کد '{normalizedCode}' قبلاً ثبت شده است");

        var office = Office.Create(normalizedCode, dto.Name, dto.Description);
        await _context.Offices.AddAsync(office, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(office, 0, 0, 0, 0, 0);
    }

    public async Task<OfficeDto?> UpdateOfficeAsync(Guid id, UpdateOfficeRequestDto dto, CancellationToken cancellationToken = default)
    {
        var office = await _context.Offices.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (office == null) return null;

        office.Update(dto.Name, dto.Description, dto.IsActive);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetOfficeByIdAsync(id, cancellationToken);
    }

    public async Task<bool> DeleteOfficeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var office = await _context.Offices.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (office == null) return false;

        var empCount = await _context.Employees.CountAsync(e => e.OfficeId == id, cancellationToken);
        var userCount = await _context.UserOffices.CountAsync(uo => uo.OfficeId == id, cancellationToken);
        var refundCount = await _context.TaxRefundCases.CountAsync(r => r.OfficeId == id, cancellationToken);
        var auditCount = await _context.SanimAuditAssessments.CountAsync(s => s.OfficeId == id, cancellationToken);
        var presetCount = await _context.SavedReportPresets.CountAsync(p => p.OfficeId == id, cancellationToken);

        if (empCount + userCount + refundCount + auditCount + presetCount > 0)
        {
            throw new InvalidOperationException(
                $"این اداره دارای رکوردهای مرتبط است (کارمند: {empCount}، کاربر: {userCount}، استرداد: {refundCount}، حسابرسی: {auditCount}، قالب گزارش: {presetCount}) و قابل حذف نیست. لطفاً آن را غیرفعال کنید یا با اداره دیگری ادغام نمایید.");
        }

        _context.Offices.Remove(office);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<MergeOfficesResultDto> MergeOfficesAsync(MergeOfficesRequestDto dto, CancellationToken cancellationToken = default)
    {
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));

        var sourceIds = dto.SourceOfficeIds
            .Where(id => id != Guid.Empty && id != dto.TargetOfficeId)
            .Distinct()
            .ToHashSet();

        if (sourceIds.Count == 0)
            throw new ArgumentException("حداقل یک اداره مبدا برای ادغام باید انتخاب شود.", nameof(dto.SourceOfficeIds));

        var target = await _context.Offices.FirstOrDefaultAsync(o => o.Id == dto.TargetOfficeId, cancellationToken)
            ?? throw new KeyNotFoundException("اداره مقصد یافت نشد.");

        var sources = await _context.Offices
            .Where(o => sourceIds.Contains(o.Id))
            .ToListAsync(cancellationToken);

        if (sources.Count == 0)
            throw new KeyNotFoundException("هیچ‌یک از ادارات مبدا یافت نشدند.");

        var actualSourceIds = sources.Select(s => s.Id).ToHashSet();
        var useTransaction = _context.Database.IsRelational();
        await using var transaction = useTransaction
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        // 1. Repoint Employees
        var empsToMove = await _context.Employees
            .Where(e => e.OfficeId != null && actualSourceIds.Contains(e.OfficeId.Value))
            .ToListAsync(cancellationToken);
        foreach (var emp in empsToMove)
        {
            emp.SetOffice(target.Id);
        }

        // 2. Repoint UserOffices (deduplicating (UserId, OfficeId))
        var existingTargetUserIds = (await _context.UserOffices
            .Where(uo => uo.OfficeId == target.Id)
            .Select(uo => uo.UserId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var sourceUserOffices = await _context.UserOffices
            .Where(uo => actualSourceIds.Contains(uo.OfficeId))
            .ToListAsync(cancellationToken);
        var userOfficesMoved = 0;
        foreach (var uo in sourceUserOffices)
        {
            _context.UserOffices.Remove(uo);
            if (existingTargetUserIds.Add(uo.UserId))
            {
                _context.UserOffices.Add(UserOffice.Create(uo.UserId, target.Id));
                userOfficesMoved++;
            }
        }

        // 3. Repoint TaxRefundCases, SanimAuditAssessments, SavedReportPresets
        var refundsToMove = await _context.TaxRefundCases
            .Where(r => r.OfficeId != null && actualSourceIds.Contains(r.OfficeId.Value))
            .ToListAsync(cancellationToken);
        foreach (var r in refundsToMove)
        {
            _context.Entry(r).Property("OfficeId").CurrentValue = target.Id;
        }

        var sanimToMove = await _context.SanimAuditAssessments
            .Where(s => s.OfficeId != null && actualSourceIds.Contains(s.OfficeId.Value))
            .ToListAsync(cancellationToken);
        foreach (var s in sanimToMove)
        {
            _context.Entry(s).Property("OfficeId").CurrentValue = target.Id;
        }

        var presetsToMove = await _context.SavedReportPresets
            .Where(p => p.OfficeId != null && actualSourceIds.Contains(p.OfficeId.Value))
            .ToListAsync(cancellationToken);
        foreach (var p in presetsToMove)
        {
            _context.Entry(p).Property("OfficeId").CurrentValue = target.Id;
        }

        // 4. Remove source offices
        _context.Offices.RemoveRange(sources);
        await _context.SaveChangesAsync(cancellationToken);

        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new MergeOfficesResultDto
        {
            TargetOfficeId = target.Id,
            MergedCount = sources.Count,
            EmployeesMoved = empsToMove.Count,
            UserOfficesMoved = userOfficesMoved,
            RefundCasesMoved = refundsToMove.Count,
            AuditAssessmentsMoved = sanimToMove.Count,
            SavedPresetsMoved = presetsToMove.Count
        };
    }

    public async Task<AutoMergeDuplicatesResultDto> AutoMergeDuplicatesAsync(CancellationToken cancellationToken = default)
    {
        var merged = await DbInitializer.MergeDuplicateOfficesAsync(_context);
        return new AutoMergeDuplicatesResultDto { MergedCount = merged };
    }

    private static OfficeDto MapToDto(
        Office office,
        int employeeCount,
        int userCount,
        int refundCaseCount,
        int auditAssessmentCount,
        int savedPresetCount)
    {
        var normalized = OfficeNameNormalizer.NormalizePersian(office.Code);
        var isAuditGroup = normalized.Length == 6
            && normalized.StartsWith("16", StringComparison.Ordinal)
            && !normalized.EndsWith("00", StringComparison.Ordinal)
            && normalized.All(char.IsAsciiDigit);

        var canonical = OfficeNameNormalizer.GetCanonicalKey(office.Code);

        return new OfficeDto
        {
            Id = office.Id,
            Code = office.Code,
            Name = office.Name,
            Description = office.Description,
            IsActive = office.IsActive,
            EmployeeCount = employeeCount,
            UserCount = userCount,
            RefundCaseCount = refundCaseCount,
            AuditAssessmentCount = auditAssessmentCount,
            SavedPresetCount = savedPresetCount,
            CanonicalKey = string.IsNullOrEmpty(canonical) ? null : canonical,
            IsAuditGroup = isAuditGroup,
            CreatedAt = office.CreatedAt
        };
    }
}
