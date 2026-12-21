export type TaxStatementSourceType = 1 | 2 | 3 | 4 // 1=Excel, 2=Csv, 3=Pdf, 4=SqlServer

export interface TaxStatementEntry {
  id?: string
  rowOrder: number
  debtType: string
  txnType: string
  year: string
  period: string
  desc: string
  entity: string
  txnId: string
  valueDate: string
  applyDate: string
  settleMark: string
  settleDate: string
  dir: 'debit' | 'credit' | string
  amount: number
  debit: number
  credit: number
  rowNationalId?: string | null
  rowTaxpayerName?: string | null
  rowTaxSource?: string | null
}

export interface TaxStatementDossierSummary {
  id: string
  title: string
  taxpayerName: string
  nationalId?: string | null
  economicCode?: string | null
  taxSource?: string | null
  taxOffice?: string | null
  yearsSpan?: string | null
  sourceType: TaxStatementSourceType
  sourceTypeLabel: string
  sourceFileName?: string | null
  sqlConnectionId?: string | null
  totalRowCount: number
  totalDebit: number
  totalCredit: number
  netBalance: number
  calculatedPenaltyTotal: number
  createdAt: string
  updatedAt?: string | null
}

export interface TaxStatementDossierDetail extends TaxStatementDossierSummary {
  sqlSourceConfigJson?: string | null
  warnings: string[]
  entries: TaxStatementEntry[]
}

export interface UpdateTaxStatementIdentityPayload {
  taxpayerName: string
  nationalId?: string | null
  economicCode?: string | null
  taxSource?: string | null
  taxOffice?: string | null
}

export interface SqlStatementInspectionResponse {
  connectionId: string
  connectionName: string
  queryMode: 'TableOrView' | 'CustomSelect'
  schemaName: string
  objectName: string
  totalEstimatedRows: number
  availableColumns: string[]
  suggestedMapping: Record<string, string>
  sampleRows: Record<string, any>[]
}

export interface SqlStatementImportPayload {
  connectionId: string
  queryMode: 'TableOrView' | 'CustomSelect'
  schemaName: string
  objectName: string
  customSqlQuery?: string | null
  columnMapping: Record<string, string>
  filterColumn?: string | null
  filterValue?: string | null
  maxRows: number
  saveDossier: boolean
  splitByTaxpayer?: boolean
  duplicateStrategy?: DuplicateStrategy
  selectedNationalIds?: string[] | null
  taxpayerName?: string | null
  nationalId?: string | null
  taxSource?: string | null
}

export type DuplicateStrategy = 'ReplaceByNationalId' | 'AppendByNationalId' | 'CreateNew'

export interface BatchImportItemOutcome {
  sourceName: string
  taxpayerName: string
  nationalId?: string | null
  taxSource?: string | null
  success: boolean
  action: 'Created' | 'Replaced' | 'Appended' | 'Preview' | 'Failed' | string
  rowCount: number
  error?: string | null
  dossier?: TaxStatementDossierSummary | null
}

export interface BatchImportResult {
  totalItemsProcessed: number
  dossiersCreated: number
  dossiersUpdated: number
  failedCount: number
  totalRowsFetched?: number
  isTruncated?: boolean
  truncationWarning?: string | null
  outcomes: BatchImportItemOutcome[]
  primaryDossier?: TaxStatementDossierDetail | null
}

export interface SaveTaxSqlStatementSourcePayload {
  title: string
  connectionId: string
  queryMode: 'TableOrView' | 'CustomSelect'
  schemaName: string
  objectName: string
  customSqlQuery?: string | null
  columnMapping: Record<string, string>
}

export interface TaxSqlStatementSource extends SaveTaxSqlStatementSourcePayload {
  id: string
  createdAt: string
  updatedAt?: string | null
}

export interface SqlTaxStatementDirectoryItem {
  nationalId: string
  taxpayerName: string
  taxSource?: string | null
  rowCount: number
  totalDebit: number
  totalCredit: number
  netBalance: number
}

export interface SqlTaxStatementDirectoryResult {
  totalTaxpayers: number
  pageNumber: number
  pageSize: number
  totalPages: number
  items: SqlTaxStatementDirectoryItem[]
}

export interface SqlSyncFromExcelPreviewItem {
  nationalId: string
  taxpayerName: string
  taxSource?: string | null
  existingSqlRowCount: number
  existingSqlDebit: number
  existingSqlCredit: number
  incomingExcelRowCount: number
  incomingExcelDebit: number
  incomingExcelCredit: number
}

export interface SqlSyncFromExcelPreview {
  sqlSourceId: string
  sqlSourceTitle: string
  targetTable: string
  scopeMode: 'NationalIdOnly' | 'NationalIdAndTaxSource' | string
  totalExcelRows: number
  unaffectedSqlNationalIdsCount: number
  unaffectedSqlRowCount: number
  writableColumns: string[]
  warnings: string[]
  items: SqlSyncFromExcelPreviewItem[]
  parsedEntries: TaxStatementEntry[]
}

export interface ExecuteSqlSyncFromExcelPayload {
  sqlSourceId: string
  scopeMode: 'NationalIdOnly' | 'NationalIdAndTaxSource' | string
  confirmedNationalIds: string[]
  entries: TaxStatementEntry[]
  alsoUpdateLocalDossiers: boolean
}

export interface ExecuteSqlSyncFromExcelResult {
  success: boolean
  message: string
  affectedNationalIdsCount: number
  deletedSqlRows: number
  insertedSqlRows: number
  localDossiersUpdated: number
}

export type TaxDebtGroupByOption =
  | 'debtType'
  | 'debtType+txnType'
  | 'year+debtType'
  | 'txnType'
  | 'desc'
  | 'period'

export type TaxDebtSortByOption =
  | 'customOrder'
  | 'netDesc'
  | 'netAsc'
  | 'debitDesc'
  | 'creditDesc'
  | 'name'

export interface TaxDebtGroupSummary {
  key: string
  displayName: string
  count: number
  debit: number
  credit: number
  creditOffset: number
  creditPayment: number
  net: number
  lastPaymentDate: string
  items: TaxStatementEntry[]
}

export interface TaxDebtYearSummary {
  year: string
  count: number
  debit: number
  offset: number
  payment: number
  net: number
}

export interface TaxDebtPenaltyMonth {
  index: number
  from: string
  to: string
  days: number
  penalty: number
}

export interface TaxDebtPenaltyGroup {
  year: string
  period: string
  debtType: string
  baseAmount: number
  startDate: string
  endDate: string
  endDateIsToday: boolean
  delayDays: number
  delayMonths: number
  remainingDays: number
  rate: number
  rateLabel: string
  penalty: number
  monthlyRows: TaxDebtPenaltyMonth[]
}

export interface TaxStatementExportPayload {
  dossierId?: string | null
  groupBy: string
  yearFilter?: string | null
  search?: string | null
  sortBy: string
  selectedGroupKeys: string[]
  exportScope: 'full' | 'penalty' | 'allrows'
  identity?: UpdateTaxStatementIdentityPayload | null
  yearsSpan?: string | null
  entries?: TaxStatementEntry[] | null
}
