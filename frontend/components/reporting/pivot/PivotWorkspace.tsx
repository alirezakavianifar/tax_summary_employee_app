'use client'

import React, { useState, useEffect, useCallback, useMemo } from 'react'
import {
  BookmarkPlus,
  BookmarkCheck,
  AlertCircle,
  Check,
  RefreshCw,
} from 'lucide-react'
import { reportingApi } from '@/lib/api/reporting'
import type {
  ReportDefinition,
  ReportColumnMetadata,
  ReportFilterParameters,
  PivotDimensionSpec,
  PivotValueSpec,
  PivotFilterCondition,
  PivotSortSpec,
  PivotQueryRequest,
  PivotExecutionResult,
  SavedReportPreset,
  SavedPivotPresetEnvelope,
} from '@/types/reporting'
import { PivotFieldPanel } from './PivotFieldPanel'
import { PivotMatrixTable } from './PivotMatrixTable'
import { PivotDrillThroughDrawer, type DrillThroughTarget } from './PivotDrillThroughDrawer'
import { ExportActionMenu } from '@/components/reporting/ExportActionMenu'

interface PivotWorkspaceProps {
  reportCode: string
  reportDef: ReportDefinition | null
  columns: ReportColumnMetadata[]
  baseFilters: ReportFilterParameters
  initialPivotConfig?: PivotQueryRequest | null
  initialShowHeatmap?: boolean
  savedPresets?: SavedReportPreset[]
  onPresetSaved?: () => void
  onApplyToMainTable?: (mergedFilters: ReportFilterParameters) => void
  fullscreenFilterPanel?: React.ReactNode
  hasActiveFilters?: boolean
  isFullscreen?: boolean
  onFullscreenChange?: (fs: boolean) => void
}

function buildSmartInitialConfig(columns: ReportColumnMetadata[]): {
  rows: PivotDimensionSpec[]
  cols: PivotDimensionSpec[]
  vals: PivotValueSpec[]
} {
  if (!columns || columns.length === 0) {
    return {
      rows: [],
      cols: [],
      vals: [{ fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }],
    }
  }

  const visibleCols = columns.filter((c) => c.isVisible !== false)
  const pool = visibleCols.length > 0 ? visibleCols : columns

  const officeCol = pool.find(
    (c) =>
      (c.persianLabel.includes('اداره') ||
        c.fieldName.toLowerCase().includes('office') ||
        c.fieldName.toLowerCase().includes('dept')) &&
      !c.persianLabel.includes('اداره کل') &&
      !c.persianLabel.includes('کد')
  )
  const badgeOrRiskCol = pool.find(
    (c) =>
      (c.dataType === 'badge' ||
        c.persianLabel.includes('وضعیت') ||
        c.persianLabel.includes('ریسک') ||
        c.persianLabel.includes('منبع')) &&
      c.fieldName !== officeCol?.fieldName
  )

  const fallbackRow =
    officeCol ||
    pool.find((c) => c.dataType === 'string' || c.dataType === 'badge' || c.dataType === 'year') ||
    pool[0]

  const fallbackCol =
    badgeOrRiskCol && badgeOrRiskCol.fieldName !== fallbackRow.fieldName
      ? badgeOrRiskCol
      : pool.find(
          (c) =>
            c.fieldName !== fallbackRow.fieldName &&
            (c.dataType === 'badge' || c.dataType === 'year' || c.persianLabel.includes('منبع'))
        )

  const numericCol = pool.find((c) => c.dataType === 'currency' || c.hasAggregateSum)

  const vals: PivotValueSpec[] = numericCol
    ? [
        { fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' },
        { fieldName: numericCol.fieldName, aggregation: 'Sum', showAs: 'Value' },
      ]
    : [{ fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }]

  return {
    rows: fallbackRow ? [{ fieldName: fallbackRow.fieldName, sortDirection: 'metric_desc' }] : [],
    cols: fallbackCol ? [{ fieldName: fallbackCol.fieldName, sortDirection: 'metric_desc' }] : [],
    vals,
  }
}

export function PivotWorkspace({
  reportCode,
  reportDef,
  columns,
  baseFilters,
  initialPivotConfig,
  initialShowHeatmap = false,
  savedPresets = [],
  onPresetSaved,
  onApplyToMainTable,
  fullscreenFilterPanel,
  hasActiveFilters = false,
  isFullscreen,
  onFullscreenChange,
}: PivotWorkspaceProps) {
  const [initialized, setInitialized] = useState(false)
  const [rowFields, setRowFields] = useState<PivotDimensionSpec[]>([])
  const [columnFields, setColumnFields] = useState<PivotDimensionSpec[]>([])
  const [valueFields, setValueFields] = useState<PivotValueSpec[]>([
    { fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' },
  ])
  const [pivotFilters, setPivotFilters] = useState<PivotFilterCondition[]>([])
  const [maxColumnBuckets, setMaxColumnBuckets] = useState(30)
  const [groupOverflowAsOther, setGroupOverflowAsOther] = useState(true)
  const [sortBy, setSortBy] = useState<PivotSortSpec | null>(null)
  const [showHeatmap, setShowHeatmap] = useState(initialShowHeatmap)

  const [pivotResult, setPivotResult] = useState<PivotExecutionResult | null>(null)
  const [isLoading, setIsLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [statusMessage, setStatusMessage] = useState<string | null>(null)
  const [drillThroughTarget, setDrillThroughTarget] = useState<DrillThroughTarget | null>(null)

  // Initialize from explicit preset/default or smart layout once columns are available
  useEffect(() => {
    if (initialized || columns.length === 0) return

    if (initialPivotConfig && (initialPivotConfig.rowFields?.length || initialPivotConfig.columnFields?.length)) {
      setRowFields(initialPivotConfig.rowFields || [])
      setColumnFields(initialPivotConfig.columnFields || [])
      setValueFields(
        initialPivotConfig.valueFields?.length
          ? initialPivotConfig.valueFields
          : [{ fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }]
      )
      setPivotFilters(initialPivotConfig.pivotFilters || [])
      setMaxColumnBuckets(initialPivotConfig.maxColumnBuckets || 30)
      setGroupOverflowAsOther(initialPivotConfig.groupOverflowColumnsAsOther ?? true)
      setSortBy(initialPivotConfig.sortBy ?? null)
    } else if (
      reportDef?.defaultPivotConfig &&
      (reportDef.defaultPivotConfig.rowFields?.length || reportDef.defaultPivotConfig.columnFields?.length)
    ) {
      const def = reportDef.defaultPivotConfig
      setRowFields(def.rowFields || [])
      setColumnFields(def.columnFields || [])
      setValueFields(
        def.valueFields?.length ? def.valueFields : [{ fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }]
      )
      setPivotFilters(def.pivotFilters || [])
      setMaxColumnBuckets(def.maxColumnBuckets || 30)
      setGroupOverflowAsOther(def.groupOverflowColumnsAsOther ?? true)
      setSortBy(def.sortBy ?? null)
    } else {
      const smart = buildSmartInitialConfig(columns)
      setRowFields(smart.rows)
      setColumnFields(smart.cols)
      setValueFields(smart.vals)
      setSortBy(null)
    }

    setInitialized(true)
  }, [columns, initialized, initialPivotConfig, reportDef?.defaultPivotConfig])

  // Apply external preset updates when user selects a preset dynamically
  useEffect(() => {
    if (!initialPivotConfig) return
    if (initialPivotConfig.rowFields?.length || initialPivotConfig.columnFields?.length) {
      setRowFields(initialPivotConfig.rowFields || [])
      setColumnFields(initialPivotConfig.columnFields || [])
      if (initialPivotConfig.valueFields?.length) setValueFields(initialPivotConfig.valueFields)
      setPivotFilters(initialPivotConfig.pivotFilters || [])
      setMaxColumnBuckets(initialPivotConfig.maxColumnBuckets || 30)
      setGroupOverflowAsOther(initialPivotConfig.groupOverflowColumnsAsOther ?? true)
      setSortBy(initialPivotConfig.sortBy ?? null)
    }
  }, [initialPivotConfig])

  const buildRequest = useCallback(
    (includeRawDataSheetInExport: boolean, overrideSort?: PivotSortSpec | null): PivotQueryRequest => ({
      filterParameters: baseFilters,
      rowFields,
      columnFields,
      valueFields,
      pivotFilters,
      sortBy: overrideSort !== undefined ? overrideSort : sortBy,
      maxRowGroups: 500,
      maxColumnBuckets,
      groupOverflowColumnsAsOther: groupOverflowAsOther,
      includeRawDataSheetInExport,
    }),
    [baseFilters, rowFields, columnFields, valueFields, pivotFilters, sortBy, maxColumnBuckets, groupOverflowAsOther]
  )

  const executePivot = useCallback(
    async (overrideSort?: PivotSortSpec | null) => {
      if (!reportCode || (rowFields.length === 0 && columnFields.length === 0) || valueFields.length === 0) {
        return
      }
      try {
        setIsLoading(true)
        setError(null)
        const res = await reportingApi.executePivot(reportCode, buildRequest(false, overrideSort))
        setPivotResult(res)
      } catch (err: any) {
        setError(err?.response?.data?.error || err?.message || 'خطا در محاسبه جدول محوری')
      } finally {
        setIsLoading(false)
      }
    },
    [reportCode, buildRequest, rowFields.length, columnFields.length, valueFields.length]
  )

  // Auto-run once initialized and whenever dimensions/filters change
  useEffect(() => {
    if (!initialized) return
    executePivot()
  }, [
    initialized,
    reportCode,
    JSON.stringify(rowFields),
    JSON.stringify(columnFields),
    JSON.stringify(valueFields),
    JSON.stringify(pivotFilters),
    maxColumnBuckets,
    groupOverflowAsOther,
    baseFilters.searchTerm,
    baseFilters.department,
    baseFilters.auditorName,
    baseFilters.fiscalYear,
    baseFilters.caseStatus,
    baseFilters.taxSourceCode,
    baseFilters.shamsiDateFrom,
    baseFilters.shamsiDateTo,
    JSON.stringify(baseFilters.columnFilters || {}),
  ])

  const pivotPresets = useMemo(() => {
    return savedPresets
      .map((p) => {
        if (!p.visibleColumnsJson) return null
        try {
          const parsed = JSON.parse(p.visibleColumnsJson) as SavedPivotPresetEnvelope
          if (parsed && parsed.viewMode === 'pivot' && parsed.pivotConfig) {
            return { preset: p, envelope: parsed }
          }
        } catch {
          // ignore non-pivot presets
        }
        return null
      })
      .filter((x): x is { preset: SavedReportPreset; envelope: SavedPivotPresetEnvelope } => x !== null)
  }, [savedPresets])

  const handleSavePivotPreset = async () => {
    if (!reportDef) return
    const name = window.prompt('نام الگوی جدول محوری (Pivot) را وارد فرمایید:')
    if (!name || !name.trim()) return

    const envelope: SavedPivotPresetEnvelope = {
      viewMode: 'pivot',
      pivotConfig: {
        rowFields,
        columnFields,
        valueFields,
        pivotFilters,
        sortBy,
        maxRowGroups: 500,
        maxColumnBuckets,
        groupOverflowColumnsAsOther: groupOverflowAsOther,
      },
      showHeatmap,
    }

    try {
      await reportingApi.savePreset({
        reportDefinitionId: reportDef.id,
        presetName: name.trim(),
        filterCriteriaJson: JSON.stringify(baseFilters),
        visibleColumnsJson: JSON.stringify(envelope),
        isSharedWithOffice: false,
      })
      setStatusMessage(`الگوی محوری «${name.trim()}» با موفقیت ذخیره شد.`)
      setTimeout(() => setStatusMessage(null), 4000)
      onPresetSaved?.()
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در ذخیره الگوی جدول محوری')
    }
  }

  const handleLoadSavedPivot = (presetId: string) => {
    const found = pivotPresets.find((x) => x.preset.id === presetId)
    if (!found) return
    const cfg = found.envelope.pivotConfig
    setRowFields(cfg.rowFields || [])
    setColumnFields(cfg.columnFields || [])
    setValueFields(cfg.valueFields?.length ? cfg.valueFields : [{ fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }])
    setPivotFilters(cfg.pivotFilters || [])
    setMaxColumnBuckets(cfg.maxColumnBuckets || 30)
    setGroupOverflowAsOther(cfg.groupOverflowColumnsAsOther ?? true)
    setSortBy(cfg.sortBy ?? null)
    if (typeof found.envelope.showHeatmap === 'boolean') {
      setShowHeatmap(found.envelope.showHeatmap)
    }
  }

  const handleExportFormattedPivot = async () => {
    await reportingApi.exportPivotExcel(
      reportCode,
      buildRequest(false),
      `${reportDef?.title || reportCode}_Pivot.xlsx`
    )
  }

  const handleExportNativePivot = async () => {
    await reportingApi.exportPivotExcel(
      reportCode,
      buildRequest(true),
      `${reportDef?.title || reportCode}_Interactive_Pivot.xlsx`
    )
  }

  const handleReset = () => {
    const smart = buildSmartInitialConfig(columns)
    setRowFields(smart.rows)
    setColumnFields(smart.cols)
    setValueFields(smart.vals)
    setPivotFilters([])
    setMaxColumnBuckets(30)
    setGroupOverflowAsOther(true)
    setSortBy(null)
  }

  const handleSortChange = useCallback(
    (nextSort: PivotSortSpec | null) => {
      setSortBy(nextSort)
      if (pivotResult?.isRowTruncated) {
        executePivot(nextSort)
      }
    },
    [pivotResult?.isRowTruncated, executePivot]
  )

  const handleChangeRowFields = (nextRows: PivotDimensionSpec[]) => {
    setRowFields(nextRows)
    if (nextRows.length === 0) {
      setSortBy(null)
    }
  }

  const handleChangeColumnFields = (nextCols: PivotDimensionSpec[]) => {
    setColumnFields(nextCols)
    setSortBy(null)
  }

  const handleChangeValueFields = (nextVals: PivotValueSpec[]) => {
    setValueFields(nextVals)
    if (sortBy && sortBy.targetType !== 'RowDimension' && sortBy.measureKey) {
      const mIdx = Number(sortBy.measureKey.replace('m_', ''))
      if (!Number.isInteger(mIdx) || !nextVals[mIdx]) {
        setSortBy(null)
      }
    }
  }

  const fullscreenToolbarActions = (
    <>
      <ExportActionMenu
        onExportExcel={handleExportFormattedPivot}
        onExportNativePivotExcel={handleExportNativePivot}
        disabled={isLoading || !pivotResult}
        label="خروجی اکسل"
      />
      <button
        type="button"
        onClick={() => executePivot()}
        disabled={isLoading}
        className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 cursor-pointer"
      >
        <RefreshCw className={`w-3.5 h-3.5 ${isLoading ? 'animate-spin text-amber-400' : ''}`} />
        <span className="hidden md:inline">بروزرسانی</span>
      </button>
    </>
  )

  return (
    <div className="space-y-4">
      {/* Pivot Presets & Export Bar */}
      <div className="bg-white rounded-2xl border border-slate-200/90 px-4 py-2.5 shadow-2xs flex items-center justify-between flex-wrap gap-2 no-print">
        <div className="flex items-center gap-2 flex-wrap">
          {reportDef && (
            <button
              type="button"
              onClick={handleSavePivotPreset}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-amber-50 hover:bg-amber-100 text-amber-800 border border-amber-200 transition-colors cursor-pointer"
            >
              <BookmarkPlus className="w-3.5 h-3.5" />
              <span>ذخیره الگوی محوری</span>
            </button>
          )}

          {pivotPresets.length > 0 && (
            <div className="flex items-center gap-1.5">
              <BookmarkCheck className="w-4 h-4 text-emerald-600 shrink-0" />
              <select
                defaultValue=""
                onChange={(e) => {
                  if (e.target.value) handleLoadSavedPivot(e.target.value)
                }}
                className="text-xs font-semibold border border-slate-200 rounded-xl px-2.5 py-1.5 bg-slate-50 text-slate-700 focus:outline-none focus:border-amber-500"
              >
                <option value="" disabled>
                  بارگذاری الگوی ذخیره‌شده ({pivotPresets.length})...
                </option>
                {pivotPresets.map(({ preset }) => (
                  <option key={preset.id} value={preset.id}>
                    {preset.presetName}
                  </option>
                ))}
              </select>
            </div>
          )}
        </div>

        <div className="flex items-center gap-2">
          <ExportActionMenu
            onExportExcel={handleExportFormattedPivot}
            onExportNativePivotExcel={handleExportNativePivot}
            disabled={isLoading || !pivotResult}
            label="خروجی اکسل محوری"
          />
        </div>
      </div>

      {statusMessage && (
        <div className="p-3 bg-emerald-50 border border-emerald-200 text-emerald-800 rounded-xl text-xs flex items-center gap-2 font-medium no-print">
          <Check className="w-4 h-4 text-emerald-600" />
          <span>{statusMessage}</span>
        </div>
      )}

      {error && (
        <div className="p-3.5 bg-rose-50 border border-rose-200 text-rose-700 rounded-2xl text-xs flex items-center gap-2 no-print">
          <AlertCircle className="w-4 h-4 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {/* Pivot Studio Field Designer */}
      <PivotFieldPanel
        reportCode={reportCode}
        columns={columns}
        baseFilters={baseFilters}
        rowFields={rowFields}
        columnFields={columnFields}
        valueFields={valueFields}
        pivotFilters={pivotFilters}
        maxColumnBuckets={maxColumnBuckets}
        groupOverflowAsOther={groupOverflowAsOther}
        onChangeRowFields={handleChangeRowFields}
        onChangeColumnFields={handleChangeColumnFields}
        onChangeValueFields={handleChangeValueFields}
        onChangePivotFilters={setPivotFilters}
        onChangeMaxColumnBuckets={setMaxColumnBuckets}
        onChangeGroupOverflowAsOther={setGroupOverflowAsOther}
        onApplyPresetLayout={(layout) => {
          setRowFields(layout.rows)
          setColumnFields(layout.cols)
          setValueFields(layout.vals)
          setSortBy(null)
        }}
        onExecute={() => executePivot()}
        onReset={handleReset}
        isLoading={isLoading}
      />

      {/* Interactive Cross-Tab Matrix */}
      <PivotMatrixTable
        result={pivotResult}
        isLoading={isLoading}
        showHeatmap={showHeatmap}
        onToggleHeatmap={() => setShowHeatmap((prev) => !prev)}
        sortSpec={sortBy}
        onSortChange={handleSortChange}
        onDrillThrough={(target) => setDrillThroughTarget(target)}
        isFullscreen={isFullscreen}
        onFullscreenChange={onFullscreenChange}
        fullscreenActions={fullscreenToolbarActions}
        fullscreenFilterPanel={fullscreenFilterPanel}
        hasActiveFilters={hasActiveFilters}
        canExitOnEscape={!drillThroughTarget}
      />

      {/* Drill-Through Drawer */}
      <PivotDrillThroughDrawer
        reportCode={reportCode}
        baseFilters={baseFilters}
        globalPivotFilters={pivotFilters}
        target={drillThroughTarget}
        onClose={() => setDrillThroughTarget(null)}
        onApplyToMainTable={onApplyToMainTable}
      />
    </div>
  )
}
