import { apiClient } from './client'
import type {
  ExternalSqlConnection,
  SaveSqlConnectionRequest,
  TestSqlConnectionRequest,
  TestSqlConnectionResult,
  SqlDatabaseObject,
  SqlTableInspectionRequest,
  SqlTableInspectionResult,
  CreateSqlServerReportRequest,
  QuickFilterOption,
  SqlSchemaSyncResult,
  SqlServerReportSummaryRequest,
  SqlServerReportSummaryResult,
  SqlRowEditCapabilities,
  UpdateSqlRowRequest,
  InsertSqlRowRequest,
  DeleteSqlRowRequest,
  SqlRowMutationResult,
} from '@/types/sqlServerReport'
import type { ReportDefinition } from '@/types/reporting'

const BASE_URL = '/reporting/sql-server'

export const sqlServerReportApi = {
  async getConnections(): Promise<ExternalSqlConnection[]> {
    const res = await apiClient.get<ExternalSqlConnection[]>(`${BASE_URL}/connections`)
    return res.data
  },

  async createConnection(request: SaveSqlConnectionRequest): Promise<ExternalSqlConnection> {
    const res = await apiClient.post<ExternalSqlConnection>(`${BASE_URL}/connections`, request)
    return res.data
  },

  async updateConnection(id: string, request: SaveSqlConnectionRequest): Promise<ExternalSqlConnection> {
    const res = await apiClient.put<ExternalSqlConnection>(`${BASE_URL}/connections/${id}`, request)
    return res.data
  },

  async deleteConnection(id: string): Promise<{ message: string }> {
    const res = await apiClient.delete<{ message: string }>(`${BASE_URL}/connections/${id}`)
    return res.data
  },

  async testConnection(request: TestSqlConnectionRequest): Promise<TestSqlConnectionResult> {
    const res = await apiClient.post<TestSqlConnectionResult>(`${BASE_URL}/connections/test`, request)
    return res.data
  },

  async listObjects(connectionId: string): Promise<SqlDatabaseObject[]> {
    const res = await apiClient.get<SqlDatabaseObject[]>(`${BASE_URL}/connections/${connectionId}/objects`)
    return res.data
  },

  async inspectObject(request: SqlTableInspectionRequest): Promise<SqlTableInspectionResult> {
    const res = await apiClient.post<SqlTableInspectionResult>(`${BASE_URL}/inspect`, request)
    return res.data
  },

  async createReport(request: CreateSqlServerReportRequest): Promise<ReportDefinition> {
    const res = await apiClient.post<ReportDefinition>(`${BASE_URL}/create`, request)
    return res.data
  },

  async getQuickFilterOptions(reportCode: string): Promise<QuickFilterOption[]> {
    const res = await apiClient.get<QuickFilterOption[]>(`${BASE_URL}/${reportCode}/filter-options`)
    return res.data
  },

  async syncSchema(reportCode: string): Promise<SqlSchemaSyncResult> {
    const res = await apiClient.post<SqlSchemaSyncResult>(`${BASE_URL}/${reportCode}/sync-schema`)
    return res.data
  },

  async getSummary(
    reportCode: string,
    request: SqlServerReportSummaryRequest
  ): Promise<SqlServerReportSummaryResult> {
    const res = await apiClient.post<SqlServerReportSummaryResult>(`${BASE_URL}/${reportCode}/summary`, request)
    return res.data
  },

  async getRowEditCapabilities(reportCode: string): Promise<SqlRowEditCapabilities> {
    const res = await apiClient.get<SqlRowEditCapabilities>(`${BASE_URL}/${reportCode}/edit-capabilities`)
    return res.data
  },

  async updateRow(reportCode: string, request: UpdateSqlRowRequest): Promise<SqlRowMutationResult> {
    const res = await apiClient.put<SqlRowMutationResult>(`${BASE_URL}/${reportCode}/rows`, request)
    return res.data
  },

  async insertRow(reportCode: string, request: InsertSqlRowRequest): Promise<SqlRowMutationResult> {
    const res = await apiClient.post<SqlRowMutationResult>(`${BASE_URL}/${reportCode}/rows`, request)
    return res.data
  },

  async deleteRow(reportCode: string, request: DeleteSqlRowRequest): Promise<SqlRowMutationResult> {
    const res = await apiClient.post<SqlRowMutationResult>(`${BASE_URL}/${reportCode}/rows/delete`, request)
    return res.data
  },
}
