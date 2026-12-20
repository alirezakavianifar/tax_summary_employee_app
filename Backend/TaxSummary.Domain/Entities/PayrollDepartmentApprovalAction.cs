namespace TaxSummary.Domain.Entities;

/// <summary>
/// Audit trail entry recording workflow routing actions (Submitted, Approved, Skipped, Rejected)
/// on a payroll department entry.
/// </summary>
public class PayrollDepartmentApprovalAction
{
    public Guid Id { get; private set; }
    public Guid PayrollDepartmentEntryId { get; private set; }
    public string ActionType { get; private set; } = string.Empty; // Submitted, Approved, Skipped, Rejected
    public string? FromStepKey { get; private set; }
    public string? ToStepKey { get; private set; }
    public Guid? PerformedByUserId { get; private set; }
    public string? PerformedByRole { get; private set; }
    public string? Notes { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public PayrollDepartmentEntry? PayrollDepartmentEntry { get; private set; }

    private PayrollDepartmentApprovalAction() { }

    public static PayrollDepartmentApprovalAction Create(
        Guid payrollDepartmentEntryId,
        string actionType,
        string? fromStepKey,
        string? toStepKey,
        Guid? performedByUserId,
        string? performedByRole,
        string? notes = null)
    {
        return new PayrollDepartmentApprovalAction
        {
            Id = Guid.NewGuid(),
            PayrollDepartmentEntryId = payrollDepartmentEntryId,
            ActionType = actionType.Trim(),
            FromStepKey = fromStepKey?.Trim(),
            ToStepKey = toStepKey?.Trim(),
            PerformedByUserId = performedByUserId,
            PerformedByRole = performedByRole?.Trim(),
            Notes = notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
    }
}
