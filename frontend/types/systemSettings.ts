export interface FooterLinkDto {
  id: string
  title: string
  url: string
  isExternal: boolean
  isVisible: boolean
  order: number
}

export interface ReportVisualPresetDefaults {
  colorTheme: 'blue' | 'emerald' | 'purple' | 'amber' | 'rose' | 'cyan' | 'indigo' | 'slate'
  cardStyle: 'classic' | 'top-banner' | 'glass' | 'elevated' | 'left-accent'
  hoverEffect: 'none' | 'subtle-lift' | 'shimmer' | 'glow' | 'pulse-ring'
  iconName?: string | null
  showLiveBeacon?: boolean | null
  tableDensity: 'compact' | 'normal' | 'comfortable'
  showDataBars: boolean
  semanticBadges: boolean
  rowHighlightMode: 'zebra' | 'clean' | 'spotlight'
}

export interface ReportCategoryBarConfig {
  shape: 'rounded' | 'pill' | 'underline' | 'segmented'
  fillStyle: 'solid' | 'soft' | 'outline'
  layout: 'wrap' | 'scroll'
  showCounts: boolean
  allTabLabel?: string | null
  allTabTheme?: string | null
  allTabIcon?: string | null
  archivedTabLabel?: string | null
  archivedTabTheme?: string | null
}

export interface ReportVisualPolicy {
  motionMode: 'full' | 'subtle' | 'minimal'
  respectReducedMotion: boolean
  allowCreatorCustomization: boolean
  allowPresetCustomization: boolean
  allowedThemes: string[]
  allowedEffects: string[]
  enableTableDataBars: boolean
  enableSemanticBadges: boolean
  enableSkeletonLoading: boolean
  enableLiveBeacons: boolean
  enableEntranceAnimation: boolean
  systemDefault: ReportVisualPresetDefaults
  excelDefault: ReportVisualPresetDefaults
  sqlServerDefault: ReportVisualPresetDefaults
  presetDefault: ReportVisualPresetDefaults
  categoryBar?: ReportCategoryBarConfig
}

export interface ReportFreshnessPolicy {
  enabled: boolean
  excelDefaultIntervalDays: number
  sqlServerDefaultIntervalDays: number
  systemDefaultIntervalDays: number
  warningLeadDays: number
  ttlWarningLeadDays: number
}

export interface SystemSettingsDto {
  id: string
  settingKey: string
  organizationName: string
  systemTitle: string
  logoPath: string
  reportingModuleTitle: string
  reportingModuleSubtitle: string
  reportingCatalogTitle?: string
  reportingCatalogSubtitle?: string
  footerCopyrightText: string
  footerVersionText: string
  footerBadgeText: string
  footerLinksJson: string
  footerLinks?: FooterLinkDto[]
  collapsedMenuExpandMode?: 'click' | 'hover'
  showReportingSubNav?: boolean
  reportVisualPolicyJson?: string
  reportVisualPolicy?: ReportVisualPolicy
  reportFreshnessPolicyJson?: string
  reportFreshnessPolicy?: ReportFreshnessPolicy
  updatedAt: string
  updatedBy: string | null
}

export interface UpdateSystemSettingsPayload {
  organizationName: string
  systemTitle: string
  logoPath?: string
  reportingModuleTitle: string
  reportingModuleSubtitle: string
  reportingCatalogTitle?: string
  reportingCatalogSubtitle?: string
  footerCopyrightText?: string
  footerVersionText?: string
  footerBadgeText?: string
  footerLinksJson?: string
  collapsedMenuExpandMode?: 'click' | 'hover'
  showReportingSubNav?: boolean
  reportVisualPolicyJson?: string
}

export interface UpdateMenuExpandModePayload {
  mode: 'click' | 'hover'
}

export interface UpdateReportingSubNavPayload {
  showReportingSubNav: boolean
}

export interface UpdateReportingCatalogHeaderPayload {
  reportingCatalogTitle: string
  reportingCatalogSubtitle?: string
}

