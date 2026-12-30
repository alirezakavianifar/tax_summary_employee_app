import { apiClient } from './client'
import {
  ExecutiveDashboard,
  ExecutiveKpiMetrics,
  MonthlyTrendPoint,
  TopDepartmentBudget,
  ReportDefinition,
  ReportFilterParameters,
  ReportExecutionResult,
  DynamicReportQueryRequest,
  DynamicReportResult,
  DynamicQueryMetadata,
  SavedReportPreset,
  ReportExecutiveKpi,
  PivotQueryRequest,
  PivotExecutionResult,
  PivotFieldValuesRequest,
  ReportViewSettings,
  UpdateReportMetadataRequest,
  ReportOrderItem,
  AdminReportFreshnessSummary,
  MarkReportRefreshedRequest,
  UpdateReportFreshnessSettingsRequest,
  TaxpayerDirectoryQueryRequest,
  TaxpayerDirectoryResult,
  TaxpayerSummaryQueryRequest,
  TaxpayerSummaryResult,
  TaxpayerDetailQueryRequest,
  TaxpayerDetailResult,
  TaxpayerDrilldownExportRequest,
} from '@/types/reporting'

const BASE_URL = '/reporting'

export const reportingApi = {
  // 1. Executive Analytics
  async getDashboard(params?: { fiscalYear?: number; payrollCycleId?: string; officeId?: string }): Promise<ExecutiveDashboard> {
    const res = await apiClient.get<ExecutiveDashboard>(`${BASE_URL}/executive/dashboard`, { params })
    return res.data
  },

  async getCombinedKpi(): Promise<ReportExecutiveKpi> {
    const res = await apiClient.get<ReportExecutiveKpi>(`${BASE_URL}/executive/combined-kpi`)
    return res.data
  },

  async getKpis(fiscalYear?: number): Promise<ExecutiveKpiMetrics> {
    const res = await apiClient.get<ExecutiveKpiMetrics>(`${BASE_URL}/executive/kpis`, { params: { fiscalYear } })
    return res.data
  },

  async getMonthlyTrends(fiscalYear?: number): Promise<MonthlyTrendPoint[]> {
    const res = await apiClient.get<MonthlyTrendPoint[]>(`${BASE_URL}/executive/trends`, { params: { fiscalYear } })
    return res.data
  },

  async getDepartmentBudgets(payrollCycleId?: string): Promise<TopDepartmentBudget[]> {
    const res = await apiClient.get<TopDepartmentBudget[]>(`${BASE_URL}/executive/departments`, { params: { payrollCycleId } })
    return res.data
  },

  // 2. Standard Reports
  async getCatalog(source?: number, includeInactive?: boolean): Promise<ReportDefinition[]> {
    const res = await apiClient.get<ReportDefinition[]>(`${BASE_URL}/standard/catalog`, { 
      params: { 
        source, 
        includeInactive: includeInactive || undefined 
      } 
    })
    return res.data
  },

  async toggleReportStatus(code: string, isActive?: boolean): Promise<{ message: string; isActive: boolean }> {
    const res = await apiClient.patch<{ message: string; isActive: boolean }>(`${BASE_URL}/standard/${code}/toggle-status`, null, {
      params: { isActive },
    })
    return res.data
  },

  async toggleReportPin(code: string, isPinned?: boolean): Promise<ReportDefinition> {
    const res = await apiClient.patch<ReportDefinition>(`${BASE_URL}/standard/${code}/toggle-pin`, null, {
      params: { isPinned },
    })
    return res.data
  },

  async reorderReports(items: ReportOrderItem[]): Promise<ReportDefinition[]> {
    const res = await apiClient.put<ReportDefinition[]>(`${BASE_URL}/standard/reorder`, { items })
    return res.data
  },

  async resetReportsOrder(): Promise<{ message: string }> {
    const res = await apiClient.post<{ message: string }>(`${BASE_URL}/standard/reset-order`)
    return res.data
  },

  async deleteReport(code: string): Promise<{ message: string }> {
    const res = await apiClient.delete<{ message: string }>(`${BASE_URL}/standard/${code}`)
    return res.data
  },

  async updateViewSettings(code: string, viewSettings: ReportViewSettings): Promise<ReportDefinition> {
    const res = await apiClient.patch<ReportDefinition>(`${BASE_URL}/standard/${code}/view-settings`, viewSettings)
    return res.data
  },

  async updateReportMetadata(code: string, payload: UpdateReportMetadataRequest): Promise<ReportDefinition> {
    const res = await apiClient.patch<ReportDefinition>(`${BASE_URL}/standard/${code}/metadata`, payload)
    return res.data
  },

  async updateReportCategory(code: string, categoryId: number): Promise<ReportDefinition> {
    const res = await apiClient.patch<ReportDefinition>(`${BASE_URL}/standard/${code}/category`, {
      categoryId,
    })
    return res.data
  },

  async getAdminFreshnessAlerts(): Promise<AdminReportFreshnessSummary> {
    const res = await apiClient.get<AdminReportFreshnessSummary>(`${BASE_URL}/standard/admin-freshness-alerts`)
    return res.data
  },

  async markReportViewed(code: string): Promise<{ reportCode: string; lastViewedAt: string }> {
    const res = await apiClient.post<{ reportCode: string; lastViewedAt: string }>(
      `${BASE_URL}/standard/${encodeURIComponent(code)}/mark-viewed`
    )
    return res.data
  },

  async markReportRefreshed(code: string, payload?: MarkReportRefreshedRequest): Promise<ReportDefinition> {
    const res = await apiClient.post<ReportDefinition>(`${BASE_URL}/standard/${code}/mark-refreshed`, payload || {})
    return res.data
  },

  async updateReportFreshnessSettings(
    code: string,
    payload: UpdateReportFreshnessSettingsRequest
  ): Promise<ReportDefinition> {
    const res = await apiClient.patch<ReportDefinition>(`${BASE_URL}/standard/${code}/freshness-settings`, payload)
    return res.data
  },

  async executeStandardReport(code: string, params: ReportFilterParameters): Promise<ReportExecutionResult> {
    const res = await apiClient.post<ReportExecutionResult>(`${BASE_URL}/standard/${code}/execute`, params)
    return res.data
  },

  async getReportKpi(code: string): Promise<ReportExecutiveKpi> {
    const res = await apiClient.get<ReportExecutiveKpi>(`${BASE_URL}/standard/${code}/kpi`)
    return res.data
  },

  async exportStandardReportExcel(code: string, params: ReportFilterParameters, fileName?: string): Promise<void> {
    const res = await apiClient.post(`${BASE_URL}/standard/${code}/export/excel`, params, {
      responseType: 'blob',
      timeout: 180000, // 3 minutes timeout for heavy exports up to 100,000 records
    })
    downloadBlob(res.data, fileName || `${code}_Report.xlsx`)
  },

  // 2b. Interactive Pivot Engine
  async executePivot(code: string, request: PivotQueryRequest): Promise<PivotExecutionResult> {
    const res = await apiClient.post<PivotExecutionResult>(`${BASE_URL}/standard/${code}/pivot`, request, {
      timeout: 120000,
    })
    return res.data
  },

  async getPivotFieldValues(code: string, request: PivotFieldValuesRequest): Promise<string[]> {
    const res = await apiClient.post<string[]>(`${BASE_URL}/standard/${code}/pivot/field-values`, request)
    return res.data
  },

  async exportPivotExcel(code: string, request: PivotQueryRequest, fileName?: string): Promise<void> {
    const res = await apiClient.post(`${BASE_URL}/standard/${code}/pivot/export/excel`, request, {
      responseType: 'blob',
      timeout: 180000,
    })
    downloadBlob(res.data, fileName || `${code}_Pivot.xlsx`)
  },

  // 2c. 3-Stage Taxpayer Drill-Down Engine
  async getDrilldownDirectory(code: string, request: TaxpayerDirectoryQueryRequest): Promise<TaxpayerDirectoryResult> {
    const res = await apiClient.post<TaxpayerDirectoryResult>(`${BASE_URL}/standard/${code}/drilldown/directory`, request)
    return res.data
  },

  async getDrilldownSummary(code: string, request: TaxpayerSummaryQueryRequest): Promise<TaxpayerSummaryResult> {
    const res = await apiClient.post<TaxpayerSummaryResult>(`${BASE_URL}/standard/${code}/drilldown/summary`, request)
    return res.data
  },

  async getDrilldownDetails(code: string, request: TaxpayerDetailQueryRequest): Promise<TaxpayerDetailResult> {
    const res = await apiClient.post<TaxpayerDetailResult>(`${BASE_URL}/standard/${code}/drilldown/details`, request)
    return res.data
  },

  async exportDrilldownCsv(code: string, request: TaxpayerDrilldownExportRequest, fileName?: string): Promise<void> {
    const res = await apiClient.post(`${BASE_URL}/standard/${code}/drilldown/export/csv`, request, {
      responseType: 'blob',
      timeout: 180000,
    })
    downloadBlob(res.data, fileName || `${code}_${request.viewType}.csv`, 'text/csv;charset=utf-8;')
  },

  // 3. Dynamic Query Builder
  async getQueryMetadata(source: number): Promise<DynamicQueryMetadata> {
    const res = await apiClient.get<any>(`${BASE_URL}/builder/metadata/${source}`)
    const raw = res.data || {}
    const availableFields = Array.isArray(raw.availableFields)
      ? raw.availableFields.map((f: any) => ({
          key: f.key || f.fieldName,
          persianLabel: f.persianLabel || f.fieldName || f.key,
          category: f.category || raw.domainSourceTitle || 'فیلدهای گزارش',
          dataType: f.dataType || 'string',
          canFilter: f.canFilter ?? true,
          canGroup: f.canGroup ?? true,
          canAggregate: f.canAggregate ?? Boolean(f.hasAggregateSum),
        }))
      : []

    return {
      source: raw.source ?? raw.domainSource ?? source,
      sourcePersianName: raw.sourcePersianName ?? raw.domainSourceTitle ?? '',
      availableFields,
    }
  },

  async executeDynamicQuery(request: DynamicReportQueryRequest): Promise<DynamicReportResult> {
    const res = await apiClient.post<DynamicReportResult>(`${BASE_URL}/builder/query`, request)
    return res.data
  },

  async exportDynamicQueryExcel(request: DynamicReportQueryRequest, fileName?: string): Promise<void> {
    const res = await apiClient.post(`${BASE_URL}/builder/export/excel`, request, {
      responseType: 'blob',
      timeout: 180000, // 3 minutes timeout for heavy exports
    })
    downloadBlob(res.data, fileName || 'Dynamic_Query_Report.xlsx')
  },

  // 4. Saved Presets
  async getSavedPresets(reportDefinitionId?: string): Promise<SavedReportPreset[]> {
    const res = await apiClient.get<SavedReportPreset[]>(`${BASE_URL}/saved`, { params: { reportDefinitionId } })
    return res.data
  },

  async savePreset(data: {
    reportDefinitionId: string
    presetName: string
    filterCriteriaJson: string
    visibleColumnsJson?: string | null
    isSharedWithOffice?: boolean
    officeId?: string | null
  }): Promise<SavedReportPreset> {
    const res = await apiClient.post<SavedReportPreset>(`${BASE_URL}/saved`, data)
    return res.data
  },

  async updatePreset(
    id: string,
    data: {
      presetName: string
      filterCriteriaJson: string
      visibleColumnsJson?: string | null
      isSharedWithOffice?: boolean
      officeId?: string | null
    }
  ): Promise<void> {
    await apiClient.put(`${BASE_URL}/saved/${id}`, data)
  },

  async deletePreset(id: string): Promise<void> {
    await apiClient.delete(`${BASE_URL}/saved/${id}`)
  },
}

function downloadBlob(
  data: BlobPart,
  filename: string,
  mimeType = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
) {
  if (typeof window === 'undefined') return
  const url = window.URL.createObjectURL(new Blob([data], { type: mimeType }))
  const link = document.createElement('a')
  link.href = url
  link.setAttribute('download', filename)
  document.body.appendChild(link)
  link.click()
  link.parentNode?.removeChild(link)
  window.URL.revokeObjectURL(url)
}
