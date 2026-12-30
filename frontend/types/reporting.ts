export type ReportDomainSource = 1 | 2 | 3 | 4 | 5 | 6 // 1: HR, 2: Payroll, 3: Refunds, 4: CrossSystem, 5: TaxAudit, 6: CustomDatasets
export type ReportCategory = 1 | 2 | 3 | 4     // 1: KPI, 2: Operational, 3: Financial, 4: Audit
export type ReportType = 1 | 2 | 3             // 1: Tabular, 2: Pivot, 3: SummaryKpi

export const DOMAIN_SOURCE_NAMES_FA: Record<number, string> = {
  1: 'ارزیابی و منابع انسانی',
  2: 'حقوق، اضافه کار و رفاهی',
  3: 'استرداد مالیات مواد ۲۴۲ و ۲۴۳',
  4: 'تلفیقی و فرابخشی',
  5: 'رسیدگی سنیم',
  6: 'گزارش‌های سفارشی و پویا',
}

export const CATEGORY_NAMES_FA: Record<number, string> = {
  1: 'شاخص‌های کلیدی (KPI)',
  2: 'عملیاتی و کارتابل‌ها',
  3: 'مالی و بودجه',
  4: 'نظارت، تطبیق و ممیزی',
}

export interface ExecutiveDashboard {
  kpiMetrics: ExecutiveKpiMetrics
  monthlyTrends: MonthlyTrendPoint[]
  topDepartmentBudgets: TopDepartmentBudget[]
  taxSourceRefundDistribution: TaxSourceDistribution[]
  recentAuditActivities: RecentAuditActivity[]
  provincialOperations?: ProvincialOperationsSummary
  combinedKpi?: ReportExecutiveKpi
}

export interface ProvincialOperationsSummary {
  totalAuditCases: number
  totalAssessedTaxAmount: number
  totalTaxAssessmentGapAmount: number
  totalFinalTaxAmount: number
  totalDecrees: number
  totalDisputedBaseAmount: number
  totalDisputedPrincipalAmount: number
  decreeCompletionRate: number
  decreeApprovalRate: number
  auditReportCode: string
  decreeReportCode: string
}

export interface ExecutiveKpiMetrics {
  totalEmployeesActive: number
  totalEvaluationsRecorded: number
  totalEvasionIdentifiedAmount: number
  currentMonthApprovedBudget: number
  currentMonthActualSpent: number
  budgetUtilizationPercentage: number
  totalOvertimeHoursRecorded: number
  laborCapViolationsCount: number
  activeRefundCasesCount: number
  totalRefundClaimedAmount: number
  totalRefundApprovedAmount: number
  totalDelayInterestPaid: number
  averageProcessingDays: number
}

export interface MonthlyTrendPoint {
  monthNameShamsi: string
  overtimeAmount: number
  welfareAmount: number
  refundAmount: number
}

export interface TopDepartmentBudget {
  departmentName: string
  allocatedBudget: number
  consumedAmount: number
  variance: number
  hasViolation: boolean
  employeeCount: number
  averageOvertimePerCapita: number
}

export interface TaxSourceDistribution {
  taxSourceCode: string
  taxSourcePersianTitle: string
  caseCount: number
  totalApprovedRefundAmount: number
  totalDelayInterestAmount: number
}

export interface RecentAuditActivity {
  action: string
  username: string
  description: string
  timestamp: string
  shamsiTimestamp: string
}

export type ReportActorMode = 'auto' | 'auditor' | 'decree' | 'office' | 'none'
export type ReportActorType = 'auditor' | 'decree' | 'office' | 'supervisor'
export type ReportVisualTheme = 'auto' | 'blue' | 'emerald' | 'purple' | 'amber' | 'rose' | 'cyan' | 'indigo' | 'slate'
export type ReportCardStyle = 'classic' | 'top-banner' | 'glass' | 'elevated' | 'left-accent'
export type ReportHoverEffect = 'none' | 'subtle-lift' | 'shimmer' | 'glow' | 'pulse-ring'
export type ReportTableDensity = 'compact' | 'normal' | 'comfortable'
export type ReportRowHighlightMode = 'zebra' | 'clean' | 'spotlight'

export interface ReportVisualSettings {
  colorTheme?: ReportVisualTheme | null
  cardStyle?: ReportCardStyle | null
  hoverEffect?: ReportHoverEffect | null
  iconName?: string | null
  showLiveBeacon?: boolean | null
  tableDensity?: ReportTableDensity | null
  showDataBars?: boolean | null
  semanticBadges?: boolean | null
  rowHighlightMode?: ReportRowHighlightMode | null
  tableHeaderBg?: string | null
  tableHeaderText?: string | null
}

export interface TaxpayerDrilldownConfig {
  tinField?: string | null
  taxpayerNameField?: string | null
  officeField?: string | null
  taxSourceField?: string | null
  fiscalYearField?: string | null
  periodField?: string | null
  statusField?: string | null
  principalBalanceField?: string | null
  totalBalanceField?: string | null
  groupALabel: string
  groupBLabel: string
  groupAStatusKeywords: string[]
  summaryColumns: string[]
  groupAColumns: string[]
  groupBColumns: string[]
}

export interface ReportSrsMetricsConfig {
  enabled: boolean
  enabledIndicators: string[]
  enabledCategories: string[]
  customWeightsMatrix?: Record<string, Record<string, number>> | null
  growthThresholdLegalEntity?: number | null
  growthThresholdIndividual?: number | null
  adjustmentThreshold?: number | null
  dailyDelayPenalty?: number | null
}

export interface ReportViewSettings {
  showPivotTab?: boolean | null
  showPerformanceTab?: boolean | null
  showExecutiveKpiTab?: boolean | null
  showSqlSummaryTab?: boolean | null
  showTaxpayerDrilldownTab?: boolean | null
  taxpayerDrilldownConfig?: TaxpayerDrilldownConfig | null
  actorMode: ReportActorMode
  visualSettings?: ReportVisualSettings | null
  srsMetricsConfig?: ReportSrsMetricsConfig | null
  customLabels?: Record<string, string> | null
  updateDateField?: string | null
}

export interface UpdateReportMetadataRequest {
  title?: string
  description?: string
}

export interface ResolvedReportCapabilities {
  showPivotTab: boolean
  showPerformanceTab: boolean
  showExecutiveKpiTab: boolean
  showSqlSummaryTab: boolean
  showTaxpayerDrilldownTab: boolean
  hasSupervisorData?: boolean
  hasOfficeData?: boolean
  actorType?: ReportActorType | null
}

export interface ReportDefinition {
  id: string
  code: string
  title: string
  description: string
  domainSource: ReportDomainSource
  category: ReportCategory
  type: ReportType
  isSystemReport: boolean
  sourceKind?: 'System' | 'Excel' | 'SqlServer'
  isActive: boolean
  requiredRole?: string | null
  createdAt: string
  updatedAt?: string | null
  isUnseen?: boolean
  unseenStatus?: 'new' | 'updated' | null
  lastViewedAt?: string | null
  isPinned: boolean
  pinnedAt?: string | null
  displayOrder?: number | null
  expiresAt?: string | null
  isExpired?: boolean
  columns: ReportColumnMetadata[]
  defaultPivotConfig?: PivotQueryRequest | null
  viewSettings?: ReportViewSettings | null
  resolvedCapabilities?: ResolvedReportCapabilities
  freshness?: ReportFreshnessStatus | null
}

export interface ReportColumnMetadata {
  fieldName: string
  persianLabel: string
  dataType: 'string' | 'number' | 'currency' | 'date' | 'badge' | 'year' | 'id' | 'code'
  isVisible: boolean
  isSortable: boolean
  hasAggregateSum: boolean
  alignment: 'right' | 'center' | 'left'
  isPrimaryKey?: boolean
  isIdentity?: boolean
  isComputed?: boolean
  isNullable?: boolean
  isEditable?: boolean
  sqlDataType?: string | null
  maxLength?: number | null
}

export interface ReportFilterParameters {
  shamsiDateFrom?: string
  shamsiDateTo?: string
  officeId?: string
  department?: string
  payrollCycleId?: string
  caseStatus?: string
  taxSourceCode?: string
  fiscalYear?: number
  searchTerm?: string
  auditorName?: string
  pageNumber: number
  pageSize: number
  sortBy?: string
  sortDescending?: boolean
  columnFilters?: Record<string, string>
  pivotFilters?: PivotFilterCondition[]
}

export interface ReportExecutionResult {
  reportCode: string
  reportTitle: string
  executedAt: string
  columns: ReportColumnMetadata[]
  rows: Record<string, any>[]
  summaryAggregates: Record<string, any>
  totalRowCount: number
  pageNumber: number
  pageSize: number
  queryDurationMs?: number
  totalPages: number
}

export interface DynamicReportQueryRequest {
  domainSource: ReportDomainSource
  selectedFields: string[]
  filters: DynamicFilterCondition[]
  groupByField?: string | null
  sortField?: string | null
  sortDescending?: boolean
  pageNumber: number
  pageSize: number
}

export interface DynamicFilterCondition {
  fieldName: string
  operator: 'equals' | 'notequals' | 'greaterthan' | 'lessthan' | 'contains'
  value: string
  secondValue?: string
}

export interface DynamicReportResult {
  columns: ReportColumnMetadata[]
  rows: Record<string, any>[]
  globalAggregates: Record<string, any>
  totalRows: number
}

export interface QueryableField {
  key: string
  persianLabel: string
  category: string
  dataType: string
  canFilter: boolean
  canGroup: boolean
  canAggregate: boolean
}

export interface DynamicQueryMetadata {
  source: ReportDomainSource
  sourcePersianName: string
  availableFields: QueryableField[]
}

export interface SavedReportPreset {
  id: string
  reportDefinitionId: string
  reportCode: string
  presetName: string
  filterCriteriaJson: string
  visibleColumnsJson?: string | null
  isSharedWithOffice: boolean
  officeId?: string | null
  createdAt: string
}

export interface ReportExecutiveKpi {
  reportCode: string
  reportTitle: string
  reportActorType: 'decree' | 'auditor' | 'generic' | 'combined'
  totalRowCount: number
  fiscalYear?: number
  generatedAt: string
  kpiCards: ExecutiveKpiCard[]
  financialSummary: KpiFinancialSummary
  taxSourceDistribution: KpiTaxSourceBreakdown[]
  stageDistribution: KpiStageBreakdown[]
  methodologyDistribution: KpiMethodologyBreakdown[]
  officeWorkload: KpiOfficeWorkload[]
  topTaxpayers: KpiTopTaxpayer[]
  auditKpi?: ReportExecutiveKpi
  decreeKpi?: ReportExecutiveKpi
}

export interface ExecutiveKpiCard {
  key: string
  title: string
  value: string
  rawNumericValue: number
  subtitle: string
  iconName: string
  iconGradient: string
  badgeText: string
  badgeColor: string
  trendValue?: number
  trendLabel?: string
  trendInverted?: boolean
}

export interface KpiFinancialSummary {
  declaredTaxAmount: number
  assessedTaxAmount: number
  taxGapAmount: number
  finalTaxAmount: number
  disputedBaseAmount: number
  principalTaxAmount: number
  penaltiesAmount: number
  assessmentGapPercentage: number
}

export interface KpiTaxSourceBreakdown {
  sourceTitle: string
  caseCount: number
  percentage: number
  totalAmount: number
  totalBaseAmount: number
}

export interface KpiStageBreakdown {
  stageCode: string
  stageTitle: string
  caseCount: number
  percentage: number
  totalAmount: number
}

export interface KpiMethodologyBreakdown {
  title: string
  caseCount: number
  percentage: number
  totalAmount: number
}

export interface KpiOfficeWorkload {
  officeName: string
  caseCount: number
  completedCases: number
  totalAssessedAmount: number
  totalFinalAmount: number
  completionRate: number
  auditCaseCount?: number
  auditAssessedAmount?: number
  decreeCaseCount?: number
  decreeDisputedAmount?: number
  auditCompletionRate?: number
  decreeCompletionRate?: number
}

export interface KpiTopTaxpayer {
  nationalId: string
  taxpayerName: string
  taxSource: string
  officeName: string
  caseCount: number
  assessedAmount: number
  finalAmount: number
  currentStatus: string
}

// ==========================================
// Excel-like Interactive Pivot Types
// ==========================================

export type PivotAggregationType = 'Count' | 'CountDistinct' | 'Sum' | 'Average' | 'Min' | 'Max'
export type PivotShowAsType = 'Value' | 'PercentOfGrandTotal' | 'PercentOfRowTotal' | 'PercentOfColumnTotal'
export type PivotDateGranularity = 'exact' | 'year' | 'yearMonth'
export type PivotSortDirection = 'asc' | 'desc' | 'metric_desc' | 'metric_asc'
export type PivotSortTargetType = 'RowDimension' | 'RowTotal' | 'Cell'

export interface PivotSortSpec {
  targetType: PivotSortTargetType
  bucketKey?: string | null
  measureKey?: string | null
  direction: 'asc' | 'desc'
}

export interface PivotDimensionSpec {
  fieldName: string
  dateGranularity?: PivotDateGranularity | null
  sortDirection: PivotSortDirection
}

export interface PivotValueSpec {
  fieldName: string // '_row_count' or valid column fieldName
  aggregation: PivotAggregationType
  customLabel?: string | null
  showAs: PivotShowAsType
}

export interface PivotFilterCondition {
  fieldName: string
  selectedValues: string[]
  includeNullOrEmpty: boolean
  dateGranularity?: PivotDateGranularity | null
}

export interface PivotQueryRequest {
  filterParameters: ReportFilterParameters
  rowFields: PivotDimensionSpec[]
  columnFields: PivotDimensionSpec[]
  valueFields: PivotValueSpec[]
  pivotFilters: PivotFilterCondition[]
  sortBy?: PivotSortSpec | null
  maxRowGroups: number
  maxColumnBuckets: number
  groupOverflowColumnsAsOther: boolean
  includeRawDataSheetInExport: boolean
}

export interface PivotFieldValuesRequest {
  fieldName: string
  filterParameters?: ReportFilterParameters
  searchTerm?: string
  limit?: number
}

export interface PivotDimensionMeta {
  fieldName: string
  persianLabel: string
  dataType: string
  dateGranularity?: string | null
}

export interface PivotMeasureMeta {
  key: string
  fieldName: string
  persianLabel: string
  aggregation: PivotAggregationType | string
  dataType: string
  showAs: PivotShowAsType | string
}

export interface PivotColumnBucket {
  bucketKey: string
  keys: string[]
  displayLabel: string
  isOtherBucket: boolean
}

export interface PivotRowNode {
  nodeId: string
  parentNodeId?: string | null
  level: number
  dimensionField: string
  dimensionLabel: string
  value: string
  pathValues: string[]
  isSubtotal: boolean
  hasChildren: boolean
  recordCount: number
  cells: Record<string, number | null>
  rowTotals: Record<string, number | null>
}

export interface PivotExecutionResult {
  reportCode: string
  reportTitle: string
  sourceKind: string
  executedAt: string
  queryDurationMs: number
  totalSourceRowCount: number
  rowDimensions: PivotDimensionMeta[]
  columnDimensions: PivotDimensionMeta[]
  measures: PivotMeasureMeta[]
  columnBuckets: PivotColumnBucket[]
  rows: PivotRowNode[]
  columnTotals: Record<string, number | null>
  grandTotals: Record<string, number | null>
  isRowTruncated: boolean
  isColumnTruncated: boolean
  totalDistinctRowGroups: number
  totalDistinctColumnBuckets: number
  activeSort?: PivotSortSpec | null
  warnings: string[]
}

export interface SavedPivotPresetEnvelope {
  viewMode: 'pivot'
  pivotConfig: Omit<PivotQueryRequest, 'filterParameters' | 'includeRawDataSheetInExport'>
  showHeatmap?: boolean
  visualSettings?: ReportVisualSettings | null
}

export interface SavedTablePresetEnvelope {
  viewMode: 'table'
  visualSettings?: ReportVisualSettings | null
}

export interface ReportOrderItem {
  code: string
  displayOrder: number
}

export type ReportFreshnessLevel =
  | 'healthy'
  | 'due_soon'
  | 'stale'
  | 'expiring_soon'
  | 'critical'
  | 'snoozed'
  | 'exempt'

export interface ReportFreshnessStatus {
  level: ReportFreshnessLevel
  effectiveReferenceDate: string
  lastDataRefreshedAt?: string | null
  refreshIntervalDays?: number | null
  effectiveIntervalDays: number
  ageDays: number
  daysUntilStale?: number | null
  daysUntilExpiry?: number | null
  freshnessSnoozedUntil?: string | null
  isSnoozed: boolean
  needsAttention: boolean
  reasons: string[]
  recommendedActions: string[]
}

export interface AdminReportFreshnessAlertItem {
  code: string
  title: string
  domainSource: ReportDomainSource
  sourceKind: 'System' | 'Excel' | 'SqlServer'
  createdAt: string
  updatedAt?: string | null
  isUnseen?: boolean
  unseenStatus?: 'new' | 'updated' | null
  lastViewedAt?: string | null
  expiresAt?: string | null
  freshness: ReportFreshnessStatus
}

export interface AdminReportFreshnessSummary {
  totalActiveReports: number
  criticalCount: number
  staleCount: number
  expiringSoonCount: number
  dueSoonCount: number
  snoozedCount: number
  actionRequiredCount: number
  policy: import('./systemSettings').ReportFreshnessPolicy
  alerts: AdminReportFreshnessAlertItem[]
}

export interface MarkReportRefreshedRequest {
  refreshIntervalDays?: number | null
  clearRefreshInterval?: boolean
  extendValidityDays?: number | null
}

export interface UpdateReportFreshnessSettingsRequest {
  refreshIntervalDays?: number | null
  clearRefreshInterval?: boolean
  snoozeDays?: number | null
  clearSnooze?: boolean
}

export interface TaxpayerDrilldownStats {
  totalCases: number
  uniqueTaxpayers: number
  groupACount: number
  groupBCount: number
  totalPrincipalBalance: number
  totalBalanceWithOrder: number
  groupALabel: string
  groupBLabel: string
}

export interface TaxpayerDirectoryQueryRequest {
  searchTerm?: string
  officeFilter?: string
  pageNumber: number
  pageSize: number
  sortBy?: string
  sortDescending?: boolean
}

export interface TaxpayerDirectoryItem {
  office: string
  taxpayerName: string
  tin: string
  totalCount: number
  groupACount: number
  groupBCount: number
  principalBalanceSum: number
  totalBalanceSum: number
}

export interface TaxpayerDirectoryResult {
  stats: TaxpayerDrilldownStats
  items: TaxpayerDirectoryItem[]
  totalCount: number
  pageNumber: number
  pageSize: number
  totalPages: number
  availableOffices: string[]
  resolvedConfig: TaxpayerDrilldownConfig
}

export interface TaxpayerSummaryQueryRequest {
  selectedTin?: string
  selectedOffice?: string
  searchTerm?: string
  officeFilter?: string
  taxSourceFilter?: string
  fiscalYearFilter?: string
  statusFilter?: string
  pageNumber: number
  pageSize: number
  sortBy?: string
  sortDescending?: boolean
}

export interface TaxpayerBanner {
  tin: string
  taxpayerName: string
  office: string
  totalCount: number
  groupACount: number
  groupBCount: number
}

export interface TaxpayerSummaryFilterOptions {
  offices: string[]
  taxSources: string[]
  fiscalYears: string[]
  statuses: string[]
}

export interface TaxpayerSummaryResult {
  stats: TaxpayerDrilldownStats
  taxpayerBanner?: TaxpayerBanner | null
  columns: ReportColumnMetadata[]
  rows: Record<string, any>[]
  totalCount: number
  pageNumber: number
  pageSize: number
  totalPages: number
  filterOptions: TaxpayerSummaryFilterOptions
  resolvedConfig: TaxpayerDrilldownConfig
}

export interface TaxpayerDetailQueryRequest {
  tin: string
  office?: string
  taxSource?: string
  fiscalYear?: string
  pageNumber?: number
  pageSize?: number
}

export interface TaxpayerDetailCriteria {
  tin: string
  office: string
  taxSource: string
  fiscalYear: string
  taxpayerName: string
  totalMatched: number
  groupACount: number
  groupBCount: number
}

export interface TaxpayerDetailResult {
  stats: TaxpayerDrilldownStats
  criteria: TaxpayerDetailCriteria
  groupALabel: string
  groupBLabel: string
  groupAColumns: ReportColumnMetadata[]
  groupBColumns: ReportColumnMetadata[]
  groupARows: Record<string, any>[]
  groupBRows: Record<string, any>[]
  resolvedConfig: TaxpayerDrilldownConfig
}

export interface TaxpayerDrilldownExportRequest {
  viewType: 'directory' | 'summary' | 'groupA' | 'groupB'
  directoryQuery?: TaxpayerDirectoryQueryRequest
  summaryQuery?: TaxpayerSummaryQueryRequest
  detailQuery?: TaxpayerDetailQueryRequest
}
