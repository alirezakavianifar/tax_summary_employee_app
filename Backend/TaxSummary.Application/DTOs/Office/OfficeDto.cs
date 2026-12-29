namespace TaxSummary.Application.DTOs.Office;

public class OfficeDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int EmployeeCount { get; set; }
    public int UserCount { get; set; }
    public int RefundCaseCount { get; set; }
    public int AuditAssessmentCount { get; set; }
    public int SavedPresetCount { get; set; }
    public string? CanonicalKey { get; set; }
    public bool IsAuditGroup { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class MergeOfficesRequestDto
{
    public Guid TargetOfficeId { get; set; }
    public List<Guid> SourceOfficeIds { get; set; } = new();
}

public class MergeOfficesResultDto
{
    public Guid TargetOfficeId { get; set; }
    public int MergedCount { get; set; }
    public int EmployeesMoved { get; set; }
    public int UserOfficesMoved { get; set; }
    public int RefundCasesMoved { get; set; }
    public int AuditAssessmentsMoved { get; set; }
    public int SavedPresetsMoved { get; set; }
}

public class AutoMergeDuplicatesResultDto
{
    public int MergedCount { get; set; }
}

public class OfficeSummaryDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class CreateOfficeRequestDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class UpdateOfficeRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}
