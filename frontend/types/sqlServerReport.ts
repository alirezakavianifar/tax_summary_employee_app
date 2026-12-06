import { CustomDatasetColumn } from './customDataset'
import type { ReportViewSettings } from './reporting'

export type SqlAuthType = 'SqlAuth' | 'WindowsAuth'
export type SqlQueryMode = 'TableOrView' | 'CustomSelect'

export interface BaseFilterCondition {
  fieldName: string
  operator:
    | 'equals'
    | 'notequals'
    | 'greaterthan'
    | 'lessthan'
    | 'greaterorequal'
    | 'lessorequal'
    | 'contains'
    | 'startswith'
    | 'isnull'
    | 'isnotnull'
  value: string
  secondValue?: string
}

export interface ExternalSqlConnection {
  id: string
  name: string
  serverAddress: string
  port?: number | null
  databaseName: string
  authType: SqlAuthType
  username?: string | null
  hasPassword: boolean
  encryptConnection: boolean
  trustServerCertificate: boolean
  connectionTimeoutSeconds: number
  isActive: boolean
  lastTestedAt?: string | null
  lastTestSuccess?: boolean | null
  createdAt: string
  updatedAt?: string | null
}

export interface SaveSqlConnectionRequest {
  name: string
  serverAddress: string
  port?: number | null
  databaseName: string
  authType: SqlAuthType
  username?: string
  password?: string
  encryptConnection: boolean
  trustServerCertificate: boolean
  connectionTimeoutSeconds: number
}

export interface TestSqlConnectionRequest {
  connectionId?: string
  serverAddress?: string
  port?: number | null
  databaseName?: string
  authType: SqlAuthType
  username?: string
  password?: string
  encryptConnection: boolean
  trustServerCertificate: boolean
  connectionTimeoutSeconds: number
}

export interface TestSqlConnectionResult {
  success: boolean
  message: string
  serverVersion?: string | null
  latencyMs: number
}

export interface SqlDatabaseObject {
  schemaName: string
  objectName: string
  fullName: string
  objectType: 'TABLE' | 'VIEW'
  estimatedRowCount?: number | null
}

export interface SqlTableInspectionRequest {
  connectionId: string
  queryMode?: SqlQueryMode
  schemaName: string
  objectName: string
  customSqlQuery?: string
  sampleRowsCount?: number
}

export interface SqlTableInspectionResult {
  connectionId: string
  connectionName: string
  queryMode: SqlQueryMode
  schemaName: string
  objectName: string
  objectType: 'TABLE' | 'VIEW' | 'QUERY'
  customSqlQuery?: string | null
  totalEstimatedRows: number
  suggestedReportCode: string
  suggestedReportTitle: string
  primaryKeyColumns?: string[]
  canConfigureRowEditing?: boolean
  columns: CustomDatasetColumn[]
  sampleRows: Record<string, any>[]
}

export interface CreateSqlServerReportRequest {
  connectionId: string
  queryMode?: SqlQueryMode
  schemaName: string
  objectName: string
  objectType: 'TABLE' | 'VIEW' | 'QUERY'
  customSqlQuery?: string
  baseFilters?: BaseFilterCondition[]
  officeScopeColumnName?: string | null
  reportCode: string
  title: string
  description?: string
  domainSource: number
  columns: CustomDatasetColumn[]
  quickFilterColumns: string[]
  defaultSortField?: string
  defaultSortDescending: boolean
  requiredRole?: string
  validityDays?: number | null
  expiresAt?: string | null
  viewSettings?: ReportViewSettings | null
  rowEditPolicy?: SqlRowEditPolicy | null
}

export interface SqlRowEditPolicy {
  enabled: boolean
  allowUpdate: boolean
  allowInsert: boolean
  allowDelete: boolean
  primaryKeyColumns: string[]
  allowedRoles: string[]
  allowedUserIds: string[]
}

export interface SqlRowEditCapabilities {
  isSupported: boolean
  enabled: boolean
  canUpdate: boolean
  canInsert: boolean
  canDelete: boolean
  primaryKeyFields: string[]
  disabledReason?: string | null
}

export interface UpdateSqlRowRequest {
  keyValues: Record<string, any>
  changes: Record<string, any>
}

export interface InsertSqlRowRequest {
  values: Record<string, any>
}

export interface DeleteSqlRowRequest {
  keyValues: Record<string, any>
}

export interface SqlRowMutationResult {
  success: boolean
  message: string
  row?: Record<string, any> | null
  affectedRows: number
}

export interface SqlServerReportSourceConfig {
  connectionId: string
  connectionName: string
  queryMode?: SqlQueryMode
  schemaName: string
  objectName: string
  objectType: 'TABLE' | 'VIEW' | 'QUERY'
  customSqlQuery?: string | null
  baseFilters?: BaseFilterCondition[]
  officeScopeColumnName?: string | null
  commandTimeoutSeconds: number
  rowEditPolicy?: SqlRowEditPolicy | null
}

export interface QuickFilterOption {
  fieldName: string
  persianLabel: string
  values: string[]
}

export interface SqlSchemaSyncResult {
  addedCount: number
  removedCount: number
  addedColumns: string[]
  removedColumns: string[]
  columns: CustomDatasetColumn[]
}

export interface SqlServerReportSummaryRequest {
  groupByField?: string
  filterParameters?: Record<string, any>
}

export interface SqlNumericSummaryMetric {
  fieldName: string
  persianLabel: string
  dataType: string
  sum: number
  average: number
  min: number
  max: number
}

export interface SqlGroupBreakdownItem {
  groupValue: string
  rowCount: number
  percentage: number
  primaryMetricSum?: number | null
}

export interface SqlServerReportSummaryResult {
  totalRowCount: number
  kpiMetrics: SqlNumericSummaryMetric[]
  groupByField?: string | null
  groupByPersianLabel?: string | null
  primaryMetricLabel?: string | null
  groups: SqlGroupBreakdownItem[]
}
