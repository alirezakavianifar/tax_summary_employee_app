namespace TaxSummary.Application.DTOs;

public class PayrollWorkflowStepDto
{
    public Guid Id { get; set; }
    public string StepKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsMandatory { get; set; }
    public string AllowedRoles { get; set; } = string.Empty;
    public List<string> AllowedRolesList { get; set; } = new();
    public DateTime UpdatedAt { get; set; }
}

public class UpdatePayrollWorkflowStepDto
{
    public string StepKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public bool IsEnabled { get; set; }
    public string AllowedRoles { get; set; } = string.Empty;
}

public class UpdatePayrollWorkflowStepsRequest
{
    public List<UpdatePayrollWorkflowStepDto> Steps { get; set; } = new();
}

public class PayrollWorkflowStepStatusDto
{
    public string StepKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public bool IsEnabled { get; set; }
    public string State { get; set; } = "upcoming"; // completed, current, skipped, upcoming
}

public class PayrollDepartmentApprovalActionDto
{
    public Guid Id { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? FromStepKey { get; set; }
    public string? ToStepKey { get; set; }
    public string? PerformedByRole { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}
