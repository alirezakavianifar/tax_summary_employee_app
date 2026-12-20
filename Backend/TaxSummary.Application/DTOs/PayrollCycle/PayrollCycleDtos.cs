namespace TaxSummary.Application.DTOs.PayrollCycle;

public class PayrollCycleSummaryDto
{
    public Guid Id { get; set; }
    public string CycleCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProcessType { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public int FiscalMonth { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? Deadline { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedByUsername { get; set; } = string.Empty;
    public int TotalDepartments { get; set; }
    public int SubmittedDepartments { get; set; }
    public int ApprovedDepartments { get; set; }
    public int TotalEmployees { get; set; }
    public double TotalOvertimeAmount { get; set; }
    public double TotalWelfareAmount { get; set; }
    public double TotalBonusAmount { get; set; }

    // Freshness & actionability indicators
    public bool IsNewest { get; set; }
    public bool IsRecent { get; set; }
    public int PendingActionCount { get; set; }
}

public class PayrollCycleDetailDto
{
    public Guid Id { get; set; }
    public string CycleCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProcessType { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public int FiscalMonth { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? Deadline { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedByUsername { get; set; } = string.Empty;
    public DateTime? FinalizedAt { get; set; }
    public string? FinalizedByUsername { get; set; }
    public List<PayrollDepartmentEntrySummaryDto> DepartmentEntries { get; set; } = new();
}

public class PayrollCycleFilterDto
{
    public string? SearchTerm { get; set; }
    public int? FiscalYear { get; set; }
    public int? FiscalMonth { get; set; }
    public string? ProcessType { get; set; }
    public string? Status { get; set; }
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; } = true;
}

public class PayrollDepartmentEntrySummaryDto
{
    public Guid Id { get; set; }
    public Guid PayrollCycleId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double? BaseOvertimeCap { get; set; }
    public double? BaseWelfareCap { get; set; }
    public double? BaseBonusCap { get; set; }
    public double? GroupHeadBonusCap { get; set; }
    public double? SeniorExpertBonusCap { get; set; }
    public double? OtherStaffBonusCap { get; set; }
    public int EmployeeCount { get; set; }
    public double TotalOvertimeAmount { get; set; }
    public double TotalWelfareAmount { get; set; }
    public double TotalBonusAmount { get; set; }
    public string? SubmittedByUsername { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? DeputyApprovedByUsername { get; set; }
    public DateTime? DeputyApprovedAt { get; set; }
    public string? ApprovedByUsername { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
    public string? Notes { get; set; }

    // Cycle context & freshness indicators
    public string CycleTitle { get; set; } = string.Empty;
    public string CycleCode { get; set; } = string.Empty;
    public string ProcessType { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public int FiscalMonth { get; set; }
    public string CycleStatus { get; set; } = string.Empty;
    public DateTime? CycleDeadline { get; set; }
    public DateTime? CycleCreatedAt { get; set; }
    public string? CurrentWorkflowStepKey { get; set; }
    public string? CurrentWorkflowStepTitle { get; set; }
    public bool IsNewest { get; set; }
    public bool IsRecent { get; set; }
    public bool IsActionRequired { get; set; }
}

public class PayrollDepartmentEntryDto
{
    public Guid Id { get; set; }
    public Guid PayrollCycleId { get; set; }
    public string CycleTitle { get; set; } = string.Empty;
    public string ProcessType { get; set; } = string.Empty;
    public string CycleStatus { get; set; } = string.Empty;
    public DateTime? CycleDeadline { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double? BaseOvertimeCap { get; set; }
    public double? BaseWelfareCap { get; set; }
    public double? BaseBonusCap { get; set; }
    public double? GroupHeadBonusCap { get; set; }
    public double? SeniorExpertBonusCap { get; set; }
    public double? OtherStaffBonusCap { get; set; }
    public string? SubmittedByUsername { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? DeputyApprovedByUsername { get; set; }
    public DateTime? DeputyApprovedAt { get; set; }
    public string? ApprovedByUsername { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
    public string? Notes { get; set; }
    public int EmployeeCount { get; set; }
    public double TotalOvertimeAmount { get; set; }
    public double TotalWelfareAmount { get; set; }
    public double TotalBonusAmount { get; set; }

    // Dynamic role-tree workflow metadata
    public string? CurrentWorkflowStepKey { get; set; }
    public string? CurrentWorkflowStepTitle { get; set; }
    public int? CurrentWorkflowStepOrder { get; set; }
    public string? NextWorkflowStepKey { get; set; }
    public string? NextWorkflowStepTitle { get; set; }
    public bool CanCurrentUserReview { get; set; }
    public List<PayrollWorkflowStepStatusDto> WorkflowTrail { get; set; } = new();
    public PayrollValidationRulesDto? ValidationRules { get; set; }

    public List<PayrollEmployeeItemDto> Items { get; set; } = new();
}

public class PayrollEmployeeItemDto
{
    public Guid Id { get; set; }
    public Guid DepartmentEntryId { get; set; }
    public string PersonnelNumber { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmploymentType { get; set; }
    public double? InitialOvertimeRate { get; set; }
    public double? AdjustedOvertimeRate { get; set; }
    public double? InitialWelfareRate { get; set; }
    public double? AdjustedWelfareRate { get; set; }
    public double? BaseOvertimeAmount { get; set; }
    public double? BaseWelfareAmount { get; set; }
    public double? BaseBonusAmount { get; set; }
    public double? AdjustedBonusAmount { get; set; }
    public long? CalculatedOvertimeAmount { get; set; }
    public long? CalculatedWelfareAmount { get; set; }
    public bool IsLaborPosition { get; set; }
    public string PositionTier { get; set; } = string.Empty;
    public string PositionTierDisplayName { get; set; } = string.Empty;
    public string? PositionTitle { get; set; }
    public double? MaxOvertimeLimit { get; set; }
    public double? MaxBonusLimit { get; set; }
    public string? OfficerNotes { get; set; }
    public bool IsExcluded { get; set; }
}

public class SaveDepartmentDraftDto
{
    public string? Notes { get; set; }
    public List<UpdateEmployeeItemAdjustmentDto> Items { get; set; } = new();
}

public class UpdateEmployeeItemAdjustmentDto
{
    public Guid Id { get; set; }
    public double? AdjustedOvertimeRate { get; set; }
    public double? AdjustedWelfareRate { get; set; }
    public double? AdjustedBonusAmount { get; set; }
    public string? OfficerNotes { get; set; }
    public bool IsExcluded { get; set; }
}

public class SubmitDepartmentDto
{
    public string? Notes { get; set; }
    public List<UpdateEmployeeItemAdjustmentDto>? Items { get; set; }
}

public class ReviewDepartmentDto
{
    public bool Approve { get; set; }
    public string? ReviewStage { get; set; } // "Deputy" or "Manager"
    public string? RejectionReason { get; set; }
}

public class AdjustCycleTotalsDto
{
    public long? TargetTotalOvertimeAmount { get; set; }
    public long? TargetTotalWelfareAmount { get; set; }
    public double? OvertimeAdjustmentPercentage { get; set; }
    public double? WelfareAdjustmentPercentage { get; set; }
}

public class TweakDepartmentValuesDto
{
    public double? BaseOvertimeCap { get; set; }
    public double? BaseWelfareCap { get; set; }
    public long? TotalOvertimeAmount { get; set; }
    public long? TotalWelfareAmount { get; set; }
}
