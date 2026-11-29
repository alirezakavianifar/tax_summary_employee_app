'use client'

import React, { useState, useMemo, useEffect, useCallback } from 'react'
import {
  ChevronDown,
  ChevronLeft,
  ChevronsDownUp,
  ChevronsUpDown,
  Maximize2,
  Minimize2,
  Monitor,
  WrapText,
  Flame,
  Filter,
  Search,
  ExternalLink,
  AlertTriangle,
  ArrowUpDown,
  ArrowUp,
  ArrowDown,
  X,
} from 'lucide-react'
import type {
  PivotExecutionResult,
  PivotRowNode,
  PivotColumnBucket,
  PivotMeasureMeta,
  PivotFilterCondition,
  PivotSortSpec,
  PivotSortTargetType,
} from '@/types/reporting'
import type { DrillThroughTarget } from './PivotDrillThroughDrawer'
import { toPersianDigits } from '@/lib/jalali'

function sortPivotRowsHierarchically(
  rows: PivotRowNode[],
  sortSpec: PivotSortSpec
): PivotRowNode[] {
  if (!rows || rows.length === 0) return rows

  interface TreeSlot {
    node: PivotRowNode
    children: TreeSlot[]
  }

  const slotMap = new Map<string, TreeSlot>()
  const roots: TreeSlot[] = []

  for (const r of rows) {
    const slot: TreeSlot = { node: r, children: [] }
    slotMap.set(r.nodeId, slot)
    if (r.parentNodeId && slotMap.has(r.parentNodeId)) {
      slotMap.get(r.parentNodeId)!.children.push(slot)
    } else {
      roots.push(slot)
    }
  }

  const isDesc = sortSpec.direction === 'desc'
  const compareSlots = (a: TreeSlot, b: TreeSlot): number => {
    if (sortSpec.targetType === 'RowDimension') {
      const cmp = a.node.value.localeCompare(b.node.value, 'fa')
      return isDesc ? -cmp : cmp
    }

    let valA: number | null | undefined
    let valB: number | null | undefined

    if (sortSpec.targetType === 'RowTotal' && sortSpec.measureKey) {
      valA = a.node.rowTotals[sortSpec.measureKey]
      valB = b.node.rowTotals[sortSpec.measureKey]
    } else if (sortSpec.targetType === 'Cell' && sortSpec.bucketKey && sortSpec.measureKey) {
      const cellKey = `${sortSpec.bucketKey}::${sortSpec.measureKey}`
      valA = a.node.cells[cellKey]
      valB = b.node.cells[cellKey]
    }

    const aMissing = valA === null || valA === undefined
    const bMissing = valB === null || valB === undefined

    // Nulls always sort last regardless of ASC or DESC
    if (aMissing && bMissing) return a.node.value.localeCompare(b.node.value, 'fa')
    if (aMissing) return 1
    if (bMissing) return -1

    if (valA !== valB) {
      return isDesc ? (valB as number) - (valA as number) : (valA as number) - (valB as number)
    }
    return a.node.value.localeCompare(b.node.value, 'fa')
  }

  const sortRecursive = (list: TreeSlot[]) => {
    list.sort(compareSlots)
    for (const item of list) {
      if (item.children.length > 0) sortRecursive(item.children)
    }
  }

  sortRecursive(roots)

  const out: PivotRowNode[] = []
  const flatten = (list: TreeSlot[]) => {
    for (const item of list) {
      out.push(item.node)
      if (item.children.length > 0) flatten(item.children)
    }
  }
  flatten(roots)
  return out
}

interface PivotMatrixTableProps {
  result: PivotExecutionResult | null
  isLoading?: boolean
  showHeatmap: boolean
  onToggleHeatmap: () => void
  onDrillThrough: (target: DrillThroughTarget) => void
  sortSpec?: PivotSortSpec | null
  onSortChange?: (next: PivotSortSpec | null) => void
  isFullscreen?: boolean
  onFullscreenChange?: (fullscreen: boolean) => void
  fullscreenActions?: React.ReactNode
  fullscreenFilterPanel?: React.ReactNode
  hasActiveFilters?: boolean
  canExitOnEscape?: boolean
}

export function PivotMatrixTable({
  result,
  isLoading = false,
  showHeatmap,
  onToggleHeatmap,
  onDrillThrough,
  sortSpec = null,
  onSortChange,
  isFullscreen,
  onFullscreenChange,
  fullscreenActions,
  fullscreenFilterPanel,
  hasActiveFilters = false,
  canExitOnEscape = true,
}: PivotMatrixTableProps) {
  const [collapsedIds, setCollapsedIds] = useState<Set<string>>(new Set())
  const [rowFilterText, setRowFilterText] = useState('')
  const [internalFullscreen, setInternalFullscreen] = useState(false)
  const [isBrowserFullscreen, setIsBrowserFullscreen] = useState(false)
  const [canUseBrowserFullscreen, setCanUseBrowserFullscreen] = useState(false)
  const [showFullscreenFilters, setShowFullscreenFilters] = useState(false)
  const [singleLineCells, setSingleLineCells] = useState(false)

  const isControlledFullscreen = isFullscreen !== undefined
  const effectiveFullscreen = isControlledFullscreen ? isFullscreen : internalFullscreen

  const setFullscreen = useCallback(
    (next: boolean) => {
      if (!isControlledFullscreen) {
        setInternalFullscreen(next)
      }
      onFullscreenChange?.(next)
      if (!next) {
        setShowFullscreenFilters(false)
        if (typeof document !== 'undefined' && document.fullscreenElement) {
          document.exitFullscreen().catch(() => {})
        }
      }
    },
    [isControlledFullscreen, onFullscreenChange]
  )

  useEffect(() => {
    if (typeof document === 'undefined') return
    setCanUseBrowserFullscreen(
      Boolean(document.fullscreenEnabled && document.documentElement?.requestFullscreen)
    )
    const handleFsChange = () => setIsBrowserFullscreen(Boolean(document.fullscreenElement))
    document.addEventListener('fullscreenchange', handleFsChange)
    return () => document.removeEventListener('fullscreenchange', handleFsChange)
  }, [])

  useEffect(() => {
    if (!effectiveFullscreen || typeof document === 'undefined') return
    const prevOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.body.style.overflow = prevOverflow
    }
  }, [effectiveFullscreen])

  useEffect(() => {
    if (!effectiveFullscreen || typeof document === 'undefined') return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return
      if (document.fullscreenElement) return
      if (!canExitOnEscape) return
      setFullscreen(false)
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [effectiveFullscreen, canExitOnEscape, setFullscreen])

  const toggleBrowserFullscreen = async () => {
    if (typeof document === 'undefined') return
    try {
      if (document.fullscreenElement) {
        await document.exitFullscreen()
      } else if (document.documentElement?.requestFullscreen) {
        await document.documentElement.requestFullscreen()
      }
    } catch {
      // ignore fullscreen errors
    }
  }

  // Reset collapse state when dimension structure changes
  useEffect(() => {
    setCollapsedIds(new Set())
  }, [result?.reportCode, result?.rowDimensions?.length, result?.columnDimensions?.length])

  const toggleNodeCollapse = (nodeId: string) => {
    setCollapsedIds((prev) => {
      const next = new Set(prev)
      if (next.has(nodeId)) next.delete(nodeId)
      else next.add(nodeId)
      return next
    })
  }

  const collapseAll = () => {
    if (!result) return
    const parentIds = result.rows.filter((r) => r.hasChildren).map((r) => r.nodeId)
    setCollapsedIds(new Set(parentIds))
  }

  const expandAll = () => setCollapsedIds(new Set())

  const visibleRows = useMemo(() => {
    if (!result) return []
    const q = rowFilterText.trim().toLowerCase()

    // Apply hierarchical post-pivot column sort (when all rows are loaded or matching activeSort)
    const orderedRows = sortSpec
      ? sortPivotRowsHierarchically(result.rows, sortSpec)
      : result.rows

    // Filter by search text (if present, keep matching rows + their ancestor path nodes)
    let sourceRows = orderedRows
    if (q) {
      const matchingIds = new Set<string>()
      const byId = new Map<string, PivotRowNode>()
      orderedRows.forEach((r) => byId.set(r.nodeId, r))

      orderedRows.forEach((r) => {
        if (r.value.toLowerCase().includes(q)) {
          matchingIds.add(r.nodeId)
          let pId = r.parentNodeId
          while (pId) {
            matchingIds.add(pId)
            pId = byId.get(pId)?.parentNodeId
          }
        }
      })
      sourceRows = orderedRows.filter((r) => matchingIds.has(r.nodeId))
    }

    // Apply hierarchical collapse filter
    const out: PivotRowNode[] = []
    let collapsedAncestorLevel: number | null = null

    for (const r of sourceRows) {
      if (collapsedAncestorLevel !== null) {
        if (r.level > collapsedAncestorLevel) {
          continue
        }
        collapsedAncestorLevel = null
      }
      out.push(r)
      if (r.hasChildren && collapsedIds.has(r.nodeId)) {
        collapsedAncestorLevel = r.level
      }
    }
    return out
  }, [result, rowFilterText, collapsedIds, sortSpec])

  const isTargetSorted = (
    targetType: PivotSortTargetType,
    bucketKey?: string | null,
    measureKey?: string | null
  ): 'asc' | 'desc' | null => {
    if (!sortSpec || sortSpec.targetType !== targetType) return null
    if (targetType === 'RowTotal' && sortSpec.measureKey !== measureKey) return null
    if (
      targetType === 'Cell' &&
      (sortSpec.bucketKey !== bucketKey || sortSpec.measureKey !== measureKey)
    ) {
      return null
    }
    return sortSpec.direction
  }

  const handleHeaderSortClick = (
    targetType: PivotSortTargetType,
    bucketKey?: string | null,
    measureKey?: string | null
  ) => {
    if (!onSortChange) return
    const current = isTargetSorted(targetType, bucketKey, measureKey)

    if (targetType === 'RowDimension') {
      // Text dimension cycles: asc -> desc -> null
      if (!current) onSortChange({ targetType, direction: 'asc' })
      else if (current === 'asc') onSortChange({ targetType, direction: 'desc' })
      else onSortChange(null)
      return
    }

    // Numeric column cycles: desc -> asc -> null
    if (!current) {
      onSortChange({
        targetType,
        bucketKey: bucketKey ?? undefined,
        measureKey: measureKey ?? undefined,
        direction: 'desc',
      })
    } else if (current === 'desc') {
      onSortChange({
        targetType,
        bucketKey: bucketKey ?? undefined,
        measureKey: measureKey ?? undefined,
        direction: 'asc',
      })
    } else {
      onSortChange(null)
    }
  }

  const renderSortIcon = (dir: 'asc' | 'desc' | null) => {
    if (dir === 'desc') return <ArrowDown className="w-3.5 h-3.5 text-amber-400 shrink-0 no-print" />
    if (dir === 'asc') return <ArrowUp className="w-3.5 h-3.5 text-amber-400 shrink-0 no-print" />
    return <ArrowUpDown className="w-3 h-3 opacity-40 group-hover/hdr:opacity-100 shrink-0 no-print" />
  }

  const activeSortLabel = useMemo(() => {
    if (!sortSpec || !result) return null
    const dirLabel = sortSpec.direction === 'asc' ? 'صعودی' : 'نزولی'
    if (sortSpec.targetType === 'RowDimension') {
      const rLabel = result.rowDimensions.map((d) => d.persianLabel).join(' / ') || 'ردیف'
      return `${rLabel} (${dirLabel})`
    }
    const mLabel = result.measures.find((m) => m.key === sortSpec.measureKey)?.persianLabel || ''
    if (sortSpec.targetType === 'Cell') {
      const bLabel = result.columnBuckets.find((b) => b.bucketKey === sortSpec.bucketKey)?.displayLabel || ''
      return `${bLabel} ⟵ ${mLabel} (${dirLabel})`
    }
    return `جمع کل ⟵ ${mLabel} (${dirLabel})`
  }, [sortSpec, result])

  // Compute max per measure for heatmap shading
  const maxByMeasure = useMemo(() => {
    const maxMap: Record<string, number> = {}
    if (!result || !showHeatmap) return maxMap

    const hasCrossTab = result.columnBuckets.length > 0
    for (const m of result.measures) {
      let maxVal = 0
      for (const row of result.rows) {
        if (row.hasChildren) continue // scale heatmap against leaf rows
        if (hasCrossTab) {
          for (const bucket of result.columnBuckets) {
            const v = row.cells[`${bucket.bucketKey}::${m.key}`]
            if (typeof v === 'number' && Math.abs(v) > maxVal) {
              maxVal = Math.abs(v)
            }
          }
        } else {
          const v = row.rowTotals[m.key]
          if (typeof v === 'number' && Math.abs(v) > maxVal) {
            maxVal = Math.abs(v)
          }
        }
      }
      maxMap[m.key] = maxVal
    }
    return maxMap
  }, [result, showHeatmap])

  const formatMetricValue = (val: number | null | undefined, measure: PivotMeasureMeta) => {
    if (val === null || val === undefined) {
      return <span className="text-slate-300">-</span>
    }
    if (measure.dataType === 'percent' || measure.showAs !== 'Value') {
      return (
        <span className="font-mono font-bold" dir="ltr">
          {toPersianDigits(val.toFixed(1))}٪
        </span>
      )
    }
    const formatted =
      measure.aggregation === 'Average'
        ? val.toLocaleString('fa-IR', { maximumFractionDigits: 2 })
        : Math.round(val).toLocaleString('fa-IR')

    return (
      <span className="font-mono font-bold" dir="ltr">
        {formatted}
      </span>
    )
  }

  const getHeatmapStyle = (val: number | null | undefined, measureKey: string, isSubtotal: boolean): React.CSSProperties | undefined => {
    if (!showHeatmap || isSubtotal || val === null || val === undefined || val <= 0) return undefined
    const maxVal = maxByMeasure[measureKey] || 0
    if (maxVal <= 0) return undefined
    const ratio = Math.min(Math.max(val / maxVal, 0.05), 1)
    const alpha = (0.08 + ratio * 0.34).toFixed(2)
    return { backgroundColor: `rgba(245, 158, 11, ${alpha})` }
  }

  const handleCellClick = (
    rowNode: PivotRowNode,
    bucket: PivotColumnBucket | null,
    measure: PivotMeasureMeta
  ) => {
    if (!result) return

    const filters: PivotFilterCondition[] = []
    const chips: Array<{ label: string; value: string }> = []

    // Row path conditions (up to rowNode.level)
    if (rowNode.dimensionField !== '_all') {
      for (let i = 0; i <= rowNode.level && i < result.rowDimensions.length; i++) {
        const dim = result.rowDimensions[i]
        const val = rowNode.pathValues[i]
        if (val !== undefined) {
          filters.push({
            fieldName: dim.fieldName,
            selectedValues: [val],
            includeNullOrEmpty: val === '(خالی)',
            dateGranularity: (dim.dateGranularity as any) || undefined,
          })
          chips.push({ label: dim.persianLabel, value: val })
        }
      }
    }

    // Column bucket conditions (if specific bucket clicked and not Other overflow bucket)
    if (bucket && !bucket.isOtherBucket) {
      for (let i = 0; i < result.columnDimensions.length && i < bucket.keys.length; i++) {
        const dim = result.columnDimensions[i]
        const val = bucket.keys[i]
        filters.push({
          fieldName: dim.fieldName,
          selectedValues: [val],
          includeNullOrEmpty: val === '(خالی)',
          dateGranularity: (dim.dateGranularity as any) || undefined,
        })
        chips.push({ label: dim.persianLabel, value: val })
      }
    } else if (bucket?.isOtherBucket) {
      chips.push({ label: 'ستون', value: bucket.displayLabel })
    }

    if (chips.length === 0) {
      chips.push({ label: 'محدوده', value: 'کل داده‌های فیلترشده' })
    }

    onDrillThrough({
      title: `${result.reportTitle} — ${measure.persianLabel}`,
      chips,
      pivotFilters: filters,
    })
  }

  if (!result && !isLoading) {
    return (
      <div className="bg-white rounded-2xl border border-slate-200 p-12 text-center text-xs text-slate-400">
        فیلدهای دلخواه را در پنل بالا انتخاب کرده و روی «محاسبه و نمایش ماتریس» کلیک کنید.
      </div>
    )
  }

  const buckets = result?.columnBuckets || []
  const measures = result?.measures || []
  const hasCrossTab = buckets.length > 0
  const hasHierarchy = (result?.rowDimensions?.length || 0) > 1
  const wrapClass = effectiveFullscreen && singleLineCells ? 'whitespace-nowrap' : ''

  return (
    <div
      className={
        effectiveFullscreen
          ? 'fixed inset-0 z-[45] bg-white flex flex-col print:static print:inset-auto print:h-auto print:w-auto print:p-0 print:bg-white print:overflow-visible'
          : ''
      }
    >
      <div
        className={`bg-white overflow-hidden flex flex-col ${
          effectiveFullscreen
            ? 'flex-1 min-h-0 print:overflow-visible'
            : 'rounded-2xl border border-slate-200/90 shadow-xs'
        }`}
      >
        {/* Fullscreen Top Toolbar */}
        {effectiveFullscreen && (
          <div className="flex items-center justify-between flex-wrap gap-2 px-4 py-2.5 bg-slate-900 text-white border-b border-slate-800 shrink-0 no-print">
            <div className="flex items-center gap-2.5 min-w-0">
              <span className="inline-flex items-center justify-center w-7 h-7 rounded-lg bg-amber-500/20 text-amber-400 border border-amber-500/30 shrink-0">
                <Maximize2 className="w-3.5 h-3.5" />
              </span>
              <h2 className="text-xs sm:text-sm font-black truncate">
                جدول محوری: {result?.reportTitle || ''}
              </h2>
              {result && (
                <span className="hidden sm:inline-flex items-center text-[11px] font-semibold text-slate-300 bg-slate-800/80 px-2 py-0.5 rounded-md shrink-0">
                  {toPersianDigits(result.totalSourceRowCount.toLocaleString('fa-IR'))} رکورد مبنا
                </span>
              )}
            </div>

            <div className="flex items-center gap-1.5 sm:gap-2 flex-wrap shrink-0">
              {fullscreenFilterPanel && (
                <button
                  type="button"
                  onClick={() => setShowFullscreenFilters((prev) => !prev)}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                    showFullscreenFilters || hasActiveFilters
                      ? 'bg-amber-500 text-slate-950 border-amber-400'
                      : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                  }`}
                >
                  <Filter className="w-3.5 h-3.5" />
                  <span>فیلترها</span>
                </button>
              )}

              <button
                type="button"
                onClick={() => setSingleLineCells((prev) => !prev)}
                className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                  singleLineCells
                    ? 'bg-sky-500/20 text-sky-300 border-sky-400/40'
                    : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                }`}
              >
                <WrapText className="w-3.5 h-3.5" />
                <span className="hidden md:inline">{singleLineCells ? 'چندخطی' : 'تک‌خطی'}</span>
              </button>

              {fullscreenActions}

              {canUseBrowserFullscreen && (
                <button
                  type="button"
                  onClick={toggleBrowserFullscreen}
                  className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700 cursor-pointer"
                >
                  <Monitor className="w-3.5 h-3.5" />
                  <span className="hidden lg:inline">
                    {isBrowserFullscreen ? 'خروج از نمایشگر' : 'تمام‌صفحه مرورگر'}
                  </span>
                </button>
              )}

              <button
                type="button"
                onClick={() => setFullscreen(false)}
                className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-rose-600 hover:bg-rose-500 text-white cursor-pointer"
              >
                <Minimize2 className="w-3.5 h-3.5" />
                <span>خروج</span>
              </button>
            </div>
          </div>
        )}

        {effectiveFullscreen && showFullscreenFilters && fullscreenFilterPanel && (
          <div className="px-4 pt-3 pb-1 bg-slate-50 border-b border-slate-200 max-h-[42vh] overflow-y-auto shrink-0 no-print">
            {fullscreenFilterPanel}
          </div>
        )}

        {/* Warnings */}
        {result && result.warnings.length > 0 && (
          <div className="px-4 py-2 bg-amber-50 border-b border-amber-200 text-amber-900 text-[11px] flex items-center gap-2 flex-wrap no-print">
            <AlertTriangle className="w-4 h-4 text-amber-600 shrink-0" />
            <span>{result.warnings.join(' | ')}</span>
          </div>
        )}

        {/* Matrix Toolbar */}
        <div className="px-4 py-2.5 bg-slate-50/90 border-b border-slate-200 flex items-center justify-between flex-wrap gap-2 no-print">
          <div className="flex items-center gap-2 flex-wrap">
            <div className="relative">
              <input
                type="text"
                value={rowFilterText}
                onChange={(e) => setRowFilterText(e.target.value)}
                placeholder="جستجو در عناوین سطرها..."
                className="text-xs pr-7 pl-2.5 py-1.5 rounded-xl border border-slate-200 bg-white focus:outline-none focus:border-amber-500 w-52"
              />
              <Search className="w-3.5 h-3.5 text-slate-400 absolute right-2 top-2" />
            </div>

            {hasHierarchy && (
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={expandAll}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-[11px] font-bold bg-white border border-slate-200 hover:bg-slate-100 text-slate-700 cursor-pointer"
                >
                  <ChevronsUpDown className="w-3.5 h-3.5" />
                  <span>باز کردن همه</span>
                </button>
                <button
                  type="button"
                  onClick={collapseAll}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-[11px] font-bold bg-white border border-slate-200 hover:bg-slate-100 text-slate-700 cursor-pointer"
                >
                  <ChevronsDownUp className="w-3.5 h-3.5" />
                  <span>بستن همه</span>
                </button>
              </div>
            )}
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            {activeSortLabel && onSortChange && (
              <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-xl text-[11px] font-bold bg-amber-50 text-amber-900 border border-amber-200">
                {sortSpec?.direction === 'asc' ? (
                  <ArrowUp className="w-3 h-3 text-amber-700" />
                ) : (
                  <ArrowDown className="w-3 h-3 text-amber-700" />
                )}
                <span>مرتب‌سازی: {activeSortLabel}</span>
                <button
                  type="button"
                  onClick={() => onSortChange(null)}
                  className="p-0.5 rounded hover:bg-amber-200/70 text-amber-800 cursor-pointer"
                  title="پاکسازی مرتب‌سازی ستون"
                >
                  <X className="w-3 h-3" />
                </button>
              </span>
            )}

            {result && (
              <span className="text-[11px] text-slate-500 font-semibold">
                مبنای محاسبه: <b className="text-slate-800">{toPersianDigits(result.totalSourceRowCount.toLocaleString('fa-IR'))}</b> رکورد
                <span className="mx-1.5 text-slate-300">|</span>
                زمان پردازش: <b className="font-mono text-slate-700">{toPersianDigits(result.queryDurationMs)} ms</b>
              </span>
            )}

            <button
              type="button"
              onClick={onToggleHeatmap}
              className={`inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-[11px] font-bold border transition-colors cursor-pointer ${
                showHeatmap
                  ? 'bg-amber-100 text-amber-900 border-amber-300'
                  : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-100'
              }`}
              title="رنگ‌آمیزی حرارتی مقادیر برای تشخیص سریع نقاط تمرکز"
            >
              <Flame className={`w-3.5 h-3.5 ${showHeatmap ? 'text-amber-600' : 'text-slate-400'}`} />
              <span>نمای حرارتی</span>
            </button>

            {!effectiveFullscreen && (
              <button
                type="button"
                onClick={() => setFullscreen(true)}
                className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-[11px] font-bold bg-white border border-slate-200 hover:bg-amber-50 hover:border-amber-300 text-slate-700 cursor-pointer"
              >
                <Maximize2 className="w-3.5 h-3.5" />
                <span>تمام‌صفحه</span>
              </button>
            )}
          </div>
        </div>

        {/* Pivot Matrix Table */}
        <div
          className={`relative overflow-x-auto ${
            effectiveFullscreen ? 'flex-1 min-h-0 overflow-y-auto print:overflow-visible' : 'max-h-[65vh] overflow-y-auto'
          }`}
        >
          {isLoading && (
            <div className="absolute inset-0 bg-white/75 backdrop-blur-xs flex items-center justify-center z-20">
              <div className="flex items-center gap-2 text-xs font-bold text-amber-600 bg-white px-4 py-2 rounded-xl shadow-md border border-slate-100">
                <span className="w-2.5 h-2.5 rounded-full bg-amber-500 animate-ping" />
                در حال محاسبه ماتریس جدول محوری...
              </div>
            </div>
          )}

          {result && (
            <table className="w-full text-xs text-right border-collapse print-table">
              <thead className="sticky top-0 z-10 shadow-xs">
                {hasCrossTab ? (
                  <>
                    <tr className="bg-slate-900 text-white select-none">
                      <th
                        rowSpan={2}
                        onClick={() => handleHeaderSortClick('RowDimension')}
                        title="کلیک جهت مرتب‌سازی سطرها بر اساس عنوان"
                        className={`group/hdr py-3 px-4 font-extrabold text-[11px] border-b border-l border-slate-700 bg-slate-950 sticky right-0 z-20 min-w-[210px] ${
                          onSortChange ? 'cursor-pointer hover:bg-slate-900 transition-colors' : ''
                        }`}
                      >
                        <div className="inline-flex items-center gap-1.5">
                          <span>
                            {result.rowDimensions.length > 0
                              ? result.rowDimensions.map((d) => d.persianLabel).join(' ⟵ ')
                              : 'کل داده‌ها'}
                          </span>
                          {onSortChange && renderSortIcon(isTargetSorted('RowDimension'))}
                        </div>
                      </th>
                      {buckets.map((bucket) => {
                        const singleMeasure = measures.length === 1 ? measures[0] : null
                        const singleDir = singleMeasure
                          ? isTargetSorted('Cell', bucket.bucketKey, singleMeasure.key)
                          : null
                        return (
                          <th
                            key={bucket.bucketKey}
                            colSpan={measures.length}
                            onClick={() =>
                              singleMeasure && handleHeaderSortClick('Cell', bucket.bucketKey, singleMeasure.key)
                            }
                            title={
                              singleMeasure
                                ? 'کلیک جهت مرتب‌سازی سطرها بر اساس این ستون'
                                : 'برای مرتب‌سازی روی نام شاخص در ردیف زیرین کلیک کنید'
                            }
                            className={`group/hdr py-2.5 px-3 text-center font-bold text-[11px] border-b border-l border-slate-700 ${
                              bucket.isOtherBucket ? 'bg-slate-700 text-amber-200' : 'bg-slate-900'
                            } ${singleMeasure && onSortChange ? 'cursor-pointer hover:bg-slate-800 transition-colors' : ''}`}
                          >
                            <div className="inline-flex items-center justify-center gap-1.5">
                              <span>{bucket.displayLabel}</span>
                              {singleMeasure && onSortChange && renderSortIcon(singleDir)}
                            </div>
                          </th>
                        )
                      })}
                      <th
                        colSpan={measures.length}
                        onClick={() =>
                          measures.length === 1 && handleHeaderSortClick('RowTotal', null, measures[0].key)
                        }
                        className={`group/hdr py-2.5 px-3 text-center font-extrabold text-[11px] border-b border-slate-700 bg-amber-700 text-white ${
                          measures.length === 1 && onSortChange ? 'cursor-pointer hover:bg-amber-600 transition-colors' : ''
                        }`}
                      >
                        <div className="inline-flex items-center justify-center gap-1.5">
                          <span>جمع کل ردیف</span>
                          {measures.length === 1 &&
                            onSortChange &&
                            renderSortIcon(isTargetSorted('RowTotal', null, measures[0].key))}
                        </div>
                      </th>
                    </tr>
                    <tr className="bg-slate-800 text-slate-200 select-none">
                      {buckets.map((bucket) =>
                        measures.map((m) => {
                          const cellDir = isTargetSorted('Cell', bucket.bucketKey, m.key)
                          return (
                            <th
                              key={`${bucket.bucketKey}::${m.key}`}
                              onClick={() => handleHeaderSortClick('Cell', bucket.bucketKey, m.key)}
                              title={`مرتب‌سازی سطرها بر اساس ${bucket.displayLabel} / ${m.persianLabel}`}
                              className={`group/hdr py-2 px-3 text-center font-semibold text-[10px] border-b border-l border-slate-700 ${wrapClass} ${
                                onSortChange ? 'cursor-pointer hover:bg-slate-700/80 transition-colors' : ''
                              } ${cellDir ? 'bg-slate-700 text-amber-300 font-bold' : ''}`}
                            >
                              <div className="inline-flex items-center justify-center gap-1">
                                <span>{m.persianLabel}</span>
                                {onSortChange && renderSortIcon(cellDir)}
                              </div>
                            </th>
                          )
                        })
                      )}
                      {measures.map((m) => {
                        const rtDir = isTargetSorted('RowTotal', null, m.key)
                        return (
                          <th
                            key={`rowtotal_h::${m.key}`}
                            onClick={() => handleHeaderSortClick('RowTotal', null, m.key)}
                            title={`مرتب‌سازی سطرها بر اساس جمع کل / ${m.persianLabel}`}
                            className={`group/hdr py-2 px-3 text-center font-bold text-[10px] border-b border-slate-700 text-amber-50 ${wrapClass} ${
                              onSortChange ? 'cursor-pointer hover:bg-amber-700 transition-colors' : ''
                            } ${rtDir ? 'bg-amber-700 text-white' : 'bg-amber-800/90'}`}
                          >
                            <div className="inline-flex items-center justify-center gap-1">
                              <span>{m.persianLabel}</span>
                              {onSortChange && renderSortIcon(rtDir)}
                            </div>
                          </th>
                        )
                      })}
                    </tr>
                  </>
                ) : (
                  <tr className="bg-slate-900 text-white select-none">
                    <th
                      onClick={() => handleHeaderSortClick('RowDimension')}
                      title="کلیک جهت مرتب‌سازی سطرها بر اساس عنوان"
                      className={`group/hdr py-3 px-4 font-extrabold text-[11px] border-b border-l border-slate-700 bg-slate-950 min-w-[220px] ${
                        onSortChange ? 'cursor-pointer hover:bg-slate-900 transition-colors' : ''
                      }`}
                    >
                      <div className="inline-flex items-center gap-1.5">
                        <span>
                          {result.rowDimensions.length > 0
                            ? result.rowDimensions.map((d) => d.persianLabel).join(' ⟵ ')
                            : 'کل داده‌ها'}
                        </span>
                        {onSortChange && renderSortIcon(isTargetSorted('RowDimension'))}
                      </div>
                    </th>
                    {measures.map((m) => {
                      const rtDir = isTargetSorted('RowTotal', null, m.key)
                      return (
                        <th
                          key={m.key}
                          onClick={() => handleHeaderSortClick('RowTotal', null, m.key)}
                          title={`کلیک جهت مرتب‌سازی سطرها بر اساس ${m.persianLabel}`}
                          className={`group/hdr py-3 px-4 text-center font-bold text-[11px] border-b border-l border-slate-800 ${wrapClass} ${
                            onSortChange ? 'cursor-pointer hover:bg-slate-800/80 transition-colors' : ''
                          } ${rtDir ? 'bg-slate-800 text-amber-300' : ''}`}
                        >
                          <div className="inline-flex items-center justify-center gap-1.5">
                            <span>{m.persianLabel}</span>
                            {onSortChange && renderSortIcon(rtDir)}
                          </div>
                        </th>
                      )
                    })}
                  </tr>
                )}
              </thead>

              <tbody className="divide-y divide-slate-100">
                {visibleRows.length === 0 ? (
                  <tr>
                    <td
                      colSpan={1 + (hasCrossTab ? buckets.length * measures.length : 0) + measures.length}
                      className="py-12 text-center text-slate-400"
                    >
                      هیچ گروه داده‌ای یافت نشد.
                    </td>
                  </tr>
                ) : (
                  visibleRows.map((rowNode) => {
                    const isCollapsed = collapsedIds.has(rowNode.nodeId)
                    const paddingRightPx = 14 + rowNode.level * 22
                    return (
                      <tr
                        key={rowNode.nodeId}
                        className={`transition-colors ${
                          rowNode.isSubtotal
                            ? 'bg-slate-100/90 font-bold text-slate-900 hover:bg-amber-50/70'
                            : 'odd:bg-white even:bg-slate-50/40 text-slate-700 hover:bg-amber-50/50'
                        }`}
                      >
                        {/* Row Hierarchy Dimension Cell */}
                        <td
                          style={{ paddingRight: `${paddingRightPx}px` }}
                          className={`py-2.5 pl-4 border-l border-slate-200 sticky right-0 z-[5] ${
                            rowNode.isSubtotal ? 'bg-slate-100' : 'bg-white'
                          } ${wrapClass}`}
                        >
                          <div className="flex items-center justify-between gap-2">
                            <div className="flex items-center gap-1.5 min-w-0">
                              {rowNode.hasChildren && (
                                <button
                                  type="button"
                                  onClick={() => toggleNodeCollapse(rowNode.nodeId)}
                                  className="p-0.5 rounded hover:bg-slate-200 text-slate-600 shrink-0 cursor-pointer no-print"
                                  title={isCollapsed ? 'باز کردن زیرگروه‌ها' : 'بستن زیرگروه‌ها'}
                                >
                                  {isCollapsed ? (
                                    <ChevronLeft className="w-3.5 h-3.5" />
                                  ) : (
                                    <ChevronDown className="w-3.5 h-3.5" />
                                  )}
                                </button>
                              )}
                              <button
                                type="button"
                                onClick={() => handleCellClick(rowNode, null, measures[0])}
                                className="text-right hover:text-amber-700 hover:underline truncate cursor-pointer"
                                title="کلیک برای مشاهده رکوردهای این گروه"
                              >
                                {rowNode.value}
                                {rowNode.isSubtotal && (
                                  <span className="text-[10px] text-slate-500 font-normal mr-1.5">
                                    ({toPersianDigits(rowNode.recordCount.toLocaleString('fa-IR'))})
                                  </span>
                                )}
                              </button>
                            </div>
                            <ExternalLink className="w-3 h-3 text-slate-300 opacity-0 group-hover:opacity-100 shrink-0 no-print" />
                          </div>
                        </td>

                        {/* Cross-Tab Measure Cells */}
                        {hasCrossTab &&
                          buckets.map((bucket) =>
                            measures.map((m) => {
                              const cellKey = `${bucket.bucketKey}::${m.key}`
                              const val = rowNode.cells[cellKey]
                              const isClickable = val !== null && val !== undefined
                              return (
                                <td
                                  key={cellKey}
                                  style={getHeatmapStyle(val, m.key, rowNode.isSubtotal)}
                                  onClick={() => isClickable && handleCellClick(rowNode, bucket, m)}
                                  title={isClickable ? 'کلیک برای مشاهده جزئیات رکوردها' : undefined}
                                  className={`py-2.5 px-3 text-center border-l border-slate-100 ${wrapClass} ${
                                    isClickable ? 'cursor-pointer hover:ring-1 hover:ring-inset hover:ring-amber-400' : ''
                                  }`}
                                >
                                  {formatMetricValue(val, m)}
                                </td>
                              )
                            })
                          )}

                        {/* Row Total Cells */}
                        {measures.map((m) => {
                          const totalVal = rowNode.rowTotals[m.key]
                          const isClickable = totalVal !== null && totalVal !== undefined
                          return (
                            <td
                              key={`rt::${rowNode.nodeId}::${m.key}`}
                              style={!hasCrossTab ? getHeatmapStyle(totalVal, m.key, rowNode.isSubtotal) : undefined}
                              onClick={() => isClickable && handleCellClick(rowNode, null, m)}
                              title={isClickable ? 'کلیک برای مشاهده جزئیات این سطر' : undefined}
                              className={`py-2.5 px-3 text-center border-l border-amber-100/70 ${
                                hasCrossTab ? 'bg-amber-50/60 font-extrabold text-amber-950' : ''
                              } ${wrapClass} ${
                                isClickable ? 'cursor-pointer hover:ring-1 hover:ring-inset hover:ring-amber-500' : ''
                              }`}
                            >
                              {formatMetricValue(totalVal, m)}
                            </td>
                          )
                        })}
                      </tr>
                    )
                  })
                )}
              </tbody>

              {/* Sticky Grand Total Footer */}
              {result.rows.length > 0 && (
                <tfoot className="sticky bottom-0 z-10 shadow-[0_-2px_8px_rgba(15,23,42,0.08)]">
                  <tr className="bg-slate-200 font-black border-t-2 border-double border-slate-400 text-slate-900">
                    <td className="py-3 px-4 border-l border-slate-300 sticky right-0 z-20 bg-slate-200">
                      جمع کل نهایی
                    </td>

                    {hasCrossTab &&
                      buckets.map((bucket) =>
                        measures.map((m) => (
                          <td
                            key={`gt::${bucket.bucketKey}::${m.key}`}
                            className={`py-3 px-3 text-center border-l border-slate-300 ${wrapClass}`}
                          >
                            {formatMetricValue(result.columnTotals[`${bucket.bucketKey}::${m.key}`], m)}
                          </td>
                        ))
                      )}

                    {measures.map((m) => (
                      <td
                        key={`gt_all::${m.key}`}
                        className={`py-3 px-3 text-center border-l border-amber-300 bg-amber-100 text-amber-950 ${wrapClass}`}
                      >
                        {formatMetricValue(result.grandTotals[m.key], m)}
                      </td>
                    ))}
                  </tr>
                </tfoot>
              )}
            </table>
          )}
        </div>
      </div>
    </div>
  )
}
