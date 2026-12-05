namespace TaxSummary.Domain.Entities;

/// <summary>
/// Represents system-wide branding and organizational configurations.
/// </summary>
public class SystemSetting
{
    public const string DefaultSettingKey = "Branding";
    public const string DefaultOrganizationName = "اداره کل امور مالیاتی استان خوزستان";
    public const string DefaultSystemTitle = "سامانه یکپارچه امور سازمانی و مالیاتی";
    public const string DefaultLogoPath = "/images/Intamedia_Logo.png";
    public const string DefaultReportingModuleTitle = "سامانه آمار و هوش تجاری";
    public const string DefaultReportingModuleSubtitle = "اداره کل امور مالیاتی استان خوزستان";
    public const string DefaultReportingCatalogTitle = "کاتالوگ گزارش‌های مصوب و پایگاه‌های داده";
    public const string DefaultReportingCatalogSubtitle = "مجموعه گزارش‌های استاندارد سازمانی و مجموعه داده‌های بارگذاری شده از اکسل با امکان فیلتر، سفارشی‌سازی و مدیریت چرخه عمر";
    public const string DefaultFooterCopyrightText = "تمامی حقوق محفوظ است.";
    public const string DefaultFooterVersionText = "v2.0";
    public const string DefaultFooterBadgeText = "سامانه رسمی";
    public const string DefaultFooterLinksJson = "[{\"id\":\"link-about\",\"title\":\"راهنمای سامانه\",\"url\":\"/about\",\"isExternal\":false,\"isVisible\":true,\"order\":1},{\"id\":\"link-intamedia\",\"title\":\"پرتال سازمان امور مالیاتی\",\"url\":\"https://www.intamedia.ir\",\"isExternal\":true,\"isVisible\":true,\"order\":2},{\"id\":\"link-mytax\",\"title\":\"درگاه ملی خدمات مالیاتی\",\"url\":\"https://my.tax.gov.ir\",\"isExternal\":true,\"isVisible\":true,\"order\":3}]";
    public const string DefaultCollapsedMenuExpandMode = "click";
    public const bool DefaultShowReportingSubNav = true;
    public const string DefaultReportVisualPolicyJson = "{\"motionMode\":\"full\",\"respectReducedMotion\":true,\"allowCreatorCustomization\":false,\"allowPresetCustomization\":false,\"allowedThemes\":[\"blue\",\"emerald\",\"purple\",\"amber\",\"rose\",\"cyan\",\"indigo\",\"slate\"],\"allowedEffects\":[\"none\",\"subtle-lift\",\"shimmer\",\"glow\",\"pulse-ring\"],\"enableTableDataBars\":true,\"enableSemanticBadges\":true,\"enableSkeletonLoading\":true,\"enableLiveBeacons\":true,\"enableEntranceAnimation\":true,\"systemDefault\":{\"colorTheme\":\"amber\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"excelDefault\":{\"colorTheme\":\"emerald\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"sqlServerDefault\":{\"colorTheme\":\"blue\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"showLiveBeacon\":true,\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"},\"presetDefault\":{\"colorTheme\":\"amber\",\"cardStyle\":\"classic\",\"hoverEffect\":\"subtle-lift\",\"tableDensity\":\"normal\",\"showDataBars\":true,\"semanticBadges\":true,\"rowHighlightMode\":\"zebra\"}}";
    public const string DefaultReportFreshnessPolicyJson = "{\"enabled\":true,\"excelDefaultIntervalDays\":14,\"sqlServerDefaultIntervalDays\":30,\"systemDefaultIntervalDays\":30,\"warningLeadDays\":3,\"ttlWarningLeadDays\":5}";

    public Guid Id { get; private set; }
    public string SettingKey { get; private set; } = DefaultSettingKey;
    public string OrganizationName { get; private set; } = DefaultOrganizationName;
    public string SystemTitle { get; private set; } = DefaultSystemTitle;
    public string LogoPath { get; private set; } = DefaultLogoPath;
    public string ReportingModuleTitle { get; private set; } = DefaultReportingModuleTitle;
    public string ReportingModuleSubtitle { get; private set; } = DefaultReportingModuleSubtitle;
    public string ReportingCatalogTitle { get; private set; } = DefaultReportingCatalogTitle;
    public string ReportingCatalogSubtitle { get; private set; } = DefaultReportingCatalogSubtitle;
    public string FooterCopyrightText { get; private set; } = DefaultFooterCopyrightText;
    public string FooterVersionText { get; private set; } = DefaultFooterVersionText;
    public string FooterBadgeText { get; private set; } = DefaultFooterBadgeText;
    public string FooterLinksJson { get; private set; } = DefaultFooterLinksJson;
    public string CollapsedMenuExpandMode { get; private set; } = DefaultCollapsedMenuExpandMode;
    public bool ShowReportingSubNav { get; private set; } = DefaultShowReportingSubNav;
    public string ReportVisualPolicyJson { get; private set; } = DefaultReportVisualPolicyJson;
    public string ReportFreshnessPolicyJson { get; private set; } = DefaultReportFreshnessPolicyJson;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; private set; }

    private SystemSetting() { }

    public static SystemSetting CreateDefault()
    {
        return new SystemSetting
        {
            Id = Guid.NewGuid(),
            SettingKey = DefaultSettingKey,
            OrganizationName = DefaultOrganizationName,
            SystemTitle = DefaultSystemTitle,
            LogoPath = DefaultLogoPath,
            ReportingModuleTitle = DefaultReportingModuleTitle,
            ReportingModuleSubtitle = DefaultReportingModuleSubtitle,
            ReportingCatalogTitle = DefaultReportingCatalogTitle,
            ReportingCatalogSubtitle = DefaultReportingCatalogSubtitle,
            FooterCopyrightText = DefaultFooterCopyrightText,
            FooterVersionText = DefaultFooterVersionText,
            FooterBadgeText = DefaultFooterBadgeText,
            FooterLinksJson = DefaultFooterLinksJson,
            CollapsedMenuExpandMode = DefaultCollapsedMenuExpandMode,
            ShowReportingSubNav = DefaultShowReportingSubNav,
            ReportVisualPolicyJson = DefaultReportVisualPolicyJson,
            ReportFreshnessPolicyJson = DefaultReportFreshnessPolicyJson,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public void UpdateBranding(
        string organizationName,
        string systemTitle,
        string? logoPath,
        string reportingModuleTitle,
        string reportingModuleSubtitle,
        string? footerCopyrightText,
        string? footerVersionText,
        string? footerBadgeText,
        string? footerLinksJson,
        string? updatedBy,
        string? collapsedMenuExpandMode = null,
        bool? showReportingSubNav = null,
        string? reportingCatalogTitle = null,
        string? reportingCatalogSubtitle = null,
        string? reportVisualPolicyJson = null)
    {
        OrganizationName = string.IsNullOrWhiteSpace(organizationName) ? DefaultOrganizationName : organizationName.Trim();
        SystemTitle = string.IsNullOrWhiteSpace(systemTitle) ? DefaultSystemTitle : systemTitle.Trim();
        if (!string.IsNullOrWhiteSpace(logoPath))
        {
            LogoPath = logoPath.Trim();
        }
        ReportingModuleTitle = string.IsNullOrWhiteSpace(reportingModuleTitle) ? DefaultReportingModuleTitle : reportingModuleTitle.Trim();
        ReportingModuleSubtitle = string.IsNullOrWhiteSpace(reportingModuleSubtitle) ? DefaultReportingModuleSubtitle : reportingModuleSubtitle.Trim();
        if (!string.IsNullOrWhiteSpace(reportingCatalogTitle))
        {
            ReportingCatalogTitle = reportingCatalogTitle.Trim();
        }
        if (reportingCatalogSubtitle != null)
        {
            ReportingCatalogSubtitle = reportingCatalogSubtitle.Trim();
        }
        FooterCopyrightText = footerCopyrightText != null ? footerCopyrightText.Trim() : DefaultFooterCopyrightText;
        FooterVersionText = footerVersionText != null ? footerVersionText.Trim() : string.Empty;
        FooterBadgeText = footerBadgeText != null ? footerBadgeText.Trim() : string.Empty;
        if (!string.IsNullOrWhiteSpace(footerLinksJson))
        {
            FooterLinksJson = footerLinksJson.Trim();
        }
        if (!string.IsNullOrWhiteSpace(collapsedMenuExpandMode))
        {
            CollapsedMenuExpandMode = string.Equals(collapsedMenuExpandMode, "hover", StringComparison.OrdinalIgnoreCase) ? "hover" : "click";
        }
        if (showReportingSubNav.HasValue)
        {
            ShowReportingSubNav = showReportingSubNav.Value;
        }
        if (!string.IsNullOrWhiteSpace(reportVisualPolicyJson))
        {
            ReportVisualPolicyJson = reportVisualPolicyJson.Trim();
        }
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateCollapsedMenuExpandMode(string? mode, string? updatedBy)
    {
        CollapsedMenuExpandMode = string.Equals(mode, "hover", StringComparison.OrdinalIgnoreCase) ? "hover" : "click";
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateReportingSubNavVisibility(bool isVisible, string? updatedBy)
    {
        ShowReportingSubNav = isVisible;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateReportingCatalogHeader(string? title, string? subtitle, string? updatedBy)
    {
        ReportingCatalogTitle = string.IsNullOrWhiteSpace(title) ? DefaultReportingCatalogTitle : title.Trim();
        ReportingCatalogSubtitle = subtitle != null ? subtitle.Trim() : string.Empty;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateReportVisualPolicy(string? policyJson, string? updatedBy)
    {
        ReportVisualPolicyJson = string.IsNullOrWhiteSpace(policyJson)
            ? DefaultReportVisualPolicyJson
            : policyJson.Trim();
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateReportFreshnessPolicy(string? policyJson, string? updatedBy)
    {
        ReportFreshnessPolicyJson = string.IsNullOrWhiteSpace(policyJson)
            ? DefaultReportFreshnessPolicyJson
            : policyJson.Trim();
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    public void UpdateLogo(string logoPath, string? updatedBy)
    {
        if (!string.IsNullOrWhiteSpace(logoPath))
        {
            LogoPath = logoPath.Trim();
            UpdatedAt = DateTime.UtcNow;
            UpdatedBy = updatedBy;
        }
    }

    public void ResetToDefaults(string? updatedBy)
    {
        OrganizationName = DefaultOrganizationName;
        SystemTitle = DefaultSystemTitle;
        LogoPath = DefaultLogoPath;
        ReportingModuleTitle = DefaultReportingModuleTitle;
        ReportingModuleSubtitle = DefaultReportingModuleSubtitle;
        ReportingCatalogTitle = DefaultReportingCatalogTitle;
        ReportingCatalogSubtitle = DefaultReportingCatalogSubtitle;
        FooterCopyrightText = DefaultFooterCopyrightText;
        FooterVersionText = DefaultFooterVersionText;
        FooterBadgeText = DefaultFooterBadgeText;
        FooterLinksJson = DefaultFooterLinksJson;
        CollapsedMenuExpandMode = DefaultCollapsedMenuExpandMode;
        ShowReportingSubNav = DefaultShowReportingSubNav;
        ReportVisualPolicyJson = DefaultReportVisualPolicyJson;
        ReportFreshnessPolicyJson = DefaultReportFreshnessPolicyJson;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }
}

