import { apiClient } from './client'
import type {
  ReportFreshnessPolicy,
  ReportVisualPolicy,
  SystemSettingsDto,
  UpdateSystemSettingsPayload,
} from '@/types/systemSettings'

export const systemSettingsApi = {
  /**
   * Retrieves current organization branding and system title configuration.
   * Anonymous access allowed.
   */
  async getBrandingSettings(): Promise<SystemSettingsDto> {
    const response = await apiClient.get<SystemSettingsDto>('/system-settings/branding')
    return response.data
  },

  /**
   * Updates organizational name, system title, and reporting module titles.
   * Requires Admin role.
   */
  async updateBrandingSettings(payload: UpdateSystemSettingsPayload): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/branding', payload)
    return response.data
  },

  /**
   * Updates whether collapsed sidebar menus expand by click or hover.
   * Requires Admin role.
   */
  async updateMenuExpandMode(mode: 'click' | 'hover'): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/menu-expand-mode', { mode })
    return response.data
  },

  /**
   * Updates whether the sticky reporting sub-navigation bar is visible.
   * Requires Admin role.
   */
  async updateReportingSubNav(showReportingSubNav: boolean): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/reporting-subnav', {
      showReportingSubNav,
    })
    return response.data
  },

  /**
   * Updates the title and subtitle displayed on /reporting/standard.
   * Requires Admin role.
   */
  async updateReportingCatalogHeader(
    reportingCatalogTitle: string,
    reportingCatalogSubtitle: string
  ): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/reporting-catalog-header', {
      reportingCatalogTitle,
      reportingCatalogSubtitle,
    })
    return response.data
  },

  /**
   * Updates global reporting visual effects policy and per-source defaults.
   * Requires Admin role.
   */
  async updateReportVisualPolicy(policy: ReportVisualPolicy): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/report-visual-policy', policy)
    return response.data
  },

  /**
   * Updates global report freshness & staleness notification policy defaults.
   * Requires Admin role.
   */
  async updateReportFreshnessPolicy(policy: ReportFreshnessPolicy): Promise<SystemSettingsDto> {
    const response = await apiClient.put<SystemSettingsDto>('/system-settings/report-freshness-policy', policy)
    return response.data
  },

  /**
   * Uploads a new logo image file.
   * Requires Admin role.
   */
  async uploadLogo(file: File): Promise<SystemSettingsDto> {
    const formData = new FormData()
    formData.append('file', file)

    const response = await apiClient.post<SystemSettingsDto>('/system-settings/branding/logo', formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
      },
    })
    return response.data
  },

  /**
   * Resets branding back to system defaults.
   * Requires Admin role.
   */
  async resetBrandingSettings(): Promise<SystemSettingsDto> {
    const response = await apiClient.post<SystemSettingsDto>('/system-settings/branding/reset')
    return response.data
  },
}

