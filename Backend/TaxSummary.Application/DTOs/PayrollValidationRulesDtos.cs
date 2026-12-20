namespace TaxSummary.Application.DTOs;

public class PayrollValidationRulesDto
{
    public Guid Id { get; set; }
    public double MaxOvertimeHoursStandard { get; set; }
    public double MaxOvertimeHoursLabor { get; set; }
    public bool EnableMinOvertimeThreshold { get; set; }
    public double MinOvertimeHoursThreshold { get; set; }
    public bool RequireIntegerOvertime { get; set; }
    public double MaxWelfarePercentage { get; set; }
    public bool EnableMinWelfareThreshold { get; set; }
    public double MinWelfarePercentageThreshold { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdatePayrollValidationRulesRequest
{
    public double MaxOvertimeHoursStandard { get; set; }
    public double MaxOvertimeHoursLabor { get; set; }
    public bool EnableMinOvertimeThreshold { get; set; }
    public double MinOvertimeHoursThreshold { get; set; }
    public bool RequireIntegerOvertime { get; set; }
    public double MaxWelfarePercentage { get; set; }
    public bool EnableMinWelfareThreshold { get; set; }
    public double MinWelfarePercentageThreshold { get; set; }
}
