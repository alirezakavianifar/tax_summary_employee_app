using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.Services;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services;

public class PayrollWorkflowSettingsService : IPayrollWorkflowSettingsService
{
    private readonly TaxSummaryDbContext _dbContext;

    public PayrollWorkflowSettingsService(TaxSummaryDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<PayrollWorkflowStep>> GetStepEntitiesAsync(CancellationToken cancellationToken = default)
    {
        var steps = await _dbContext.PayrollWorkflowSteps
            .OrderBy(s => s.StepOrder)
            .ToListAsync(cancellationToken);

        if (steps.Count == 0)
        {
            var defaults = DefaultPayrollWorkflowSteps.GetDefaults();
            await _dbContext.PayrollWorkflowSteps.AddRangeAsync(defaults, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return defaults.OrderBy(s => s.StepOrder).ToList();
        }

        return steps;
    }

    public async Task<List<PayrollWorkflowStepDto>> GetAllStepsAsync(CancellationToken cancellationToken = default)
    {
        var steps = await GetStepEntitiesAsync(cancellationToken);
        return steps.Select(MapToDto).ToList();
    }

    public async Task<List<PayrollWorkflowStepDto>> UpdateStepsAsync(
        UpdatePayrollWorkflowStepsRequest request,
        Guid updatedByUserId,
        CancellationToken cancellationToken = default)
    {
        if (request?.Steps == null || request.Steps.Count == 0)
            throw new ArgumentException("فهرست مراحل گردش کار نمی‌تواند خالی باشد.");

        if (!request.Steps.Any(s => s.IsEnabled))
            throw new InvalidOperationException("حداقل یک نقش در درخت گردش کار باید فعال باشد.");

        var existing = await _dbContext.PayrollWorkflowSteps.ToListAsync(cancellationToken);
        var existingByKey = existing.ToDictionary(s => s.StepKey, StringComparer.OrdinalIgnoreCase);

        foreach (var item in request.Steps)
        {
            if (existingByKey.TryGetValue(item.StepKey, out var step))
            {
                step.Update(
                    title: item.Title,
                    description: item.Description,
                    stepOrder: item.StepOrder,
                    isEnabled: item.IsEnabled,
                    allowedRoles: item.AllowedRoles,
                    updatedByUserId: updatedByUserId);
            }
            else
            {
                var created = PayrollWorkflowStep.Create(
                    stepKey: item.StepKey,
                    title: item.Title,
                    description: item.Description,
                    stepOrder: item.StepOrder,
                    isEnabled: item.IsEnabled,
                    isMandatory: false,
                    allowedRoles: item.AllowedRoles,
                    createdByUserId: updatedByUserId);
                await _dbContext.PayrollWorkflowSteps.AddAsync(created, cancellationToken);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await GetAllStepsAsync(cancellationToken);
    }

    public async Task<List<PayrollWorkflowStepDto>> ResetToDefaultsAsync(
        Guid updatedByUserId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.PayrollWorkflowSteps.ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            _dbContext.PayrollWorkflowSteps.RemoveRange(existing);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var defaults = DefaultPayrollWorkflowSteps.GetDefaults();
        await _dbContext.PayrollWorkflowSteps.AddRangeAsync(defaults, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return defaults.OrderBy(s => s.StepOrder).Select(MapToDto).ToList();
    }

    public async Task<PayrollWorkflowStep?> GetStepForRoleAsync(string role, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(role))
            return null;

        var steps = await GetStepEntitiesAsync(cancellationToken);
        // Exact StepKey match first, then AllowedRoles match (excluding Admin wildcard)
        if (role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            return null;

        return steps.FirstOrDefault(s => s.StepKey.Equals(role, StringComparison.OrdinalIgnoreCase))
            ?? steps.FirstOrDefault(s => s.GetAllowedRolesList().Any(r => r.Equals(role, StringComparison.OrdinalIgnoreCase)));
    }

    public PayrollWorkflowStep? GetNextEnabledStep(IEnumerable<PayrollWorkflowStep> orderedSteps, int afterOrder)
    {
        return orderedSteps
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault(s => s.IsEnabled && s.StepOrder > afterOrder);
    }

    public List<PayrollWorkflowStep> GetSkippedStepsBetween(
        IEnumerable<PayrollWorkflowStep> orderedSteps,
        int afterOrder,
        int? targetOrder)
    {
        return orderedSteps
            .OrderBy(s => s.StepOrder)
            .Where(s => !s.IsEnabled && s.StepOrder > afterOrder && (!targetOrder.HasValue || s.StepOrder < targetOrder.Value))
            .ToList();
    }

    public async Task RecordActionAsync(
        Guid departmentEntryId,
        string actionType,
        string? fromStepKey,
        string? toStepKey,
        Guid? performedByUserId,
        string? performedByRole,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        var action = PayrollDepartmentApprovalAction.Create(
            departmentEntryId,
            actionType,
            fromStepKey,
            toStepKey,
            performedByUserId,
            performedByRole,
            notes);
        await _dbContext.PayrollDepartmentApprovalActions.AddAsync(action, cancellationToken);
    }

    private static PayrollWorkflowStepDto MapToDto(PayrollWorkflowStep step) => new()
    {
        Id = step.Id,
        StepKey = step.StepKey,
        Title = step.Title,
        Description = step.Description,
        StepOrder = step.StepOrder,
        IsEnabled = step.IsEnabled,
        IsMandatory = step.IsMandatory,
        AllowedRoles = step.AllowedRoles,
        AllowedRolesList = step.GetAllowedRolesList(),
        UpdatedAt = step.UpdatedAt
    };
}
