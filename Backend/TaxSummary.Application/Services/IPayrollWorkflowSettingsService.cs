using TaxSummary.Application.DTOs;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Application.Services;

public interface IPayrollWorkflowSettingsService
{
    Task<List<PayrollWorkflowStepDto>> GetAllStepsAsync(CancellationToken cancellationToken = default);
    Task<List<PayrollWorkflowStep>> GetStepEntitiesAsync(CancellationToken cancellationToken = default);
    Task<List<PayrollWorkflowStepDto>> UpdateStepsAsync(
        UpdatePayrollWorkflowStepsRequest request,
        Guid updatedByUserId,
        CancellationToken cancellationToken = default);
    Task<List<PayrollWorkflowStepDto>> ResetToDefaultsAsync(
        Guid updatedByUserId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Given a role name, returns the stepOrder of the lowest matching step in the configured tree (or 0 if none).
    /// </summary>
    Task<PayrollWorkflowStep?> GetStepForRoleAsync(string role, CancellationToken cancellationToken = default);

    /// <summary>
    /// Given the current step order (or null/0 for initial draft), returns the next enabled step strictly above it.
    /// </summary>
    PayrollWorkflowStep? GetNextEnabledStep(IEnumerable<PayrollWorkflowStep> orderedSteps, int afterOrder);

    /// <summary>
    /// Returns any disabled (skipped) steps strictly between two orders.
    /// </summary>
    List<PayrollWorkflowStep> GetSkippedStepsBetween(
        IEnumerable<PayrollWorkflowStep> orderedSteps,
        int afterOrder,
        int? targetOrder);

    /// <summary>
    /// Records an audit trail entry for a department workflow transition.
    /// </summary>
    Task RecordActionAsync(
        Guid departmentEntryId,
        string actionType,
        string? fromStepKey,
        string? toStepKey,
        Guid? performedByUserId,
        string? performedByRole,
        string? notes = null,
        CancellationToken cancellationToken = default);
}
