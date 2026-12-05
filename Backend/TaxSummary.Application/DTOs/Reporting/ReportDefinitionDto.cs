using TaxSummary.Domain.Enums;

namespace TaxSummary.Application.DTOs.Reporting;

public class ReportDefinitionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ReportDomainSource DomainSource { get; set; }
    public ReportCategory Category { get; set; }
    public ReportType Type { get; set; }
    public bool IsSystemReport { get; set; }
    public string SourceKind { get; set; } = "System"; // "System" | "Excel" | "SqlServer"
    public bool IsActive { get; set; }
    public string? RequiredRole { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsExpired { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool IsPinned { get; set; }
    public DateTime? PinnedAt { get; set; }
    public int? DisplayOrder { get; set; }
    public List<ReportColumnMetadataDto> Columns { get; set; } = new();
    public PivotQueryRequestDto? DefaultPivotConfig { get; set; }
    public ReportViewSettingsDto? ViewSettings { get; set; }
    public ResolvedReportCapabilitiesDto ResolvedCapabilities { get; set; } = new();
}

public class ResolvedReportCapabilitiesDto
{
    public bool ShowPivotTab { get; set; } = true;
    public bool ShowPerformanceTab { get; set; }
    public bool ShowExecutiveKpiTab { get; set; }
    public bool ShowSqlSummaryTab { get; set; }

    /// <summary>
    /// نوع موجودیت ارزیابی‌شده در گزارش: "auditor" | "decree" | "office" | null
    /// </summary>
    public string? ActorType { get; set; }
}

public class ReportOrderItemDto
{
    public string Code { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

public class ReorderReportsRequestDto
{
    public List<ReportOrderItemDto> Items { get; set; } = new();
}
