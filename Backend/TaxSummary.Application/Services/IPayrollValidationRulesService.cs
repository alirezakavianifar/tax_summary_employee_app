using TaxSummary.Application.DTOs;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Application.Services;

public interface IPayrollValidationRulesService
{
    Task<PayrollValidationRules> GetRulesEntityAsync(CancellationToken cancellationToken = default);
    Task<PayrollValidationRulesDto> GetRulesAsync(CancellationToken cancellationToken = default);
    Task<PayrollValidationRulesDto> UpdateRulesAsync(
        UpdatePayrollValidationRulesRequest request,
        Guid updatedByUserId,
        CancellationToken cancellationToken = default);
    Task<PayrollValidationRulesDto> ResetToDefaultsAsync(
        Guid updatedByUserId,
        CancellationToken cancellationToken = default);
}
