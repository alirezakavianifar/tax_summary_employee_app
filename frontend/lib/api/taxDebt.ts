import { apiClient } from './client'
import type {
  BatchImportResult,
  DuplicateStrategy,
  ExecuteSqlSyncFromExcelPayload,
  ExecuteSqlSyncFromExcelResult,
  SaveTaxSqlStatementSourcePayload,
  SqlStatementImportPayload,
  SqlStatementInspectionResponse,
  SqlSyncFromExcelPreview,
  SqlTaxStatementDirectoryResult,
  TaxSqlStatementSource,
  TaxStatementDossierDetail,
  TaxStatementDossierSummary,
  TaxStatementExportPayload,
  UpdateTaxStatementIdentityPayload,
} from '@/types/taxDebt'
import type { ExternalSqlConnection, SqlDatabaseObject } from '@/types/sqlServerReport'

const BASE_URL = '/tax-debt'

function downloadBlob(data: BlobPart, filename: string) {
  if (typeof window === 'undefined') return
  const url = window.URL.createObjectURL(
    new Blob([data], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' })
  )
  const link = document.createElement('a')
  link.href = url
  link.setAttribute('download', filename)
  document.body.appendChild(link)
  link.click()
  link.parentNode?.removeChild(link)
  window.URL.revokeObjectURL(url)
}

export const taxDebtApi = {
  async getDossiers(search?: string): Promise<TaxStatementDossierSummary[]> {
    const res = await apiClient.get<TaxStatementDossierSummary[]>(`${BASE_URL}/dossiers`, {
      params: search ? { search } : undefined,
    })
    return res.data
  },

  async getDossierById(id: string): Promise<TaxStatementDossierDetail> {
    const res = await apiClient.get<TaxStatementDossierDetail>(`${BASE_URL}/dossiers/${id}`)
    return res.data
  },

  async importFile(file: File, saveDossier = true): Promise<TaxStatementDossierDetail> {
    const formData = new FormData()
    formData.append('file', file)
    const res = await apiClient.post<TaxStatementDossierDetail>(`${BASE_URL}/import/file`, formData, {
      params: { saveDossier },
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 120000,
    })
    return res.data
  },

  async importMultipleFiles(
    files: File[],
    options?: {
      saveDossier?: boolean
      splitByTaxpayer?: boolean
      duplicateStrategy?: DuplicateStrategy
    }
  ): Promise<BatchImportResult> {
    const formData = new FormData()
    for (const file of files) {
      formData.append('files', file)
    }
    const res = await apiClient.post<BatchImportResult>(`${BASE_URL}/import/files`, formData, {
      params: {
        saveDossier: options?.saveDossier ?? true,
        splitByTaxpayer: options?.splitByTaxpayer ?? true,
        duplicateStrategy: options?.duplicateStrategy ?? 'ReplaceByNationalId',
      },
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 180000,
    })
    return res.data
  },

  async getSqlConnections(): Promise<ExternalSqlConnection[]> {
    const res = await apiClient.get<ExternalSqlConnection[]>(`${BASE_URL}/sql/connections`)
    return res.data
  },

  async listSqlObjects(connectionId: string): Promise<SqlDatabaseObject[]> {
    const res = await apiClient.get<SqlDatabaseObject[]>(`${BASE_URL}/sql/connections/${connectionId}/objects`)
    return res.data
  },

  async inspectSqlSource(payload: {
    connectionId: string
    queryMode: 'TableOrView' | 'CustomSelect'
    schemaName: string
    objectName: string
    customSqlQuery?: string | null
  }): Promise<SqlStatementInspectionResponse> {
    const res = await apiClient.post<SqlStatementInspectionResponse>(`${BASE_URL}/sql/inspect`, payload, {
      timeout: 60000,
    })
    return res.data
  },

  async importFromSql(payload: SqlStatementImportPayload): Promise<TaxStatementDossierDetail> {
    const res = await apiClient.post<TaxStatementDossierDetail>(`${BASE_URL}/import/sql`, payload, {
      timeout: 120000,
    })
    return res.data
  },

  async importFromSqlBatch(payload: SqlStatementImportPayload): Promise<BatchImportResult> {
    const res = await apiClient.post<BatchImportResult>(`${BASE_URL}/import/sql-batch`, payload, {
      timeout: 180000,
    })
    return res.data
  },

  async getSqlSources(): Promise<TaxSqlStatementSource[]> {
    const res = await apiClient.get<TaxSqlStatementSource[]>(`${BASE_URL}/sql/sources`)
    return res.data
  },

  async saveSqlSource(payload: SaveTaxSqlStatementSourcePayload): Promise<TaxSqlStatementSource> {
    const res = await apiClient.post<TaxSqlStatementSource>(`${BASE_URL}/sql/sources`, payload)
    return res.data
  },

  async deleteSqlSource(id: string): Promise<void> {
    await apiClient.delete(`${BASE_URL}/sql/sources/${id}`)
  },

  async querySqlDirectory(payload: {
    sqlSourceId?: string | null
    connectionId?: string | null
    queryMode?: 'TableOrView' | 'CustomSelect'
    schemaName?: string
    objectName?: string
    customSqlQuery?: string | null
    columnMapping?: Record<string, string> | null
    search?: string
    pageNumber?: number
    pageSize?: number
  }): Promise<SqlTaxStatementDirectoryResult> {
    const res = await apiClient.post<SqlTaxStatementDirectoryResult>(`${BASE_URL}/sql/directory`, payload, {
      timeout: 60000,
    })
    return res.data
  },

  async loadTaxpayerLiveFromSql(payload: {
    sqlSourceId?: string | null
    connectionId?: string | null
    queryMode?: 'TableOrView' | 'CustomSelect'
    schemaName?: string
    objectName?: string
    customSqlQuery?: string | null
    columnMapping?: Record<string, string> | null
    nationalId: string
    taxpayerName?: string | null
    taxSource?: string | null
    saveDossier?: boolean
    duplicateStrategy?: DuplicateStrategy
  }): Promise<TaxStatementDossierDetail> {
    const res = await apiClient.post<TaxStatementDossierDetail>(`${BASE_URL}/sql/live-load`, payload, {
      timeout: 120000,
    })
    return res.data
  },

  async previewSqlSyncFromExcel(
    sqlSourceId: string,
    file: File,
    scopeMode: 'NationalIdOnly' | 'NationalIdAndTaxSource' = 'NationalIdOnly'
  ): Promise<SqlSyncFromExcelPreview> {
    const formData = new FormData()
    formData.append('sqlSourceId', sqlSourceId)
    formData.append('file', file)
    formData.append('scopeMode', scopeMode)
    const res = await apiClient.post<SqlSyncFromExcelPreview>(`${BASE_URL}/sql/sync-from-excel/preview`, formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 120000,
    })
    return res.data
  },

  async executeSqlSyncFromExcel(
    payload: ExecuteSqlSyncFromExcelPayload
  ): Promise<ExecuteSqlSyncFromExcelResult> {
    const res = await apiClient.post<ExecuteSqlSyncFromExcelResult>(
      `${BASE_URL}/sql/sync-from-excel/execute`,
      payload,
      { timeout: 180000 }
    )
    return res.data
  },

  async refreshFromSql(dossierId: string): Promise<TaxStatementDossierDetail> {
    const res = await apiClient.post<TaxStatementDossierDetail>(
      `${BASE_URL}/dossiers/${dossierId}/refresh-sql`,
      null,
      { timeout: 120000 }
    )
    return res.data
  },

  async updateIdentity(
    dossierId: string,
    payload: UpdateTaxStatementIdentityPayload
  ): Promise<TaxStatementDossierSummary> {
    const res = await apiClient.patch<TaxStatementDossierSummary>(
      `${BASE_URL}/dossiers/${dossierId}/identity`,
      payload
    )
    return res.data
  },

  async deleteDossier(dossierId: string): Promise<void> {
    await apiClient.delete(`${BASE_URL}/dossiers/${dossierId}`)
  },

  async deleteDossiersBatch(ids: string[]): Promise<{ deletedCount: number; message: string }> {
    const res = await apiClient.post<{ deletedCount: number; message: string }>(
      `${BASE_URL}/dossiers/batch-delete`,
      { ids }
    )
    return res.data
  },

  async exportExcel(payload: TaxStatementExportPayload, fallbackFileName = 'tax-statement.xlsx'): Promise<void> {
    const res = await apiClient.post(`${BASE_URL}/export/excel`, payload, {
      responseType: 'blob',
      timeout: 120000,
    })
    const disposition = res.headers?.['content-disposition'] as string | undefined
    let fileName = fallbackFileName
    if (disposition) {
      const utf8Match = disposition.match(/filename\*=UTF-8''([^;]+)/i)
      const plainMatch = disposition.match(/filename="?([^";]+)"?/i)
      if (utf8Match?.[1]) fileName = decodeURIComponent(utf8Match[1])
      else if (plainMatch?.[1]) fileName = plainMatch[1]
    }
    downloadBlob(res.data, fileName)
  },
}
