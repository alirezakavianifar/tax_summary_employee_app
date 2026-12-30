using TaxSummary.Application.DTOs.Branding;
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
    public ReportFreshnessStatusDto? Freshness { get; set; }
    public bool IsUnseen { get; set; }
    public string? UnseenStatus { get; set; } // "new" | "updated" | null
    public DateTime? LastViewedAt { get; set; }
}

public class ReportFreshnessStatusDto
{
    public string Level { get; set; } = "healthy"; // "healthy" | "due_soon" | "stale" | "expiring_soon" | "critical" | "snoozed" | "exempt"
    public DateTime EffectiveReferenceDate { get; set; }
    public DateTime? LastDataRefreshedAt { get; set; }
    public int? RefreshIntervalDays { get; set; }
    public int EffectiveIntervalDays { get; set; }
    public int AgeDays { get; set; }
    public int? DaysUntilStale { get; set; }
    public int? DaysUntilExpiry { get; set; }
    public DateTime? FreshnessSnoozedUntil { get; set; }
    public bool IsSnoozed { get; set; }
    public bool NeedsAttention { get; set; }
    public List<string> Reasons { get; set; } = new();
    public List<string> RecommendedActions { get; set; } = new();
}

public class AdminReportFreshnessAlertItemDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ReportDomainSource DomainSource { get; set; }
    public string SourceKind { get; set; } = "System";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public ReportFreshnessStatusDto Freshness { get; set; } = new();
}

public class AdminReportFreshnessSummaryDto
{
    public int TotalActiveReports { get; set; }
    public int CriticalCount { get; set; }
    public int StaleCount { get; set; }
    public int ExpiringSoonCount { get; set; }
    public int DueSoonCount { get; set; }
    public int SnoozedCount { get; set; }
    public int ActionRequiredCount { get; set; }
    public ReportFreshnessPolicyDto Policy { get; set; } = new();
    public List<AdminReportFreshnessAlertItemDto> Alerts { get; set; } = new();
}

public class MarkReportRefreshedRequestDto
{
    public int? RefreshIntervalDays { get; set; }
    public bool ClearRefreshInterval { get; set; }
    public int? ExtendValidityDays { get; set; }
}

public class UpdateReportFreshnessSettingsRequestDto
{
    public int? RefreshIntervalDays { get; set; }
    public bool ClearRefreshInterval { get; set; }
    public int? SnoozeDays { get; set; }
    public bool ClearSnooze { get; set; }
}

public class UpdateReportMetadataRequestDto
{
    public string? Title { get; set; }
    public string? Description { get; set; }
}

public class ResolvedReportCapabilitiesDto
{
    public bool ShowPivotTab { get; set; } = true;
    public bool ShowPerformanceTab { get; set; }
    public bool ShowExecutiveKpiTab { get; set; }
    public bool ShowSqlSummaryTab { get; set; }
    public bool ShowTaxpayerDrilldownTab { get; set; }
    public bool HasSupervisorData { get; set; }
    public bool HasOfficeData { get; set; }

    /// <summary>
    /// نوع موجودیت ارزیابی‌شده در گزارش: "auditor" | "decree" | "office" | "supervisor" | null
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
