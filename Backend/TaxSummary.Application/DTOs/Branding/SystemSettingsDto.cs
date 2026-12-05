namespace TaxSummary.Application.DTOs.Branding;

public class FooterLinkDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool IsExternal { get; set; }
    public bool IsVisible { get; set; } = true;
    public int Order { get; set; }
}

public class ReportVisualPresetDefaultsDto
{
    public string ColorTheme { get; set; } = "amber";
    public string CardStyle { get; set; } = "classic";
    public string HoverEffect { get; set; } = "subtle-lift";
    public string? IconName { get; set; }
    public bool? ShowLiveBeacon { get; set; }
    public string TableDensity { get; set; } = "normal";
    public bool ShowDataBars { get; set; } = true;
    public bool SemanticBadges { get; set; } = true;
    public string RowHighlightMode { get; set; } = "zebra";
}

public class ReportCategoryBarConfigDto
{
    public string Shape { get; set; } = "rounded"; // "rounded" | "pill" | "underline" | "segmented"
    public string FillStyle { get; set; } = "solid"; // "solid" | "soft" | "outline"
    public string Layout { get; set; } = "wrap"; // "wrap" | "scroll"
    public bool ShowCounts { get; set; } = true;
    public string? AllTabLabel { get; set; } = "تمام حوزه‌ها";
    public string? AllTabTheme { get; set; } = "amber";
    public string? AllTabIcon { get; set; }
    public string? ArchivedTabLabel { get; set; } = "بایگانی / غیرفعال";
    public string? ArchivedTabTheme { get; set; } = "slate";
}

public class ReportVisualPolicyDto
{
    public string MotionMode { get; set; } = "full"; // "full" | "subtle" | "minimal"
    public bool RespectReducedMotion { get; set; } = true;
    public bool AllowCreatorCustomization { get; set; }
    public bool AllowPresetCustomization { get; set; }
    public List<string> AllowedThemes { get; set; } = new() { "blue", "emerald", "purple", "amber", "rose", "cyan", "indigo", "slate" };
    public List<string> AllowedEffects { get; set; } = new() { "none", "subtle-lift", "shimmer", "glow", "pulse-ring" };
    public bool EnableTableDataBars { get; set; } = true;
    public bool EnableSemanticBadges { get; set; } = true;
    public bool EnableSkeletonLoading { get; set; } = true;
    public bool EnableLiveBeacons { get; set; } = true;
    public bool EnableEntranceAnimation { get; set; } = true;
    public ReportVisualPresetDefaultsDto SystemDefault { get; set; } = new() { ColorTheme = "amber" };
    public ReportVisualPresetDefaultsDto ExcelDefault { get; set; } = new() { ColorTheme = "emerald" };
    public ReportVisualPresetDefaultsDto SqlServerDefault { get; set; } = new() { ColorTheme = "blue", ShowLiveBeacon = true };
    public ReportVisualPresetDefaultsDto PresetDefault { get; set; } = new() { ColorTheme = "amber" };
    public ReportCategoryBarConfigDto CategoryBar { get; set; } = new();
}

public class ReportFreshnessPolicyDto
{
    public bool Enabled { get; set; } = true;
    public int ExcelDefaultIntervalDays { get; set; } = 14;
    public int SqlServerDefaultIntervalDays { get; set; } = 30;
    public int SystemDefaultIntervalDays { get; set; } = 30;
    public int WarningLeadDays { get; set; } = 3;
    public int TtlWarningLeadDays { get; set; } = 5;
}

public class SystemSettingsDto
{
    public Guid Id { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string OrganizationName { get; set; } = string.Empty;
    public string SystemTitle { get; set; } = string.Empty;
    public string LogoPath { get; set; } = string.Empty;
    public string ReportingModuleTitle { get; set; } = string.Empty;
    public string ReportingModuleSubtitle { get; set; } = string.Empty;
    public string ReportingCatalogTitle { get; set; } = string.Empty;
    public string ReportingCatalogSubtitle { get; set; } = string.Empty;
    public string FooterCopyrightText { get; set; } = string.Empty;
    public string FooterVersionText { get; set; } = string.Empty;
    public string FooterBadgeText { get; set; } = string.Empty;
    public string FooterLinksJson { get; set; } = string.Empty;
    public List<FooterLinkDto> FooterLinks { get; set; } = new();
    public string CollapsedMenuExpandMode { get; set; } = "click";
    public bool ShowReportingSubNav { get; set; } = true;
    public string ReportVisualPolicyJson { get; set; } = string.Empty;
    public ReportVisualPolicyDto ReportVisualPolicy { get; set; } = new();
    public string ReportFreshnessPolicyJson { get; set; } = string.Empty;
    public ReportFreshnessPolicyDto ReportFreshnessPolicy { get; set; } = new();
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

public class UpdateSystemSettingsDto
{
    public string OrganizationName { get; set; } = string.Empty;
    public string SystemTitle { get; set; } = string.Empty;
    public string? LogoPath { get; set; }
    public string ReportingModuleTitle { get; set; } = string.Empty;
    public string ReportingModuleSubtitle { get; set; } = string.Empty;
    public string? ReportingCatalogTitle { get; set; }
    public string? ReportingCatalogSubtitle { get; set; }
    public string? FooterCopyrightText { get; set; }
    public string? FooterVersionText { get; set; }
    public string? FooterBadgeText { get; set; }
    public string? FooterLinksJson { get; set; }
    public string? CollapsedMenuExpandMode { get; set; }
    public bool? ShowReportingSubNav { get; set; }
    public string? ReportVisualPolicyJson { get; set; }
}

public class UpdateMenuExpandModeRequestDto
{
    public string Mode { get; set; } = "click";
}

public class UpdateReportingSubNavRequestDto
{
    public bool ShowReportingSubNav { get; set; }
}

public class UpdateReportingCatalogHeaderRequestDto
{
    public string ReportingCatalogTitle { get; set; } = string.Empty;
    public string? ReportingCatalogSubtitle { get; set; }
}

