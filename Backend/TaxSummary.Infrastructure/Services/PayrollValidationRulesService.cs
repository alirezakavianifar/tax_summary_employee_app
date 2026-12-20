using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.Services;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services;

public class PayrollValidationRulesService : IPayrollValidationRulesService
{
    private readonly TaxSummaryDbContext _dbContext;

    public PayrollValidationRulesService(TaxSummaryDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PayrollValidationRules> GetRulesEntityAsync(CancellationToken cancellationToken = default)
    {
        var rules = await _dbContext.PayrollValidationRules.FirstOrDefaultAsync(cancellationToken);
        if (rules == null)
        {
            rules = PayrollValidationRules.CreateDefault();
            await _dbContext.PayrollValidationRules.AddAsync(rules, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        return rules;
    }

    public async Task<PayrollValidationRulesDto> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        var rules = await GetRulesEntityAsync(cancellationToken);
        return MapToDto(rules);
    }

    public async Task<PayrollValidationRulesDto> UpdateRulesAsync(
        UpdatePayrollValidationRulesRequest request,
        Guid updatedByUserId,
        CancellationToken cancellationToken = default)
    {
        var rules = await GetRulesEntityAsync(cancellationToken);
        rules.Update(
            maxOvertimeHoursStandard: request.MaxOvertimeHoursStandard,
            maxOvertimeHoursLabor: request.MaxOvertimeHoursLabor,
            enableMinOvertimeThreshold: request.EnableMinOvertimeThreshold,
            minOvertimeHoursThreshold: request.MinOvertimeHoursThreshold,
            requireIntegerOvertime: request.RequireIntegerOvertime,
            maxWelfarePercentage: request.MaxWelfarePercentage,
            enableMinWelfareThreshold: request.EnableMinWelfareThreshold,
            minWelfarePercentageThreshold: request.MinWelfarePercentageThreshold,
            updatedByUserId: updatedByUserId);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapToDto(rules);
    }

    public async Task<PayrollValidationRulesDto> ResetToDefaultsAsync(
        Guid updatedByUserId,
        CancellationToken cancellationToken = default)
    {
        var rules = await GetRulesEntityAsync(cancellationToken);
        rules.ResetToDefaults(updatedByUserId);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapToDto(rules);
    }

    public static PayrollValidationRulesDto MapToDto(PayrollValidationRules r) => new()
    {
        Id = r.Id,
        MaxOvertimeHoursStandard = r.MaxOvertimeHoursStandard,
        MaxOvertimeHoursLabor = r.MaxOvertimeHoursLabor,
        EnableMinOvertimeThreshold = r.EnableMinOvertimeThreshold,
        MinOvertimeHoursThreshold = r.MinOvertimeHoursThreshold,
        RequireIntegerOvertime = r.RequireIntegerOvertime,
        MaxWelfarePercentage = r.MaxWelfarePercentage,
        EnableMinWelfareThreshold = r.EnableMinWelfareThreshold,
        MinWelfarePercentageThreshold = r.MinWelfarePercentageThreshold,
        UpdatedAt = r.UpdatedAt
    };
}
