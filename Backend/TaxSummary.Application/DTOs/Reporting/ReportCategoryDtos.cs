using System;

namespace TaxSummary.Application.DTOs.Reporting;

public class ReportCategoryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int DisplayOrder { get; set; }
    public string? ColorTheme { get; set; }
    public string? IconName { get; set; }
    public bool IsSystem { get; set; }
    public int ReportCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class CreateReportCategoryDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public string? ColorTheme { get; set; }
    public string? IconName { get; set; }
}

public class UpdateReportCategoryDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ColorTheme { get; set; }
    public string? IconName { get; set; }
}

public class ReportCategoryOrderItemDto
{
    public int Id { get; set; }
    public int DisplayOrder { get; set; }
}

public class ReorderReportCategoriesDto
{
    public List<ReportCategoryOrderItemDto> Items { get; set; } = new();
}

public class UpdateReportCategoryAssignmentDto
{
    public int CategoryId { get; set; }
}
