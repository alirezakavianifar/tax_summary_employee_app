import type { BaseFilterCondition, SqlRowEditPolicy, SqlServerReportSourceConfig } from './sqlServerReport'
import type { ReportViewSettings } from './reporting'

export type CustomDatasetDataType = 'string' | 'currency' | 'number' | 'id' | 'year' | 'badge' | 'date'

export interface CustomDatasetColumn {
  fieldName: string
  originalHeader: string
  persianLabel: string
  dataType: CustomDatasetDataType
  isVisible: boolean
  isSortable: boolean
  hasAggregateSum: boolean
  aggregate?: 'Sum' | 'Average' | 'Count' | null
  alignment: 'right' | 'center' | 'left'
  displayOrder: number
  sampleValues: string[]
  isPrimaryKey?: boolean
  isIdentity?: boolean
  isComputed?: boolean
  isNullable?: boolean
  isEditable?: boolean
  sqlDataType?: string | null
  maxLength?: number | null
}

export interface ExcelInspectionResult {
  fileName: string
  fileSizeBytes: number
  sheetNames: string[]
  selectedSheet: string
  totalEstimatedRows: number
  suggestedReportCode: string
  suggestedReportTitle: string
  columns: CustomDatasetColumn[]
  sampleRows: Record<string, any>[]
}

export interface CreateCustomDatasetRequest {
  reportCode: string
  title: string
  description?: string
  domainSource: number
  sheetName?: string
  headerRowIndex?: number
  columns: CustomDatasetColumn[]
  quickFilterColumns: string[]
  defaultSortField?: string
  defaultSortDescending: boolean
  requiredRole?: string
  validityDays?: number | null
  expiresAt?: string | null
  viewSettings?: ReportViewSettings | null
}

export interface TweakCustomReportRequest {
  title: string
  description?: string
  domainSource?: number
  requiredRole?: string
  validityDays?: number | null
  expiresAt?: string | null
  defaultSortField?: string
  defaultSortDescending: boolean
  quickFilterColumns: string[]
  columns: CustomDatasetColumn[]
  baseFilters?: BaseFilterCondition[]
  officeScopeColumnName?: string | null
  customSqlQuery?: string | null
  viewSettings?: ReportViewSettings | null
  rowEditPolicy?: SqlRowEditPolicy | null
}

export interface CustomDatasetConfig {
  title?: string
  description?: string
  sourceType?: 'Excel' | 'SqlServer'
  sqlSource?: SqlServerReportSourceConfig | null
  datasetTableName: string
  originalFileName: string
  uploadedSheetName: string
  totalRowCount: number
  domainSource?: number
  requiredRole?: string | null
  expiresAt?: string | null
  isExpired?: boolean
  defaultSortField?: string
  defaultSortDescending: boolean
  quickFilterColumns: string[]
  columns: CustomDatasetColumn[]
  viewSettings?: ReportViewSettings | null
}
