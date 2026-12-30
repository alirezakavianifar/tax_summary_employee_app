using MiniExcelLibs;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Drawing;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.DTOs.PayrollCycle;
using TaxSummary.Application.Services;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;

namespace TaxSummary.Infrastructure.Services;

public class PayrollCycleService : IPayrollCycleService
{
    private readonly IPayrollCycleRepository _cycleRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IUserRepository _userRepository;
    private readonly IPositionMappingService _positionMappingService;
    private readonly IPayrollWorkflowSettingsService _workflowService;
    private readonly IPayrollValidationRulesService _rulesService;
    private readonly IUnitOfWork _unitOfWork;

    static PayrollCycleService()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
    }

    public PayrollCycleService(
        IPayrollCycleRepository cycleRepository,
        IEmployeeRepository employeeRepository,
        IUserRepository userRepository,
        IPositionMappingService positionMappingService,
        IPayrollWorkflowSettingsService workflowService,
        IPayrollValidationRulesService rulesService,
        IUnitOfWork unitOfWork)
    {
        _cycleRepository = cycleRepository;
        _employeeRepository = employeeRepository;
        _userRepository = userRepository;
        _positionMappingService = positionMappingService;
        _workflowService = workflowService;
        _rulesService = rulesService;
        _unitOfWork = unitOfWork;
    }

    public async Task<PayrollCycleSummaryDto> CreateCycleAsync(
        string title,
        string processType,
        int fiscalYear,
        int fiscalMonth,
        Guid userId,
        DateTime? deadline,
        string? notes,
        Stream? ezafe,
        Stream? refahi,
        Stream? coefficients,
        Stream? deptMapping,
        Stream? nim,
        CancellationToken cancellationToken = default)
    {
        string prefix = processType switch
        {
            "OvertimeWelfareRated" => "OWR",
            "OvertimeWelfareMonetary" => "OWM",
            "HalfPercentBonus" => "HPB",
            _ => "GEN"
        };
        int existingCount = await _cycleRepository.GetCountForPeriodAsync(fiscalYear, fiscalMonth, processType, cancellationToken);
        int sequence = existingCount + 1;
        string cycleCode = $"PAY-{fiscalYear}{fiscalMonth:D2}-{prefix}-{sequence:D2}";

        var cycle = PayrollCycle.Create(title, processType, fiscalYear, fiscalMonth, userId, deadline, notes, cycleCode);

        // Parse files based on process type
        var deptRows = deptMapping != null ? ReadExcel(deptMapping) : new List<IDictionary<string, object>>();
        var coefRows = coefficients != null ? ReadExcel(coefficients) : new List<IDictionary<string, object>>();
        var deptLookup = BuildDeptLookup(deptRows);
        var coefLookup = BuildCoefLookup(coefRows);
        var employeeLookup = await BuildEmployeeLookupAsync(cancellationToken);

        if (processType == "HalfPercentBonus")
        {
            var nimRows = nim != null ? ReadExcel(nim) : new List<IDictionary<string, object>>();
            var bonusLookup = coefRows
                .GroupBy(r => NormalizeKey(GetStr(r, "اداره")))
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var deptGroups = new Dictionary<string, List<PayrollEmployeeItem>>(StringComparer.OrdinalIgnoreCase);
            var seenNumbers = new HashSet<string>();

            foreach (var n in nimRows)
            {
                var num = NormalizeKey(GetStr(n, "شماره کارمند"));
                if (string.IsNullOrEmpty(num) || seenNumbers.Contains(num)) continue;
                seenNumbers.Add(num);

                var dept = deptLookup.TryGetValue(num, out var d) ? d : "نامشخص";
                bonusLookup.TryGetValue(NormalizeKey(dept), out var b);
                var bonusBase = b != null ? GetDouble(b, "سرانه پاداش") : null;

                var name = GetStr(n, "نام کارمند");
                employeeLookup.TryGetValue(num, out var emp);
                if (emp != null)
                {
                    name = $"{emp.FirstName} {emp.LastName}".Trim();
                }

                // Standardize and join position from nim file's 'پست' column with master mapping table
                var rawPost = GetStr(n, "پست");
                if (string.IsNullOrWhiteSpace(rawPost)) rawPost = GetStr(n, "عنوان پست");
                if (string.IsNullOrWhiteSpace(rawPost) && emp != null) rawPost = emp.CurrentPosition ?? emp.AppointmentPosition;

                var standardizedPost = _positionMappingService.GetStandardizedPosition(rawPost);
                n["پست"] = standardizedPost;

                var isLabor = IsLaborPosition(emp);
                var tier = _positionMappingService.ResolveTierFromPosition(standardizedPost);

                // Tier caps: from file or standard multipliers
                var groupHeadCap = b != null ? (GetDouble(b, "سرانه رئیس گروه") ?? GetDouble(b, "سقف رئیس گروه")) : null;
                var seniorExpertCap = b != null ? (GetDouble(b, "سرانه کارشناس ارشد") ?? GetDouble(b, "سقف کارشناس ارشد")) : null;
                var otherStaffCap = b != null ? (GetDouble(b, "سرانه سایر") ?? GetDouble(b, "سقف سایر")) : null;

                groupHeadCap ??= (bonusBase.HasValue ? Math.Round(bonusBase.Value * 1.3, 0) : null);
                seniorExpertCap ??= (bonusBase.HasValue ? Math.Round(bonusBase.Value * 1.15, 0) : null);
                otherStaffCap ??= bonusBase;

                var itemBonusLimit = tier switch
                {
                    PositionTier.GroupHead => groupHeadCap,
                    PositionTier.SeniorExpert => seniorExpertCap,
                    _ => otherStaffCap
                };

                if (!deptGroups.TryGetValue(dept, out var list))
                {
                    list = new List<PayrollEmployeeItem>();
                    deptGroups[dept] = list;
                }

                // Item creation will be linked to dept entry
                var item = PayrollEmployeeItem.Create(
                    Guid.Empty,
                    num,
                    name,
                    baseBonusAmount: bonusBase,
                    isLaborPosition: isLabor,
                    positionTier: tier,
                    maxBonusLimit: itemBonusLimit,
                    positionTitle: standardizedPost
                );
                list.Add(item);
            }

            foreach (var kvp in deptGroups)
            {
                var deptName = kvp.Key;
                bonusLookup.TryGetValue(NormalizeKey(deptName), out var b);
                var bonusBase = b != null ? GetDouble(b, "سرانه پاداش") : null;

                var totalBonusCap = b != null
                    ? (GetDouble(b, "جمع سرانه پاداش") ?? GetDouble(b, "سقف پاداش") ?? GetDouble(b, "جمع پاداش"))
                    : null;
                totalBonusCap ??= (bonusBase.HasValue ? bonusBase.Value * kvp.Value.Count : null);

                var groupHeadCap = b != null ? (GetDouble(b, "سرانه رئیس گروه") ?? GetDouble(b, "سقف رئیس گروه")) : null;
                var seniorExpertCap = b != null ? (GetDouble(b, "سرانه کارشناس ارشد") ?? GetDouble(b, "سقف کارشناس ارشد")) : null;
                var otherStaffCap = b != null ? (GetDouble(b, "سرانه سایر") ?? GetDouble(b, "سقف سایر")) : null;

                groupHeadCap ??= (bonusBase.HasValue ? Math.Round(bonusBase.Value * 1.3, 0) : null);
                seniorExpertCap ??= (bonusBase.HasValue ? Math.Round(bonusBase.Value * 1.15, 0) : null);
                otherStaffCap ??= bonusBase;

                var deptEntry = PayrollDepartmentEntry.Create(
                    cycle.Id,
                    deptName,
                    baseBonusCap: totalBonusCap,
                    groupHeadBonusCap: groupHeadCap,
                    seniorExpertBonusCap: seniorExpertCap,
                    otherStaffBonusCap: otherStaffCap);

                foreach (var item in kvp.Value)
                {
                    var boundItem = PayrollEmployeeItem.Create(
                        deptEntry.Id,
                        item.PersonnelNumber,
                        item.EmployeeName,
                        baseBonusAmount: item.BaseBonusAmount,
                        isLaborPosition: item.IsLaborPosition,
                        positionTier: item.PositionTier,
                        maxBonusLimit: item.MaxBonusLimit,
                        positionTitle: item.PositionTitle
                    );
                    deptEntry.Items.Add(boundItem);
                }
                cycle.DepartmentEntries.Add(deptEntry);
            }
        }
        else
        {
            // OvertimeWelfareRated or OvertimeWelfareMonetary
            var isRated = processType == "OvertimeWelfareRated";
            var ezafeRows = ezafe != null ? ReadExcel(ezafe) : new List<IDictionary<string, object>>();
            var refahiRows = refahi != null ? ReadExcel(refahi) : new List<IDictionary<string, object>>();

            var refahiDict = refahiRows
                .GroupBy(r => NormalizeKey(GetStr(r, "شماره کارمند")))
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var deptGroups = new Dictionary<string, List<PayrollEmployeeItem>>(StringComparer.OrdinalIgnoreCase);
            var seenNumbers = new HashSet<string>();

            foreach (var e in ezafeRows)
            {
                var num = NormalizeKey(GetStr(e, "شماره کارمند"));
                if (string.IsNullOrEmpty(num) || seenNumbers.Contains(num)) continue;
                seenNumbers.Add(num);

                var dept = deptLookup.TryGetValue(num, out var d) ? d : "نامشخص";
                var overtimeRate = GetDouble(e, "نرخ اضافه کار");
                var welfareRate = refahiDict.TryGetValue(num, out var rf) ? GetDouble(rf, "نرخ رفاهی") : null;

                double? baseOvertime = null;
                double? baseWelfare = null;
                if (coefLookup.TryGetValue(NormalizeKey(dept), out var coef))
                {
                    baseOvertime = GetDouble(coef, "سرانه اضافه کار");
                    baseWelfare = GetDouble(coef, "سرانه رفاهی");
                }

                var name = GetStr(e, "نام کارمند");
                employeeLookup.TryGetValue(num, out var emp);
                if (emp != null)
                {
                    name = $"{emp.FirstName} {emp.LastName}".Trim();
                }

                var isLabor = IsLaborPosition(emp);
                var tier = ResolvePositionTier(emp);
                var maxOt = isLabor ? PayrollBusinessRules.MaxOvertimeHoursLabor : PayrollBusinessRules.MaxOvertimeHoursStandard;

                long? calcOvertime = null;
                long? calcWelfare = null;
                if (isRated)
                {
                    if (baseOvertime.HasValue && overtimeRate.HasValue)
                        calcOvertime = (long)Math.Ceiling(baseOvertime.Value * overtimeRate.Value);
                    if (baseWelfare.HasValue && welfareRate.HasValue)
                        calcWelfare = (long)Math.Ceiling(baseWelfare.Value * welfareRate.Value / 100.0);
                }

                if (!deptGroups.TryGetValue(dept, out var list))
                {
                    list = new List<PayrollEmployeeItem>();
                    deptGroups[dept] = list;
                }

                var item = PayrollEmployeeItem.Create(
                    Guid.Empty,
                    num,
                    name,
                    initialOvertimeRate: overtimeRate,
                    initialWelfareRate: welfareRate,
                    baseOvertimeAmount: baseOvertime,
                    baseWelfareAmount: baseWelfare,
                    calculatedOvertimeAmount: 0,
                    calculatedWelfareAmount: 0,
                    isLaborPosition: isLabor,
                    positionTier: tier,
                    maxOvertimeLimit: maxOt
                );
                list.Add(item);
            }

            // Also include employees present only in refahi (outer merge)
            foreach (var r in refahiRows)
            {
                var num = NormalizeKey(GetStr(r, "شماره کارمند"));
                if (string.IsNullOrEmpty(num) || seenNumbers.Contains(num)) continue;
                seenNumbers.Add(num);

                var dept = deptLookup.TryGetValue(num, out var d) ? d : "نامشخص";
                var welfareRate = GetDouble(r, "نرخ رفاهی");

                double? baseOvertime = null;
                double? baseWelfare = null;
                if (coefLookup.TryGetValue(NormalizeKey(dept), out var coef))
                {
                    baseOvertime = GetDouble(coef, "سرانه اضافه کار");
                    baseWelfare = GetDouble(coef, "سرانه رفاهی");
                }

                var name = string.Empty;
                employeeLookup.TryGetValue(num, out var emp);
                if (emp != null)
                {
                    name = $"{emp.FirstName} {emp.LastName}".Trim();
                }

                var isLabor = IsLaborPosition(emp);
                var tier = ResolvePositionTier(emp);
                var maxOt = isLabor ? PayrollBusinessRules.MaxOvertimeHoursLabor : PayrollBusinessRules.MaxOvertimeHoursStandard;

                long? calcWelfare = null;
                if (isRated && baseWelfare.HasValue && welfareRate.HasValue)
                {
                    calcWelfare = (long)Math.Ceiling(baseWelfare.Value * welfareRate.Value / 100.0);
                }

                if (!deptGroups.TryGetValue(dept, out var list))
                {
                    list = new List<PayrollEmployeeItem>();
                    deptGroups[dept] = list;
                }

                var item = PayrollEmployeeItem.Create(
                    Guid.Empty,
                    num,
                    name,
                    initialOvertimeRate: null,
                    initialWelfareRate: welfareRate,
                    baseOvertimeAmount: baseOvertime,
                    baseWelfareAmount: baseWelfare,
                    calculatedOvertimeAmount: 0,
                    calculatedWelfareAmount: 0,
                    isLaborPosition: isLabor,
                    positionTier: tier,
                    maxOvertimeLimit: maxOt
                );
                list.Add(item);
            }

            foreach (var kvp in deptGroups)
            {
                var deptName = kvp.Key;
                double? baseOvertime = null;
                double? baseWelfare = null;
                double? totalOvertimeCap = null;
                double? totalWelfareCap = null;

                if (coefLookup.TryGetValue(NormalizeKey(deptName), out var coef))
                {
                    baseOvertime = GetDouble(coef, "سرانه اضافه کار");
                    baseWelfare = GetDouble(coef, "سرانه رفاهی");
                    totalOvertimeCap = GetDouble(coef, "سقف اضافه کار") ?? GetDouble(coef, "جمع اضافه کار") ?? GetDouble(coef, "جمع سرانه اضافه کار");
                    totalWelfareCap = GetDouble(coef, "سقف رفاهی") ?? GetDouble(coef, "جمع رفاهی") ?? GetDouble(coef, "جمع سرانه رفاهی");
                }

                totalOvertimeCap ??= (baseOvertime.HasValue ? baseOvertime.Value * kvp.Value.Count : null);
                totalWelfareCap ??= (baseWelfare.HasValue ? baseWelfare.Value * kvp.Value.Count : null);

                var deptEntry = PayrollDepartmentEntry.Create(cycle.Id, deptName, totalOvertimeCap, totalWelfareCap);
                foreach (var item in kvp.Value)
                {
                    var boundItem = PayrollEmployeeItem.Create(
                        deptEntry.Id,
                        item.PersonnelNumber,
                        item.EmployeeName,
                        item.InitialOvertimeRate,
                        item.InitialWelfareRate,
                        item.BaseOvertimeAmount,
                        item.BaseWelfareAmount,
                        null,
                        item.CalculatedOvertimeAmount,
                        item.CalculatedWelfareAmount,
                        item.IsLaborPosition,
                        item.PositionTier,
                        item.MaxOvertimeLimit
                    );
                    deptEntry.Items.Add(boundItem);
                }

                var effectiveOtPrice = deptEntry.GetEffectiveOvertimePriceCap();
                var effectiveWfPrice = deptEntry.GetEffectiveWelfarePriceCap();
                if (effectiveOtPrice.HasValue || effectiveWfPrice.HasValue)
                {
                    deptEntry.UpdateCaps(effectiveOtPrice ?? deptEntry.BaseOvertimeCap, effectiveWfPrice ?? deptEntry.BaseWelfareCap);
                }

                cycle.DepartmentEntries.Add(deptEntry);
            }
        }

        await _cycleRepository.CreateCycleAsync(cycle, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToSummary(cycle);
    }

    public async Task<IEnumerable<PayrollCycleSummaryDto>> GetCyclesAsync(
        PayrollCycleFilterDto? filter = null,
        Guid? currentUserId = null,
        string? currentUserRole = null,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<PayrollCycle> cycles;

        if (filter != null && (
            !string.IsNullOrWhiteSpace(filter.SearchTerm) ||
            filter.FiscalYear.HasValue ||
            filter.FiscalMonth.HasValue ||
            !string.IsNullOrWhiteSpace(filter.ProcessType) ||
            !string.IsNullOrWhiteSpace(filter.Status) ||
            !string.IsNullOrWhiteSpace(filter.SortBy)))
        {
            cycles = await _cycleRepository.GetFilteredCyclesAsync(
                filter.SearchTerm,
                filter.FiscalYear,
                filter.FiscalMonth,
                filter.ProcessType,
                filter.Status,
                filter.SortBy,
                filter.SortDescending,
                cancellationToken);
        }
        else
        {
            cycles = await _cycleRepository.GetCyclesAsync(cancellationToken);
        }

        // If the user is NOT Admin, filter out Draft cycles unless the user is the creator of the cycle
        if (!string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            cycles = cycles.Where(c => c.Status != PayrollCycleStatus.Draft ||
                (currentUserId.HasValue && c.CreatedByUserId == currentUserId.Value));
        }

        var cycleList = cycles.ToList();
        var recentCutoff = DateTime.UtcNow.AddDays(-7);

        // Identify the newest non-finalized cycle per ProcessType
        var newestIds = cycleList
            .Where(c => c.Status != PayrollCycleStatus.Finalized && c.Status != PayrollCycleStatus.Archived)
            .GroupBy(c => c.ProcessType)
            .Select(g => g.OrderByDescending(c => c.CreatedAt).First().Id)
            .ToHashSet();

        var workflowSteps = await _workflowService.GetStepEntitiesAsync(cancellationToken);

        return cycleList.Select(c =>
        {
            var dto = MapToSummary(c);
            dto.IsNewest = newestIds.Contains(c.Id);
            dto.IsRecent = c.CreatedAt >= recentCutoff;
            dto.PendingActionCount = c.DepartmentEntries.Count(d =>
            {
                if (c.Status == PayrollCycleStatus.Finalized || c.Status == PayrollCycleStatus.Archived)
                    return false;
                if (d.Status == PayrollDepartmentStatus.Pending || d.Status == PayrollDepartmentStatus.Draft || d.Status == PayrollDepartmentStatus.Rejected)
                    return true;
                if (d.Status == PayrollDepartmentStatus.Submitted || d.Status == PayrollDepartmentStatus.DeputyApproved)
                {
                    if (string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase))
                        return true;
                    var step = !string.IsNullOrWhiteSpace(d.CurrentWorkflowStepKey)
                        ? workflowSteps.FirstOrDefault(s => s.StepKey.Equals(d.CurrentWorkflowStepKey, StringComparison.OrdinalIgnoreCase))
                        : null;
                    return step != null && step.IsRoleAllowed(currentUserRole);
                }
                return false;
            });
            return dto;
        });
    }

    public async Task<PayrollCycleDetailDto?> GetCycleByIdAsync(
        Guid id,
        Guid? currentUserId = null,
        string? currentUserRole = null,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(id, includeDetails: true, cancellationToken);
        if (cycle == null) return null;

        // If the cycle is in Draft state, only Admin or the user who created the cycle can view it!
        if (cycle.Status == PayrollCycleStatus.Draft)
        {
            bool isAdmin = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);
            bool isCreator = currentUserId.HasValue && cycle.CreatedByUserId == currentUserId.Value;

            if (!isAdmin && !isCreator)
            {
                return null;
            }
        }

        var entries = cycle.DepartmentEntries.AsEnumerable();

        // If not Admin and not the creator of the cycle, filter entries by user's assigned offices
        if (currentUserId.HasValue &&
            !string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) &&
            cycle.CreatedByUserId != currentUserId.Value)
        {
            var userResult = await _userRepository.GetByIdAsync(currentUserId.Value, cancellationToken);
            if (userResult.IsSuccess && userResult.Value != null)
            {
                var user = userResult.Value;
                entries = entries.Where(d => user.HasOfficeAccess(d.DepartmentName));
            }
        }

        return new PayrollCycleDetailDto
        {
            Id = cycle.Id,
            CycleCode = cycle.CycleCode,
            Title = cycle.Title,
            ProcessType = cycle.ProcessType,
            FiscalYear = cycle.FiscalYear,
            FiscalMonth = cycle.FiscalMonth,
            Status = cycle.Status,
            Deadline = cycle.Deadline,
            Notes = cycle.Notes,
            CreatedAt = cycle.CreatedAt,
            CreatedByUsername = cycle.CreatedBy?.Username ?? "نامشخص",
            FinalizedAt = cycle.FinalizedAt,
            FinalizedByUsername = cycle.FinalizedBy?.Username,
            DepartmentEntries = entries.Select(d => MapToDepartmentSummary(d, cycle.ProcessType)).OrderBy(d => d.DepartmentName).ToList()
        };
    }

    public async Task<PayrollDepartmentEntryDto?> GetDepartmentEntryByIdAsync(
        Guid departmentEntryId,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) return null;

        // Authorization check: Admin can access any department; cycle creator can access if cycle is draft; Manager must belong to that department
        if (!currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !(dept.PayrollCycle != null && dept.PayrollCycle.CreatedByUserId == currentUserId))
        {
            await ValidateDepartmentAccessAsync(dept.DepartmentName, currentUserId, currentUserRole, cancellationToken);
        }

        return await MapToDepartmentDetailAsync(dept, cancellationToken, currentUserRole);
    }

    public async Task<IEnumerable<PayrollDepartmentEntrySummaryDto>> GetDepartmentEntriesForOfficerAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var userResult = await _userRepository.GetByIdAsync(currentUserId, cancellationToken);
        var user = userResult.Value;
        if (user == null)
        {
            return Enumerable.Empty<PayrollDepartmentEntrySummaryDto>();
        }

        var assignedOfficeCodes = user.GetAssignedOfficeCodes().ToList();
        if (!assignedOfficeCodes.Any() && user.Employee != null && !string.IsNullOrWhiteSpace(user.Employee.ServiceUnit))
        {
            assignedOfficeCodes.Add(user.Employee.ServiceUnit.Trim());
        }

        if (!assignedOfficeCodes.Any())
        {
            return Enumerable.Empty<PayrollDepartmentEntrySummaryDto>();
        }

        var workflowSteps = await _workflowService.GetStepEntitiesAsync(cancellationToken);
        var userRole = user.Role ?? string.Empty;
        var recentCutoff = DateTime.UtcNow.AddDays(-7);

        var allEntries = new List<PayrollDepartmentEntrySummaryDto>();
        foreach (var officeCode in assignedOfficeCodes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var entries = await _cycleRepository.GetDepartmentEntriesForUserAsync(officeCode, cancellationToken);
            allEntries.AddRange(entries
                .Where(e => e.PayrollCycle != null && e.PayrollCycle.Status != PayrollCycleStatus.Draft)
                .Select(e =>
                {
                    var dto = MapToDepartmentSummary(e, e.PayrollCycle?.ProcessType ?? "OvertimeWelfareRated");
                    var step = !string.IsNullOrWhiteSpace(e.CurrentWorkflowStepKey)
                        ? workflowSteps.FirstOrDefault(s => s.StepKey.Equals(e.CurrentWorkflowStepKey, StringComparison.OrdinalIgnoreCase))
                        : null;
                    dto.CurrentWorkflowStepKey = e.CurrentWorkflowStepKey;
                    dto.CurrentWorkflowStepTitle = step?.Title;
                    dto.IsRecent = (e.PayrollCycle?.CreatedAt ?? e.CreatedAt) >= recentCutoff;

                    var isCycleOpen = e.PayrollCycle != null
                        && e.PayrollCycle.Status != PayrollCycleStatus.Finalized
                        && e.PayrollCycle.Status != PayrollCycleStatus.Archived;
                    var needsFilling = e.Status == PayrollDepartmentStatus.Pending
                        || e.Status == PayrollDepartmentStatus.Draft
                        || e.Status == PayrollDepartmentStatus.Rejected;
                    var needsReview = (e.Status == PayrollDepartmentStatus.Submitted || e.Status == PayrollDepartmentStatus.DeputyApproved)
                        && (userRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) || (step != null && step.IsRoleAllowed(userRole)));
                    dto.IsActionRequired = isCycleOpen && (needsFilling || needsReview);
                    return dto;
                }));
        }

        // Deduplicate and mark newest open entry per (DepartmentName + ProcessType)
        var deduped = allEntries
            .GroupBy(e => e.Id)
            .Select(g => g.First())
            .ToList();

        var newestEntryIds = deduped
            .Where(e => e.CycleStatus != PayrollCycleStatus.Finalized && e.CycleStatus != PayrollCycleStatus.Archived)
            .GroupBy(e => new { e.DepartmentName, e.ProcessType })
            .Select(g => g.OrderByDescending(e => e.CycleCreatedAt ?? DateTime.MinValue).First().Id)
            .ToHashSet();

        foreach (var dto in deduped)
        {
            dto.IsNewest = newestEntryIds.Contains(dto.Id);
        }

        return deduped
            .OrderByDescending(e => e.IsActionRequired)
            .ThenByDescending(e => e.IsNewest)
            .ThenByDescending(e => e.CycleCreatedAt ?? DateTime.MinValue)
            .ToList();
    }

    public async Task<PayrollDepartmentEntryDto> SaveDepartmentDraftAsync(
        Guid departmentEntryId,
        SaveDepartmentDraftDto dto,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        if (!currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            !(dept.PayrollCycle != null && dept.PayrollCycle.CreatedByUserId == currentUserId && dept.PayrollCycle.Status == PayrollCycleStatus.Draft))
        {
            await ValidateDepartmentAccessAsync(dept.DepartmentName, currentUserId, currentUserRole, cancellationToken);
        }

        var isRated = dept.PayrollCycle?.ProcessType == "OvertimeWelfareRated";
        var rules = await _rulesService.GetRulesEntityAsync(cancellationToken);

        foreach (var itemUpdate in dto.Items)
        {
            var item = dept.Items.FirstOrDefault(i => i.Id == itemUpdate.Id);
            if (item != null)
            {
                item.UpdateAdjustments(
                    itemUpdate.AdjustedOvertimeRate,
                    itemUpdate.AdjustedWelfareRate,
                    itemUpdate.OfficerNotes,
                    itemUpdate.IsExcluded,
                    isRated,
                    itemUpdate.AdjustedBonusAmount,
                    rules
                );
            }
        }

        dept.SaveDraft(dto.Notes);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapToDepartmentDetailAsync(dept, cancellationToken, currentUserRole);
    }

    public async Task<PayrollDepartmentEntryDto> SubmitDepartmentAsync(
        Guid departmentEntryId,
        SubmitDepartmentDto dto,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        await ValidateDepartmentAccessAsync(dept.DepartmentName, currentUserId, currentUserRole, cancellationToken);

        var isRated = dept.PayrollCycle?.ProcessType == "OvertimeWelfareRated";
        var processType = dept.PayrollCycle?.ProcessType ?? "OvertimeWelfareRated";
        var rules = await _rulesService.GetRulesEntityAsync(cancellationToken);

        if (dto.Items != null && dto.Items.Any())
        {
            foreach (var itemUpdate in dto.Items)
            {
                var item = dept.Items.FirstOrDefault(i => i.Id == itemUpdate.Id);
                if (item != null)
                {
                    item.UpdateAdjustments(
                        itemUpdate.AdjustedOvertimeRate,
                        itemUpdate.AdjustedWelfareRate,
                        itemUpdate.OfficerNotes,
                        itemUpdate.IsExcluded,
                        isRated,
                        itemUpdate.AdjustedBonusAmount,
                        rules
                    );
                }
            }
        }

        // Validate that department limits/caps are not exceeded
        dept.ValidateDepartmentLimits(processType);

        dept.Submit(currentUserId, dto.Notes);

        // Dynamic role-tree routing
        var allSteps = await _workflowService.GetStepEntitiesAsync(cancellationToken);
        var submitterStep = await _workflowService.GetStepForRoleAsync(currentUserRole, cancellationToken);
        var afterOrder = submitterStep?.StepOrder ?? 0;

        // If user is Admin and no specific role step matched, start above default preparer (OfficeHead = 30) or first enabled step
        if (submitterStep == null && currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            var officeHeadStep = allSteps.FirstOrDefault(s => s.StepKey.Equals("OfficeHead", StringComparison.OrdinalIgnoreCase));
            afterOrder = officeHeadStep?.StepOrder ?? 0;
        }

        var nextStep = _workflowService.GetNextEnabledStep(allSteps, afterOrder);
        var skippedSteps = _workflowService.GetSkippedStepsBetween(allSteps, afterOrder, nextStep?.StepOrder);

        foreach (var skipped in skippedSteps)
        {
            await _workflowService.RecordActionAsync(
                dept.Id,
                "Skipped",
                submitterStep?.StepKey,
                skipped.StepKey,
                currentUserId,
                currentUserRole,
                $"رد شدن خودکار از نقش غیرفعال: {skipped.Title}",
                cancellationToken);
        }

        if (nextStep != null)
        {
            var legacyStatus = nextStep.StepKey.Equals("DirectorGeneral", StringComparison.OrdinalIgnoreCase)
                || nextStep.StepKey.Equals("Treasury", StringComparison.OrdinalIgnoreCase)
                ? PayrollDepartmentStatus.DeputyApproved
                : PayrollDepartmentStatus.Submitted;

            dept.RouteToStep(nextStep.StepKey, nextStep.StepOrder, legacyStatus);

            await _workflowService.RecordActionAsync(
                dept.Id,
                "Submitted",
                submitterStep?.StepKey,
                nextStep.StepKey,
                currentUserId,
                currentUserRole,
                dto.Notes,
                cancellationToken);
        }
        else
        {
            // No enabled role above submitter -> approve directly
            dept.Approve(currentUserId);
            dept.ClearWorkflowStep();

            await _workflowService.RecordActionAsync(
                dept.Id,
                "Approved",
                submitterStep?.StepKey,
                null,
                currentUserId,
                currentUserRole,
                dto.Notes ?? "تایید مستقیم (نقش بالاتری فعال نیست)",
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapToDepartmentDetailAsync(dept, cancellationToken, currentUserRole);
    }

    public async Task<PayrollDepartmentEntryDto> ReviewDepartmentAsync(
        Guid departmentEntryId,
        ReviewDepartmentDto dto,
        Guid reviewerUserId,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        var reviewerResult = await _userRepository.GetByIdAsync(reviewerUserId, cancellationToken);
        var reviewerRole = reviewerResult.Value?.Role ?? "Admin";

        var allSteps = await _workflowService.GetStepEntitiesAsync(cancellationToken);
        var currentStep = !string.IsNullOrWhiteSpace(dept.CurrentWorkflowStepKey)
            ? allSteps.FirstOrDefault(s => s.StepKey.Equals(dept.CurrentWorkflowStepKey, StringComparison.OrdinalIgnoreCase))
            : null;

        // Enforce dynamic role authorization if a workflow step is assigned
        if (currentStep != null && !reviewerRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) && !currentStep.IsRoleAllowed(reviewerRole))
        {
            throw new UnauthorizedAccessException($"در این مرحله ({currentStep.Title}) فقط نقش‌های مجاز امکان بررسی و تایید دارند.");
        }

        if (dto.Approve)
        {
            // Legacy fallback when entry has no workflow step recorded yet
            var currentOrder = currentStep?.StepOrder ?? (
                dept.Status == PayrollDepartmentStatus.DeputyApproved
                    ? (allSteps.FirstOrDefault(s => s.StepKey.Equals("DirectorGeneral", StringComparison.OrdinalIgnoreCase))?.StepOrder ?? 50)
                    : (allSteps.FirstOrDefault(s => s.StepKey.Equals("Manager", StringComparison.OrdinalIgnoreCase))?.StepOrder ?? 40)
            );

            var nextStep = _workflowService.GetNextEnabledStep(allSteps, currentOrder);
            var skippedSteps = _workflowService.GetSkippedStepsBetween(allSteps, currentOrder, nextStep?.StepOrder);

            foreach (var skipped in skippedSteps)
            {
                await _workflowService.RecordActionAsync(
                    dept.Id,
                    "Skipped",
                    currentStep?.StepKey,
                    skipped.StepKey,
                    reviewerUserId,
                    reviewerRole,
                    $"رد شدن خودکار از نقش غیرفعال: {skipped.Title}",
                    cancellationToken);
            }

            if (nextStep != null)
            {
                if (currentStep?.StepKey.Equals("Manager", StringComparison.OrdinalIgnoreCase) == true
                    || dept.Status == PayrollDepartmentStatus.Submitted)
                {
                    dept.ApproveByDeputy(reviewerUserId);
                }

                var legacyStatus = nextStep.StepKey.Equals("DirectorGeneral", StringComparison.OrdinalIgnoreCase)
                    || nextStep.StepKey.Equals("Treasury", StringComparison.OrdinalIgnoreCase)
                    ? PayrollDepartmentStatus.DeputyApproved
                    : PayrollDepartmentStatus.Submitted;

                dept.RouteToStep(nextStep.StepKey, nextStep.StepOrder, legacyStatus);

                await _workflowService.RecordActionAsync(
                    dept.Id,
                    "Approved",
                    currentStep?.StepKey,
                    nextStep.StepKey,
                    reviewerUserId,
                    reviewerRole,
                    null,
                    cancellationToken);
            }
            else
            {
                dept.Approve(reviewerUserId);
                dept.ClearWorkflowStep();

                await _workflowService.RecordActionAsync(
                    dept.Id,
                    "Approved",
                    currentStep?.StepKey,
                    null,
                    reviewerUserId,
                    reviewerRole,
                    "تایید نهایی",
                    cancellationToken);
            }
        }
        else
        {
            var reason = dto.RejectionReason ?? "عدم تایید توسط مسوول مربوطه";
            await _workflowService.RecordActionAsync(
                dept.Id,
                "Rejected",
                currentStep?.StepKey,
                null,
                reviewerUserId,
                reviewerRole,
                reason,
                cancellationToken);

            dept.Reject(reason);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await MapToDepartmentDetailAsync(dept, cancellationToken, reviewerRole);
    }

    public async Task<PayrollCycleDetailDto> FinalizeCycleAsync(
        Guid cycleId,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(cycleId, includeDetails: true, cancellationToken);
        if (cycle == null) throw new KeyNotFoundException("دوره محاسبه یافت نشد");

        cycle.FinalizeCycle(adminUserId);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetCycleByIdAsync(cycleId, adminUserId, "Admin", cancellationToken))!;
    }

    public async Task DeleteCycleAsync(
        Guid cycleId,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        await _cycleRepository.DeleteCycleAsync(cycleId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<byte[]> ExportDepartmentExcelAsync(
        Guid departmentEntryId,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add(SafeSheetName(dept.DepartmentName));
        ws.View.RightToLeft = true;

        var isBonus = dept.PayrollCycle?.ProcessType == "HalfPercentBonus";

        const string headerText =
            "توجه: متذکر می‌گردد صرفاً ستون‌های مربوط به ساعت/نرخ اضافه کار و درصد رفاهی اصلاحی تکمیل گردد.";

        ws.Cells["A1:H3"].Merge = true;
        ws.Cells["A1"].Value = headerText;
        var headerCell = ws.Cells["A1"];
        headerCell.Style.Font.Bold = true;
        headerCell.Style.Font.Color.SetColor(Color.DarkBlue);
        headerCell.Style.WrapText = true;
        headerCell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        headerCell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

        int headerRow = 4;
        if (isBonus)
        {
            var cols = new[] { "شماره کارمند", "نام کارمند", "پست", "رده سمت", "سقف مصوب (ریال)", "مبلغ پاداش نیم درصد (ریال)", "توضیحات" };
            for (int c = 0; c < cols.Length; c++)
            {
                var cell = ws.Cells[headerRow, c + 1];
                cell.Value = cols[c];
                cell.Style.Font.Bold = true;
            }

            int rowIdx = 5;
            foreach (var item in dept.Items.OrderBy(i => i.PersonnelNumber))
            {
                ws.Cells[rowIdx, 1].Value = item.PersonnelNumber;
                ws.Cells[rowIdx, 2].Value = item.EmployeeName;
                ws.Cells[rowIdx, 3].Value = item.PositionTitle ?? "حسابرس";
                ws.Cells[rowIdx, 4].Value = PositionTier.GetDisplayName(item.PositionTier);
                ws.Cells[rowIdx, 5].Value = item.MaxBonusLimit ?? item.BaseBonusAmount;
                ws.Cells[rowIdx, 5].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 6].Value = item.IsExcluded ? 0 : (item.AdjustedBonusAmount ?? 0);
                ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 7].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                rowIdx++;
            }

            ws.Cells[rowIdx, 1].Value = "جمع کل";
            ws.Cells[rowIdx, 1].Style.Font.Bold = true;
            if (rowIdx > 5)
            {
                ws.Cells[rowIdx, 6].Formula = $"SUM(F5:F{rowIdx - 1})";
                ws.Cells[rowIdx, 6].Style.Font.Bold = true;
                ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
            }
        }
        else
        {
            var cols = new[] { "شماره کارمند", "نام کارمند", "نوع استخدام", "پست", "نرخ اضافه کار اولیه", "نرخ اضافه کار اصلاحی", "نرخ رفاهی اولیه", "نرخ رفاهی اصلاحی", "مبلغ اضافه کار", "مبلغ رفاهی", "توضیحات" };
            for (int c = 0; c < cols.Length; c++)
            {
                ws.Cells[headerRow, c + 1].Value = cols[c];
                ws.Cells[headerRow, c + 1].Style.Font.Bold = true;
            }

            var empLookup = await BuildEmployeeLookupAsync(cancellationToken);
            int rowIdx = 5;
            foreach (var item in dept.Items.OrderBy(i => i.PersonnelNumber))
            {
                empLookup.TryGetValue(item.PersonnelNumber.Trim(), out var emp);
                ws.Cells[rowIdx, 1].Value = item.PersonnelNumber;
                ws.Cells[rowIdx, 2].Value = item.EmployeeName;
                ws.Cells[rowIdx, 3].Value = ExtractEmploymentType(emp, item.IsLaborPosition);
                ws.Cells[rowIdx, 4].Value = ExtractPosition(emp, item.PositionTitle);
                ws.Cells[rowIdx, 5].Value = item.InitialOvertimeRate;
                ws.Cells[rowIdx, 6].Value = item.AdjustedOvertimeRate;
                ws.Cells[rowIdx, 7].Value = item.InitialWelfareRate;
                ws.Cells[rowIdx, 8].Value = item.AdjustedWelfareRate;
                ws.Cells[rowIdx, 9].Value = item.CalculatedOvertimeAmount;
                ws.Cells[rowIdx, 9].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 10].Value = item.CalculatedWelfareAmount;
                ws.Cells[rowIdx, 10].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 11].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                rowIdx++;
            }

            ws.Cells[rowIdx, 1].Value = "جمع کل";
            ws.Cells[rowIdx, 1].Style.Font.Bold = true;
            if (rowIdx > 5)
            {
                ws.Cells[rowIdx, 9].Formula = $"SUM(I5:I{rowIdx - 1})";
                ws.Cells[rowIdx, 9].Style.Font.Bold = true;
                ws.Cells[rowIdx, 9].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 10].Formula = $"SUM(J5:J{rowIdx - 1})";
                ws.Cells[rowIdx, 10].Style.Font.Bold = true;
                ws.Cells[rowIdx, 10].Style.Numberformat.Format = "#,##0";
            }
        }

        ws.Cells.AutoFitColumns();
        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    public async Task<PayrollDepartmentEntryDto> ImportDepartmentExcelAsync(
        Guid departmentEntryId,
        Stream excelStream,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        await ValidateDepartmentAccessAsync(dept.DepartmentName, currentUserId, currentUserRole, cancellationToken);

        var rows = ReadExcel(excelStream);
        var isRated = dept.PayrollCycle?.ProcessType == "OvertimeWelfareRated";

        var rules = await _rulesService.GetRulesEntityAsync(cancellationToken);
        foreach (var r in rows)
        {
            var num = NormalizeKey(GetStr(r, "شماره کارمند"));
            if (string.IsNullOrEmpty(num)) continue;

            var item = dept.Items.FirstOrDefault(i => i.PersonnelNumber.Equals(num, StringComparison.OrdinalIgnoreCase));
            if (item != null)
            {
                var adjustedOvertime = GetDouble(r, "نرخ اضافه کار اصلاحی") ?? GetDouble(r, "نرخ اضافه کار") ?? item.AdjustedOvertimeRate;
                var adjustedWelfare = GetDouble(r, "نرخ رفاهی اصلاحی") ?? GetDouble(r, "نرخ رفاهی") ?? item.AdjustedWelfareRate;
                var notes = GetStr(r, "توضیحات");

                item.UpdateAdjustments(adjustedOvertime, adjustedWelfare, notes, item.IsExcluded, isRated, null, rules);
            }
        }

        dept.SaveDraft("بروزرسانی از طریق اکسل");
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapToDepartmentDetailAsync(dept, cancellationToken);
    }

    public async Task<byte[]> ExportMasterExcelAsync(
        Guid cycleId,
        bool singleSheet = false,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(cycleId, includeDetails: true, cancellationToken);
        if (cycle == null) throw new KeyNotFoundException("دوره محاسبه یافت نشد");

        using var package = new ExcelPackage();
        var isBonus = cycle.ProcessType == "HalfPercentBonus";

        if (singleSheet)
        {
            var ws = package.Workbook.Worksheets.Add("تجمیعی همه ادارات");
            ws.View.RightToLeft = true;

            var headerText = isBonus
                ? $"کاربرگ تجمیعی تک‌شیت پاداش نیم درصد — {cycle.Title}\r\nشامل اطلاعات کلیه ادارات در یک صفحه"
                : $"کاربرگ تجمیعی تک‌شیت اضافه کار و رفاهی — {cycle.Title}\r\nشامل اطلاعات کلیه ادارات در یک صفحه";

            var endCol = isBonus ? "H" : "K";
            ws.Cells[$"A1:{endCol}3"].Merge = true;
            ws.Cells["A1"].Value = headerText;
            var headerCell = ws.Cells["A1"];
            headerCell.Style.Font.Bold = true;
            headerCell.Style.Font.Color.SetColor(isBonus ? Color.Purple : Color.DarkBlue);
            headerCell.Style.WrapText = true;
            headerCell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            headerCell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

            int headerRow = 4;
            int rowIdx = 5;

            if (isBonus)
            {
                var cols = new[] { "اداره", "شماره کارمند", "نام کارمند", "پست", "رده سمت", "سرانه پاداش پایه", "مبلغ پاداش پرداختی", "توضیحات" };
                for (int c = 0; c < cols.Length; c++)
                {
                    var cell = ws.Cells[headerRow, c + 1];
                    cell.Value = cols[c];
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(235, 241, 222));
                }

                foreach (var dept in cycle.DepartmentEntries.OrderBy(d => d.DepartmentName))
                {
                    foreach (var item in dept.Items.OrderBy(i => i.PersonnelNumber))
                    {
                        ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                        ws.Cells[rowIdx, 2].Value = item.PersonnelNumber;
                        ws.Cells[rowIdx, 3].Value = item.EmployeeName;
                        ws.Cells[rowIdx, 4].Value = item.PositionTitle ?? "حسابرس";
                        ws.Cells[rowIdx, 5].Value = PositionTier.GetDisplayName(item.PositionTier);
                        ws.Cells[rowIdx, 6].Value = item.BaseBonusAmount;
                        ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
                        ws.Cells[rowIdx, 7].Value = item.AdjustedBonusAmount ?? 0;
                        ws.Cells[rowIdx, 7].Style.Numberformat.Format = "#,##0";
                        ws.Cells[rowIdx, 8].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                        rowIdx++;
                    }
                }

                ws.Cells[rowIdx, 1].Value = "جمع کل";
                ws.Cells[rowIdx, 1].Style.Font.Bold = true;
                if (rowIdx > 5)
                {
                    ws.Cells[rowIdx, 6].Formula = $"SUM(F5:F{rowIdx - 1})";
                    ws.Cells[rowIdx, 6].Style.Font.Bold = true;
                    ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
                    ws.Cells[rowIdx, 7].Formula = $"SUM(G5:G{rowIdx - 1})";
                    ws.Cells[rowIdx, 7].Style.Font.Bold = true;
                    ws.Cells[rowIdx, 7].Style.Numberformat.Format = "#,##0";
                    ws.Cells[$"A{headerRow}:H{rowIdx - 1}"].AutoFilter = true;
                }
            }
            else
            {
                var cols = new[] { "اداره", "شماره کارمند", "نام کارمند", "پست", "نرخ اضافه کار اولیه", "نرخ اضافه کار نهایی", "نرخ رفاهی اولیه", "نرخ رفاهی نهایی", "مبلغ اضافه کار", "مبلغ رفاهی", "وضعیت/توضیحات" };
                for (int c = 0; c < cols.Length; c++)
                {
                    var cell = ws.Cells[headerRow, c + 1];
                    cell.Value = cols[c];
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(220, 230, 241));
                }

                foreach (var dept in cycle.DepartmentEntries.OrderBy(d => d.DepartmentName))
                {
                    foreach (var item in dept.Items.OrderBy(i => i.PersonnelNumber))
                    {
                        ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                        ws.Cells[rowIdx, 2].Value = item.PersonnelNumber;
                        ws.Cells[rowIdx, 3].Value = item.EmployeeName;
                        ws.Cells[rowIdx, 4].Value = item.PositionTitle ?? "حسابرس";
                        ws.Cells[rowIdx, 5].Value = item.InitialOvertimeRate;
                        ws.Cells[rowIdx, 6].Value = item.AdjustedOvertimeRate;
                        ws.Cells[rowIdx, 7].Value = item.InitialWelfareRate;
                        ws.Cells[rowIdx, 8].Value = item.AdjustedWelfareRate;
                        ws.Cells[rowIdx, 9].Value = item.CalculatedOvertimeAmount;
                        ws.Cells[rowIdx, 9].Style.Numberformat.Format = "#,##0";
                        ws.Cells[rowIdx, 10].Value = item.CalculatedWelfareAmount;
                        ws.Cells[rowIdx, 10].Style.Numberformat.Format = "#,##0";
                        ws.Cells[rowIdx, 11].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                        rowIdx++;
                    }
                }

                ws.Cells[rowIdx, 1].Value = "جمع کل";
                ws.Cells[rowIdx, 1].Style.Font.Bold = true;
                if (rowIdx > 5)
                {
                    ws.Cells[rowIdx, 9].Formula = $"SUM(I5:I{rowIdx - 1})";
                    ws.Cells[rowIdx, 9].Style.Font.Bold = true;
                    ws.Cells[rowIdx, 9].Style.Numberformat.Format = "#,##0";
                    ws.Cells[rowIdx, 10].Formula = $"SUM(J5:J{rowIdx - 1})";
                    ws.Cells[rowIdx, 10].Style.Font.Bold = true;
                    ws.Cells[rowIdx, 10].Style.Numberformat.Format = "#,##0";
                    ws.Cells[$"A{headerRow}:K{rowIdx - 1}"].AutoFilter = true;
                }
            }

            ws.View.FreezePanes(5, 1);
            ws.Cells.AutoFitColumns();
            Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
        }

        foreach (var dept in cycle.DepartmentEntries.OrderBy(d => d.DepartmentName))
        {
            var ws = package.Workbook.Worksheets.Add(SafeSheetName(dept.DepartmentName));
            ws.View.RightToLeft = true;

            var headerText = isBonus
                ? "کاربرگ تجمیعی پاداش نیم درصد اداره\r\nاطلاعات زیر بر اساس سقف‌های مصوب سمت‌ها تفکیک شده است."
                : "کاربرگ نهایی اضافه کار و رفاهی اداره\r\nاطلاعات زیر توسط رییس اداره تکمیل و به تایید رسیده است.";

            ws.Cells["A1:J3"].Merge = true;
            ws.Cells["A1"].Value = headerText;
            var headerCell = ws.Cells["A1"];
            headerCell.Style.Font.Bold = true;
            headerCell.Style.Font.Color.SetColor(isBonus ? Color.Purple : Color.Red);
            headerCell.Style.WrapText = true;
            headerCell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            headerCell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

            int headerRow = 4;
            if (isBonus)
            {
                var cols = new[] { "اداره", "شماره کارمند", "نام کارمند", "پست", "رده سمت", "سرانه پاداش پایه", "مبلغ پاداش پرداختی", "توضیحات" };
                for (int c = 0; c < cols.Length; c++)
                {
                    ws.Cells[headerRow, c + 1].Value = cols[c];
                    ws.Cells[headerRow, c + 1].Style.Font.Bold = true;
                }

                int rowIdx = 5;
                foreach (var item in dept.Items)
                {
                    ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                    ws.Cells[rowIdx, 2].Value = item.PersonnelNumber;
                    ws.Cells[rowIdx, 3].Value = item.EmployeeName;
                    ws.Cells[rowIdx, 4].Value = item.PositionTitle ?? "حسابرس";
                    ws.Cells[rowIdx, 5].Value = PositionTier.GetDisplayName(item.PositionTier);
                    ws.Cells[rowIdx, 6].Value = item.BaseBonusAmount;
                    ws.Cells[rowIdx, 7].Value = item.AdjustedBonusAmount ?? 0;
                    ws.Cells[rowIdx, 8].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                    rowIdx++;
                }

                // Summary row
                ws.Cells[rowIdx, 1].Value = "جمع کل";
                ws.Cells[rowIdx, 1].Style.Font.Bold = true;
                if (rowIdx > 5)
                {
                    ws.Cells[rowIdx, 7].Formula = $"SUM(G5:G{rowIdx - 1})";
                    ws.Cells[rowIdx, 7].Style.Font.Bold = true;
                }
            }
            else
            {
                var cols = new[] { "اداره", "شماره کارمند", "نام کارمند", "پست", "نرخ اضافه کار اولیه", "نرخ اضافه کار نهایی", "نرخ رفاهی اولیه", "نرخ رفاهی نهایی", "مبلغ اضافه کار", "مبلغ رفاهی", "وضعیت/توضیحات" };
                for (int c = 0; c < cols.Length; c++)
                {
                    ws.Cells[headerRow, c + 1].Value = cols[c];
                    ws.Cells[headerRow, c + 1].Style.Font.Bold = true;
                }

                int rowIdx = 5;
                foreach (var item in dept.Items)
                {
                    ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                    ws.Cells[rowIdx, 2].Value = item.PersonnelNumber;
                    ws.Cells[rowIdx, 3].Value = item.EmployeeName;
                    ws.Cells[rowIdx, 4].Value = item.PositionTitle ?? "حسابرس";
                    ws.Cells[rowIdx, 5].Value = item.InitialOvertimeRate;
                    ws.Cells[rowIdx, 6].Value = item.AdjustedOvertimeRate;
                    ws.Cells[rowIdx, 7].Value = item.InitialWelfareRate;
                    ws.Cells[rowIdx, 8].Value = item.AdjustedWelfareRate;
                    ws.Cells[rowIdx, 9].Value = item.CalculatedOvertimeAmount;
                    ws.Cells[rowIdx, 10].Value = item.CalculatedWelfareAmount;
                    ws.Cells[rowIdx, 11].Value = item.IsExcluded ? "محروم / مستثنی" : item.OfficerNotes;
                    rowIdx++;
                }

                // Summary row
                ws.Cells[rowIdx, 1].Value = "جمع کل";
                ws.Cells[rowIdx, 1].Style.Font.Bold = true;
                if (rowIdx > 5)
                {
                    ws.Cells[rowIdx, 9].Formula = $"SUM(I5:I{rowIdx - 1})";
                    ws.Cells[rowIdx, 9].Style.Font.Bold = true;
                    ws.Cells[rowIdx, 10].Formula = $"SUM(J5:J{rowIdx - 1})";
                    ws.Cells[rowIdx, 10].Style.Font.Bold = true;
                }
            }

            ws.Cells.AutoFitColumns();
        }

        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    public async Task<byte[]> ExportPivotExcelAsync(
        Guid cycleId,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(cycleId, includeDetails: true, cancellationToken);
        if (cycle == null) throw new KeyNotFoundException("دوره محاسبه یافت نشد");

        using var package = new ExcelPackage();
        var isBonus = cycle.ProcessType == "HalfPercentBonus";
        var ws = package.Workbook.Worksheets.Add("خلاصه تجمیعی ادارات");
        ws.View.RightToLeft = true;

        var endCol = "I";
        var titleText = isBonus
            ? $"گزارش خلاصه گروه‌بندی‌شده (پیوت) پاداش نیم درصد به تفکیک اداره — {cycle.Title}"
            : $"گزارش خلاصه گروه‌بندی‌شده (پیوت) اضافه کار و رفاهی به تفکیک اداره — {cycle.Title}";

        ws.Cells[$"A1:{endCol}3"].Merge = true;
        ws.Cells["A1"].Value = titleText;
        var headerCell = ws.Cells["A1"];
        headerCell.Style.Font.Bold = true;
        headerCell.Style.Font.Size = 12;
        headerCell.Style.Font.Color.SetColor(isBonus ? Color.Purple : Color.DarkBlue);
        headerCell.Style.WrapText = true;
        headerCell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        headerCell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

        int headerRow = 4;
        int rowIdx = 5;

        string MapStatusLabel(string status) => status switch
        {
            PayrollDepartmentStatus.Pending => "در انتظار تکمیل",
            PayrollDepartmentStatus.Draft => "پیش‌نویس",
            PayrollDepartmentStatus.Submitted => "ارسال شده",
            PayrollDepartmentStatus.DeputyApproved => "تایید معاونت",
            PayrollDepartmentStatus.Approved => "تایید نهایی",
            PayrollDepartmentStatus.Rejected => "نیازمند اصلاح",
            _ => status
        };

        if (isBonus)
        {
            var cols = new[]
            {
                "اداره",
                "وضعیت",
                "تعداد کل کارکنان",
                "تعداد مشمولین",
                "تعداد محروم/مستثنی",
                "سقف بودجه اداره (ریال)",
                "جمع پاداش تخصیصی (ریال)",
                "مانده بودجه (ریال)",
                "درصد تحقق بودجه"
            };
            for (int c = 0; c < cols.Length; c++)
            {
                var cell = ws.Cells[headerRow, c + 1];
                cell.Value = cols[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(237, 233, 254));
            }

            foreach (var dept in cycle.DepartmentEntries.OrderBy(d => d.DepartmentName))
            {
                var totalCount = dept.Items.Count;
                var excludedCount = dept.Items.Count(i => i.IsExcluded);
                var eligibleCount = totalCount - excludedCount;
                var allocatedBonus = dept.Items.Where(i => !i.IsExcluded).Sum(i => i.AdjustedBonusAmount ?? 0);

                ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                ws.Cells[rowIdx, 2].Value = MapStatusLabel(dept.Status);
                ws.Cells[rowIdx, 3].Value = totalCount;
                ws.Cells[rowIdx, 4].Value = eligibleCount;
                ws.Cells[rowIdx, 5].Value = excludedCount;
                ws.Cells[rowIdx, 6].Value = dept.BaseBonusCap ?? 0;
                ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 7].Value = allocatedBonus;
                ws.Cells[rowIdx, 7].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 8].Formula = $"F{rowIdx}-G{rowIdx}";
                ws.Cells[rowIdx, 8].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 9].Formula = $"IF(F{rowIdx}>0,G{rowIdx}/F{rowIdx},0)";
                ws.Cells[rowIdx, 9].Style.Numberformat.Format = "0.0%";
                rowIdx++;
            }

            ws.Cells[rowIdx, 1].Value = "جمع کل استان";
            ws.Cells[rowIdx, 1].Style.Font.Bold = true;
            if (rowIdx > 5)
            {
                for (int col = 3; col <= 8; col++)
                {
                    var colLetter = ((char)('A' + col - 1)).ToString();
                    var cell = ws.Cells[rowIdx, col];
                    cell.Formula = $"SUM({colLetter}5:{colLetter}{rowIdx - 1})";
                    cell.Style.Font.Bold = true;
                    cell.Style.Numberformat.Format = "#,##0";
                }
                ws.Cells[rowIdx, 9].Formula = $"IF(F{rowIdx}>0,G{rowIdx}/F{rowIdx},0)";
                ws.Cells[rowIdx, 9].Style.Font.Bold = true;
                ws.Cells[rowIdx, 9].Style.Numberformat.Format = "0.0%";
                ws.Cells[$"A{headerRow}:I{rowIdx - 1}"].AutoFilter = true;
            }
        }
        else
        {
            var cols = new[]
            {
                "اداره",
                "وضعیت",
                "تعداد کل کارکنان",
                "تعداد مشمولین",
                "سقف اضافه کار (ریال)",
                "جمع اضافه کار (ریال)",
                "سقف رفاهی (ریال)",
                "جمع رفاهی (ریال)",
                "جمع کل تخصیصی (ریال)"
            };
            for (int c = 0; c < cols.Length; c++)
            {
                var cell = ws.Cells[headerRow, c + 1];
                cell.Value = cols[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(224, 231, 255));
            }

            foreach (var dept in cycle.DepartmentEntries.OrderBy(d => d.DepartmentName))
            {
                var totalCount = dept.Items.Count;
                var eligibleCount = dept.Items.Count(i => !i.IsExcluded);
                var otCap = dept.GetEffectiveOvertimePriceCap() ?? dept.BaseOvertimeCap ?? 0;
                var wfCap = dept.GetEffectiveWelfarePriceCap() ?? dept.BaseWelfareCap ?? 0;
                var otSum = dept.Items.Where(i => !i.IsExcluded).Sum(i => i.GetEffectiveOvertimeAmount());
                var wfSum = dept.Items.Where(i => !i.IsExcluded).Sum(i => i.GetEffectiveWelfareAmount());

                ws.Cells[rowIdx, 1].Value = dept.DepartmentName;
                ws.Cells[rowIdx, 2].Value = MapStatusLabel(dept.Status);
                ws.Cells[rowIdx, 3].Value = totalCount;
                ws.Cells[rowIdx, 4].Value = eligibleCount;
                ws.Cells[rowIdx, 5].Value = otCap;
                ws.Cells[rowIdx, 5].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 6].Value = otSum;
                ws.Cells[rowIdx, 6].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 7].Value = wfCap;
                ws.Cells[rowIdx, 7].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 8].Value = wfSum;
                ws.Cells[rowIdx, 8].Style.Numberformat.Format = "#,##0";
                ws.Cells[rowIdx, 9].Formula = $"F{rowIdx}+H{rowIdx}";
                ws.Cells[rowIdx, 9].Style.Numberformat.Format = "#,##0";
                rowIdx++;
            }

            ws.Cells[rowIdx, 1].Value = "جمع کل استان";
            ws.Cells[rowIdx, 1].Style.Font.Bold = true;
            if (rowIdx > 5)
            {
                for (int col = 3; col <= 9; col++)
                {
                    var colLetter = ((char)('A' + col - 1)).ToString();
                    var cell = ws.Cells[rowIdx, col];
                    cell.Formula = $"SUM({colLetter}5:{colLetter}{rowIdx - 1})";
                    cell.Style.Font.Bold = true;
                    cell.Style.Numberformat.Format = "#,##0";
                }
                ws.Cells[$"A{headerRow}:I{rowIdx - 1}"].AutoFilter = true;
            }
        }

        ws.View.FreezePanes(5, 1);
        ws.Cells.AutoFitColumns();
        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    public async Task<PayrollCycleDetailDto> SendCycleToOfficesAsync(
        Guid cycleId,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(cycleId, includeDetails: true, cancellationToken);
        if (cycle == null) throw new KeyNotFoundException("دوره محاسبه یافت نشد");

        if (!currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) && cycle.CreatedByUserId != currentUserId)
        {
            throw new UnauthorizedAccessException("تنها ایجادکننده دوره یا مدیر سیستم مجاز به ارسال دوره به ادارات هستند.");
        }

        cycle.SendToOffices();
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetCycleByIdAsync(cycleId, currentUserId, currentUserRole, cancellationToken))!;
    }

    public async Task<PayrollCycleDetailDto> AdjustCycleTotalsAsync(
        Guid cycleId,
        AdjustCycleTotalsDto dto,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var cycle = await _cycleRepository.GetCycleByIdAsync(cycleId, includeDetails: true, cancellationToken);
        if (cycle == null) throw new KeyNotFoundException("دوره محاسبه یافت نشد");

        if (!currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) && cycle.CreatedByUserId != currentUserId)
        {
            throw new UnauthorizedAccessException("تنها ایجادکننده دوره یا مدیر سیستم مجاز به ویرایش و تعدیل مبالغ دوره هستند.");
        }

        if (cycle.Status == PayrollCycleStatus.Finalized)
        {
            throw new InvalidOperationException("امکان تغییر مبالغ در دوره نهایی‌شده وجود ندارد.");
        }

        // Load all department entries with items
        var depts = new List<PayrollDepartmentEntry>();
        foreach (var dSummary in cycle.DepartmentEntries)
        {
            var d = await _cycleRepository.GetDepartmentEntryByIdAsync(dSummary.Id, includeItems: true, cancellationToken);
            if (d != null) depts.Add(d);
        }

        long currentTotalOvertimeCap = depts.Sum(d => (long)Math.Round(d.BaseOvertimeCap ?? 0));
        long currentTotalWelfareCap = depts.Sum(d => (long)Math.Round(d.BaseWelfareCap ?? 0));

        double overtimeFactor = 1.0;
        double welfareFactor = 1.0;

        if (dto.TargetTotalOvertimeAmount.HasValue && dto.TargetTotalOvertimeAmount.Value > 0 && currentTotalOvertimeCap > 0)
        {
            overtimeFactor = (double)dto.TargetTotalOvertimeAmount.Value / currentTotalOvertimeCap;
        }
        else if (dto.OvertimeAdjustmentPercentage.HasValue)
        {
            overtimeFactor = 1.0 + (dto.OvertimeAdjustmentPercentage.Value / 100.0);
        }

        if (dto.TargetTotalWelfareAmount.HasValue && dto.TargetTotalWelfareAmount.Value > 0 && currentTotalWelfareCap > 0)
        {
            welfareFactor = (double)dto.TargetTotalWelfareAmount.Value / currentTotalWelfareCap;
        }
        else if (dto.WelfareAdjustmentPercentage.HasValue)
        {
            welfareFactor = 1.0 + (dto.WelfareAdjustmentPercentage.Value / 100.0);
        }

        bool isRated = cycle.ProcessType == "OvertimeWelfareRated";

        foreach (var dept in depts)
        {
            dept.ScaleItems(overtimeFactor, welfareFactor, isRated);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetCycleByIdAsync(cycleId, currentUserId, currentUserRole, cancellationToken))!;
    }

    public async Task<PayrollDepartmentEntrySummaryDto> TweakDepartmentValuesAsync(
        Guid departmentEntryId,
        TweakDepartmentValuesDto dto,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var dept = await _cycleRepository.GetDepartmentEntryByIdAsync(departmentEntryId, includeItems: true, cancellationToken);
        if (dept == null) throw new KeyNotFoundException("رکورد اداره یافت نشد");

        if (!currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) &&
            dept.PayrollCycle?.CreatedByUserId != currentUserId)
        {
            throw new UnauthorizedAccessException("تنها ایجادکننده دوره یا مدیر سیستم مجاز به تغییر مقادیر اولیه اداره هستند.");
        }

        if (dept.PayrollCycle?.Status == PayrollCycleStatus.Finalized)
        {
            throw new InvalidOperationException("امکان ویرایش مقادیر در دوره نهایی‌شده وجود ندارد.");
        }

        bool isRated = dept.PayrollCycle?.ProcessType == "OvertimeWelfareRated";

        // Update caps
        dept.UpdateCaps(dto.BaseOvertimeCap, dto.BaseWelfareCap);

        var activeItems = dept.Items.Where(i => !i.IsExcluded).ToList();
        long currentDeptOvertime = activeItems.Sum(i => i.GetEffectiveOvertimeAmount());
        long currentDeptWelfare = activeItems.Sum(i => i.GetEffectiveWelfareAmount());

        double otFactor = 1.0;
        double wfFactor = 1.0;

        if (dto.TotalOvertimeAmount.HasValue && dto.TotalOvertimeAmount.Value > 0 && currentDeptOvertime > 0)
        {
            otFactor = (double)dto.TotalOvertimeAmount.Value / currentDeptOvertime;
        }

        if (dto.TotalWelfareAmount.HasValue && dto.TotalWelfareAmount.Value > 0 && currentDeptWelfare > 0)
        {
            wfFactor = (double)dto.TotalWelfareAmount.Value / currentDeptWelfare;
        }

        if (otFactor != 1.0 || wfFactor != 1.0)
        {
            dept.ScaleItems(otFactor, wfFactor, isRated);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToDepartmentSummary(dept, dept.PayrollCycle?.ProcessType ?? "OvertimeWelfareRated");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Private Helpers
    // ─────────────────────────────────────────────────────────────────────────

    private async Task ValidateDepartmentAccessAsync(
        string departmentName,
        Guid currentUserId,
        string currentUserRole,
        CancellationToken ct)
    {
        if (currentUserRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
        {
            return; // Admin has organization-wide access for monitoring, review and master export
        }

        var userResult = await _userRepository.GetByIdAsync(currentUserId, ct);
        var user = userResult.Value;
        if (user == null || !user.HasOfficeAccess(departmentName))
        {
            var assigned = user != null ? string.Join(", ", user.GetAssignedOfficeCodes()) : "";
            if (string.IsNullOrEmpty(assigned))
            {
                assigned = user?.Employee?.ServiceUnit ?? "فاقد اداره";
            }
            throw new UnauthorizedAccessException($"دسترسی غیرمجاز: شما فقط مجاز به مشاهده و مدیریت کاربرگ ادارات منتسب به خود ({assigned}) هستید.");
        }
    }

    private static PayrollCycleSummaryDto MapToSummary(PayrollCycle c)
    {
        var depts = c.DepartmentEntries.ToList();
        var allItems = depts.SelectMany(d => d.Items).ToList();
        return new PayrollCycleSummaryDto
        {
            Id = c.Id,
            CycleCode = c.CycleCode,
            Title = c.Title,
            ProcessType = c.ProcessType,
            FiscalYear = c.FiscalYear,
            FiscalMonth = c.FiscalMonth,
            Status = c.Status,
            Deadline = c.Deadline,
            CreatedAt = c.CreatedAt,
            CreatedByUsername = c.CreatedBy?.Username ?? "مدیر سیستم",
            TotalDepartments = depts.Count,
            SubmittedDepartments = depts.Count(d => d.Status == PayrollDepartmentStatus.Submitted || d.Status == PayrollDepartmentStatus.Approved),
            ApprovedDepartments = depts.Count(d => d.Status == PayrollDepartmentStatus.Approved),
            TotalEmployees = allItems.Count,
            TotalOvertimeAmount = allItems.Sum(i => i.GetEffectiveOvertimeAmount()),
            TotalWelfareAmount = allItems.Sum(i => i.GetEffectiveWelfareAmount()),
            TotalBonusAmount = allItems.Sum(i => i.AdjustedBonusAmount ?? 0)
        };
    }

    private static PayrollDepartmentEntrySummaryDto MapToDepartmentSummary(PayrollDepartmentEntry d, string processType)
    {
        var items = d.Items.ToList();
        return new PayrollDepartmentEntrySummaryDto
        {
            Id = d.Id,
            PayrollCycleId = d.PayrollCycleId,
            DepartmentName = d.DepartmentName,
            Status = d.Status,
            BaseOvertimeCap = d.GetEffectiveOvertimePriceCap() ?? d.BaseOvertimeCap,
            BaseWelfareCap = d.GetEffectiveWelfarePriceCap() ?? d.BaseWelfareCap,
            BaseBonusCap = d.BaseBonusCap,
            GroupHeadBonusCap = d.GroupHeadBonusCap,
            SeniorExpertBonusCap = d.SeniorExpertBonusCap,
            OtherStaffBonusCap = d.OtherStaffBonusCap,
            EmployeeCount = items.Count,
            TotalOvertimeAmount = items.Sum(i => i.GetEffectiveOvertimeAmount()),
            TotalWelfareAmount = items.Sum(i => i.GetEffectiveWelfareAmount()),
            TotalBonusAmount = items.Sum(i => i.AdjustedBonusAmount ?? 0),
            SubmittedByUsername = d.SubmittedBy?.Username,
            SubmittedAt = d.SubmittedAt,
            DeputyApprovedByUsername = d.DeputyApprovedBy?.Username,
            DeputyApprovedAt = d.DeputyApprovedAt,
            ApprovedByUsername = d.ApprovedBy?.Username,
            ApprovedAt = d.ApprovedAt,
            RejectionReason = d.RejectionReason,
            Notes = d.Notes,
            CycleTitle = d.PayrollCycle?.Title ?? string.Empty,
            CycleCode = d.PayrollCycle?.CycleCode ?? string.Empty,
            ProcessType = d.PayrollCycle?.ProcessType ?? processType,
            FiscalYear = d.PayrollCycle?.FiscalYear ?? 0,
            FiscalMonth = d.PayrollCycle?.FiscalMonth ?? 0,
            CycleStatus = d.PayrollCycle?.Status ?? string.Empty,
            CycleDeadline = d.PayrollCycle?.Deadline,
            CycleCreatedAt = d.PayrollCycle?.CreatedAt ?? d.CreatedAt,
            CurrentWorkflowStepKey = d.CurrentWorkflowStepKey
        };
    }

    private static string ExtractEmploymentType(Employee? emp, bool isLaborPosition)
    {
        if (isLaborPosition) return "مشاغل کارگری";

        if (emp != null && !string.IsNullOrWhiteSpace(emp.StatusDescription))
        {
            var desc = emp.StatusDescription;
            var idx = desc.IndexOf("نوع استخدام:", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var rest = desc.Substring(idx + "نوع استخدام:".Length);
                var pipeIdx = rest.IndexOf('|');
                var val = (pipeIdx >= 0 ? rest.Substring(0, pipeIdx) : rest).Trim();
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
        }

        return "رسمی";
    }

    private static string ExtractPosition(Employee? emp, string? itemPositionTitle)
    {
        if (emp != null)
        {
            if (!string.IsNullOrWhiteSpace(emp.CurrentPosition))
                return emp.CurrentPosition.Trim();
            if (!string.IsNullOrWhiteSpace(emp.AppointmentPosition))
                return emp.AppointmentPosition.Trim();
        }
        if (!string.IsNullOrWhiteSpace(itemPositionTitle) && itemPositionTitle != "حسابرس")
            return itemPositionTitle.Trim();
        return itemPositionTitle ?? "حسابرس";
    }

    private async Task<PayrollDepartmentEntryDto> MapToDepartmentDetailAsync(
        PayrollDepartmentEntry d,
        CancellationToken cancellationToken = default,
        string? viewerRole = null)
    {
        var empLookup = await BuildEmployeeLookupAsync(cancellationToken);
        var items = d.Items.OrderBy(i => i.PersonnelNumber).ToList();

        var activeRules = await _rulesService.GetRulesEntityAsync(cancellationToken);

        // Compute dynamic role-tree workflow metadata
        var allSteps = await _workflowService.GetStepEntitiesAsync(cancellationToken);
        PayrollWorkflowStep? currentStep = null;
        PayrollWorkflowStep? nextStep = null;
        bool canReview = false;

        bool isEditableState = d.Status == PayrollDepartmentStatus.Pending
            || d.Status == PayrollDepartmentStatus.Draft
            || d.Status == PayrollDepartmentStatus.Rejected;

        if (isEditableState)
        {
            var viewerStep = !string.IsNullOrWhiteSpace(viewerRole)
                ? await _workflowService.GetStepForRoleAsync(viewerRole, cancellationToken)
                : null;
            var afterOrder = viewerStep?.StepOrder ?? (
                allSteps.FirstOrDefault(s => s.StepKey.Equals("OfficeHead", StringComparison.OrdinalIgnoreCase))?.StepOrder ?? 0
            );
            nextStep = _workflowService.GetNextEnabledStep(allSteps, afterOrder);
            canReview = false;
        }
        else if (d.Status != PayrollDepartmentStatus.Approved)
        {
            currentStep = !string.IsNullOrWhiteSpace(d.CurrentWorkflowStepKey)
                ? allSteps.FirstOrDefault(s => s.StepKey.Equals(d.CurrentWorkflowStepKey, StringComparison.OrdinalIgnoreCase))
                : (d.Status == PayrollDepartmentStatus.DeputyApproved
                    ? allSteps.FirstOrDefault(s => s.StepKey.Equals("DirectorGeneral", StringComparison.OrdinalIgnoreCase))
                    : allSteps.FirstOrDefault(s => s.StepKey.Equals("Manager", StringComparison.OrdinalIgnoreCase)));

            var currentOrder = currentStep?.StepOrder ?? d.CurrentWorkflowStepOrder ?? 0;
            nextStep = _workflowService.GetNextEnabledStep(allSteps, currentOrder);

            if (!string.IsNullOrWhiteSpace(viewerRole))
            {
                canReview = viewerRole.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                    || (currentStep != null && currentStep.IsRoleAllowed(viewerRole));
            }
        }

        var effectiveCurrentOrder = d.Status == PayrollDepartmentStatus.Approved
            ? int.MaxValue
            : (currentStep?.StepOrder ?? d.CurrentWorkflowStepOrder ?? (isEditableState ? -1 : 0));

        var trail = allSteps.Select(s =>
        {
            string state;
            if (!s.IsEnabled)
                state = "skipped";
            else if (d.Status == PayrollDepartmentStatus.Approved)
                state = "completed";
            else if (currentStep != null && s.StepKey.Equals(currentStep.StepKey, StringComparison.OrdinalIgnoreCase))
                state = "current";
            else if (effectiveCurrentOrder >= 0 && s.StepOrder < effectiveCurrentOrder)
                state = "completed";
            else
                state = "upcoming";

            return new PayrollWorkflowStepStatusDto
            {
                StepKey = s.StepKey,
                Title = s.Title,
                StepOrder = s.StepOrder,
                IsEnabled = s.IsEnabled,
                State = state
            };
        }).ToList();

        return new PayrollDepartmentEntryDto
        {
            Id = d.Id,
            PayrollCycleId = d.PayrollCycleId,
            CycleTitle = d.PayrollCycle?.Title ?? string.Empty,
            ProcessType = d.PayrollCycle?.ProcessType ?? "OvertimeWelfareRated",
            CycleStatus = d.PayrollCycle?.Status ?? "OpenForSubmission",
            CycleDeadline = d.PayrollCycle?.Deadline,
            DepartmentName = d.DepartmentName,
            Status = d.Status,
            BaseOvertimeCap = d.GetEffectiveOvertimePriceCap() ?? d.BaseOvertimeCap,
            BaseWelfareCap = d.GetEffectiveWelfarePriceCap() ?? d.BaseWelfareCap,
            BaseBonusCap = d.BaseBonusCap,
            GroupHeadBonusCap = d.GroupHeadBonusCap,
            SeniorExpertBonusCap = d.SeniorExpertBonusCap,
            OtherStaffBonusCap = d.OtherStaffBonusCap,
            SubmittedByUsername = d.SubmittedBy?.Username,
            SubmittedAt = d.SubmittedAt,
            DeputyApprovedByUsername = d.DeputyApprovedBy?.Username,
            DeputyApprovedAt = d.DeputyApprovedAt,
            ApprovedByUsername = d.ApprovedBy?.Username,
            ApprovedAt = d.ApprovedAt,
            RejectionReason = d.RejectionReason,
            Notes = d.Notes,
            EmployeeCount = items.Count,
            TotalOvertimeAmount = items.Sum(i => i.GetEffectiveOvertimeAmount()),
            TotalWelfareAmount = items.Sum(i => i.GetEffectiveWelfareAmount()),
            TotalBonusAmount = items.Sum(i => i.AdjustedBonusAmount ?? 0),
            CurrentWorkflowStepKey = currentStep?.StepKey ?? d.CurrentWorkflowStepKey,
            CurrentWorkflowStepTitle = currentStep?.Title,
            CurrentWorkflowStepOrder = currentStep?.StepOrder ?? d.CurrentWorkflowStepOrder,
            NextWorkflowStepKey = nextStep?.StepKey,
            NextWorkflowStepTitle = nextStep?.Title,
            CanCurrentUserReview = canReview,
            WorkflowTrail = trail,
            ValidationRules = PayrollValidationRulesService.MapToDto(activeRules),
            Items = items.Select(i =>
            {
                empLookup.TryGetValue(i.PersonnelNumber.Trim(), out var emp);
                var empType = ExtractEmploymentType(emp, i.IsLaborPosition);
                var posTitle = ExtractPosition(emp, i.PositionTitle);

                return new PayrollEmployeeItemDto
                {
                    Id = i.Id,
                    DepartmentEntryId = i.DepartmentEntryId,
                    PersonnelNumber = i.PersonnelNumber,
                    EmployeeName = i.EmployeeName,
                    EmploymentType = empType,
                    PositionTitle = posTitle,
                    InitialOvertimeRate = i.InitialOvertimeRate,
                    AdjustedOvertimeRate = i.AdjustedOvertimeRate,
                    InitialWelfareRate = i.InitialWelfareRate,
                    AdjustedWelfareRate = i.AdjustedWelfareRate,
                    BaseOvertimeAmount = i.BaseOvertimeAmount,
                    BaseWelfareAmount = i.BaseWelfareAmount,
                    BaseBonusAmount = i.BaseBonusAmount,
                    AdjustedBonusAmount = i.AdjustedBonusAmount ?? 0,
                    CalculatedOvertimeAmount = i.CalculatedOvertimeAmount,
                    CalculatedWelfareAmount = i.CalculatedWelfareAmount,
                    IsLaborPosition = i.IsLaborPosition,
                    PositionTier = i.PositionTier,
                    PositionTierDisplayName = PositionTier.GetDisplayName(i.PositionTier),
                    MaxOvertimeLimit = i.IsLaborPosition ? activeRules.MaxOvertimeHoursLabor : activeRules.MaxOvertimeHoursStandard,
                    MaxBonusLimit = i.MaxBonusLimit,
                    OfficerNotes = i.OfficerNotes,
                    IsExcluded = i.IsExcluded
                };
            }).ToList()
        };
    }

    private static bool IsLaborPosition(Employee? emp)
    {
        if (emp == null) return false;
        var pos = $"{emp.CurrentPosition} {emp.AppointmentPosition}".Trim();
        if (pos.Contains("کارگر") || pos.Contains("کارگری") || pos.Contains("خدمات عمومی") || pos.Contains("راننده") || pos.Contains("تاسیسات"))
            return true;

        if (!string.IsNullOrWhiteSpace(emp.StatusDescription) && emp.StatusDescription.Contains("مشاغل کارگری"))
            return true;

        return false;
    }

    private static string ResolvePositionTier(Employee? emp)
    {
        if (emp == null) return PositionTier.OtherStaff;
        var pos = $"{emp.CurrentPosition} {emp.AppointmentPosition}".Trim();
        if (pos.Contains("رئیس گروه") || pos.Contains("رییس گروه") || pos.Contains("سرپرست گروه"))
            return PositionTier.GroupHead;
        if (pos.Contains("کارشناس ارشد"))
            return PositionTier.SeniorExpert;
        return PositionTier.OtherStaff;
    }

    private static List<IDictionary<string, object>> ReadExcel(Stream stream)
    {
        stream.Position = 0;
        return stream.Query(useHeaderRow: true)
            .Cast<IDictionary<string, object>>()
            .ToList();
    }

    private static string NormalizeKey(string? value) => (value ?? string.Empty).Trim();

    private static string GetStr(IDictionary<string, object> row, string key)
    {
        if (row.TryGetValue(key, out var val) && val != null)
            return val.ToString()?.Trim() ?? string.Empty;
        return string.Empty;
    }

    private static double? GetDouble(IDictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out var val) || val == null) return null;
        if (val is double d) return d;
        if (val is decimal dec) return (double)dec;
        if (val is int i) return i;
        if (val is long l) return l;
        if (double.TryParse(val.ToString(), out var parsed)) return parsed;
        return null;
    }

    private static Dictionary<string, string> BuildDeptLookup(List<IDictionary<string, object>> deptRows)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in deptRows)
        {
            var num = NormalizeKey(GetStr(r, "شماره کارمند"));
            if (!string.IsNullOrEmpty(num))
            {
                var dept = GetStr(r, "اداره");
                dict.TryAdd(num, string.IsNullOrEmpty(dept) ? "نامشخص" : dept);
            }
        }
        return dict;
    }

    private static Dictionary<string, IDictionary<string, object>> BuildCoefLookup(List<IDictionary<string, object>> coefRows)
    {
        return coefRows
            .GroupBy(r => NormalizeKey(GetStr(r, "اداره")))
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
    }

    private async Task<Dictionary<string, Employee>> BuildEmployeeLookupAsync(CancellationToken ct)
    {
        var all = await _employeeRepository.GetAllAsync(ct);
        return all.ToDictionary(e => e.PersonnelNumber.Trim(), e => e, StringComparer.OrdinalIgnoreCase);
    }

    private static string SafeSheetName(string name)
    {
        var invalidChars = new[] { '\\', '/', '?', '*', '[', ']' };
        var safe = new string(name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());
        return safe.Length > 31 ? safe.Substring(0, 31) : safe;
    }
}
