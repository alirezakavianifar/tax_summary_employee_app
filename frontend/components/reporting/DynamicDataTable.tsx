'use client'

import React, { useState, useEffect, useCallback, useMemo, useRef } from 'react'
import {
  PivotFilterCondition,
  ReportColumnMetadata,
  ReportFilterParameters,
  ReportRowHighlightMode,
  ReportTableDensity,
} from '@/types/reporting'
import {
  ArrowUpDown,
  ArrowUp,
  ArrowDown,
  ChevronRight,
  ChevronLeft,
  Award,
  Eye,
  Maximize2,
  Minimize2,
  Filter,
  Monitor,
  WrapText,
  Rows3,
  Pencil,
  X,
} from 'lucide-react'
import { toPersianDigits } from '@/lib/jalali'
import { getSemanticBadgeClass, resolveTableHeaderColors } from '@/lib/constants/reportVisuals'
import { AuditorScorecardDrawer } from './AuditorScorecardDrawer'
import { ColumnFilterPopover } from './ColumnFilterPopover'

interface DynamicDataTableProps {
  columns: ReportColumnMetadata[]
  rows: Record<string, any>[]
  summaryAggregates?: Record<string, any>
  totalRowCount: number
  pageNumber: number
  pageSize: number
  totalPages: number
  sortBy?: string
  sortDescending?: boolean
  onSortChange?: (field: string) => void
  onPageChange?: (newPage: number) => void
  onPageSizeChange?: (newSize: number) => void
  onRowClick?: (row: Record<string, any>, rowNumber: number) => void
  canEditRows?: boolean
  onRowEdit?: (row: Record<string, any>, rowNumber: number) => void
  isLoading?: boolean
  emptyMessage?: string
  allowFullscreen?: boolean
  isFullscreen?: boolean
  onFullscreenChange?: (fullscreen: boolean) => void
  reportTitle?: string
  reportCode?: string
  fullscreenActions?: React.ReactNode
  fullscreenFilterPanel?: React.ReactNode
  hasActiveFilters?: boolean
  canExitOnEscape?: boolean
  density?: ReportTableDensity
  showDataBars?: boolean
  semanticBadges?: boolean
  skeletonLoading?: boolean
  rowHighlightMode?: ReportRowHighlightMode
  accentDataBarClass?: string
  tableHeaderBg?: string | null
  tableHeaderText?: string | null
  enableColumnFilters?: boolean
  pivotFilters?: PivotFilterCondition[]
  baseFilters?: ReportFilterParameters
  onPivotFiltersChange?: (next: PivotFilterCondition[]) => void
  onDirectSort?: (fieldName: string, descending: boolean) => void
}

export function DynamicDataTable({
  columns,
  rows,
  summaryAggregates,
  totalRowCount,
  pageNumber,
  pageSize,
  totalPages,
  sortBy,
  sortDescending = false,
  onSortChange,
  onPageChange,
  onPageSizeChange,
  onRowClick,
  canEditRows = false,
  onRowEdit,
  isLoading = false,
  emptyMessage = 'هیچ رکوردی منطبق با فیلترهای مشخص‌شده یافت نشد',
  allowFullscreen = true,
  isFullscreen,
  onFullscreenChange,
  reportTitle,
  reportCode,
  fullscreenActions,
  fullscreenFilterPanel,
  hasActiveFilters = false,
  canExitOnEscape = true,
  density = 'normal',
  showDataBars = false,
  semanticBadges = true,
  skeletonLoading = true,
  rowHighlightMode = 'zebra',
  accentDataBarClass = 'bg-amber-500/15',
  tableHeaderBg = null,
  tableHeaderText = null,
  enableColumnFilters = false,
  pivotFilters = [],
  baseFilters,
  onPivotFiltersChange,
  onDirectSort,
}: DynamicDataTableProps) {
  const [selectedAuditor, setSelectedAuditor] = useState<string | null>(null)
  const [openFilter, setOpenFilter] = useState<{
    column: ReportColumnMetadata
    rect: DOMRect
  } | null>(null)
  const [selectedSrsBreakdown, setSelectedSrsBreakdown] = useState<{
    breakdown: any
    rowNumber: number
  } | null>(null)
  const [internalFullscreen, setInternalFullscreen] = useState(false)
  const [isBrowserFullscreen, setIsBrowserFullscreen] = useState(false)
  const [canUseBrowserFullscreen, setCanUseBrowserFullscreen] = useState(false)
  const [showFullscreenFilters, setShowFullscreenFilters] = useState(false)
  const [singleLineCells, setSingleLineCells] = useState(false)
  const [activeDensity, setActiveDensity] = useState<ReportTableDensity>(density)
  const tableScrollRef = useRef<HTMLDivElement | null>(null)
  const topScrollRef = useRef<HTMLDivElement | null>(null)
  const tableElRef = useRef<HTMLTableElement | null>(null)
  const isSyncingScrollRef = useRef(false)
  const [tableScrollWidth, setTableScrollWidth] = useState(0)
  const [hasHorizontalOverflow, setHasHorizontalOverflow] = useState(false)
  const [canScrollLeft, setCanScrollLeft] = useState(false)
  const [canScrollRight, setCanScrollRight] = useState(false)

  const updateHorizontalScrollState = useCallback(() => {
    const el = tableScrollRef.current
    if (!el) return
    const maxScroll = Math.max(0, el.scrollWidth - el.clientWidth)
    const absLeft = Math.abs(el.scrollLeft)
    setTableScrollWidth(el.scrollWidth)
    setHasHorizontalOverflow(maxScroll > 1)
    setCanScrollRight(absLeft > 1)
    setCanScrollLeft(maxScroll - absLeft > 1)
  }, [])

  const handleTableScroll = useCallback(() => {
    const tableEl = tableScrollRef.current
    const topEl = topScrollRef.current
    if (!tableEl) return
    if (!isSyncingScrollRef.current && topEl && topEl.scrollLeft !== tableEl.scrollLeft) {
      isSyncingScrollRef.current = true
      topEl.scrollLeft = tableEl.scrollLeft
      requestAnimationFrame(() => {
        isSyncingScrollRef.current = false
      })
    }
    updateHorizontalScrollState()
  }, [updateHorizontalScrollState])

  const handleTopScroll = useCallback(() => {
    const tableEl = tableScrollRef.current
    const topEl = topScrollRef.current
    if (!tableEl || !topEl) return
    if (!isSyncingScrollRef.current && tableEl.scrollLeft !== topEl.scrollLeft) {
      isSyncingScrollRef.current = true
      tableEl.scrollLeft = topEl.scrollLeft
      requestAnimationFrame(() => {
        isSyncingScrollRef.current = false
      })
    }
    updateHorizontalScrollState()
  }, [updateHorizontalScrollState])

  const scrollHorizontallyBy = useCallback((delta: number) => {
    tableScrollRef.current?.scrollBy({ left: delta, behavior: 'smooth' })
  }, [])

  useEffect(() => {
    setActiveDensity(density)
  }, [density])

  const isControlledFullscreen = isFullscreen !== undefined
  const effectiveFullscreen = allowFullscreen && (isControlledFullscreen ? isFullscreen : internalFullscreen)

  useEffect(() => {
    updateHorizontalScrollState()
    if (typeof ResizeObserver === 'undefined') return
    const observer = new ResizeObserver(() => {
      updateHorizontalScrollState()
    })
    if (tableScrollRef.current) observer.observe(tableScrollRef.current)
    if (tableElRef.current) observer.observe(tableElRef.current)
    return () => observer.disconnect()
  }, [updateHorizontalScrollState, columns.length, rows.length, activeDensity, effectiveFullscreen, singleLineCells])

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
    const handleFsChange = () => {
      setIsBrowserFullscreen(Boolean(document.fullscreenElement))
    }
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
      if (selectedAuditor || openFilter || !canExitOnEscape) return
      setFullscreen(false)
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [effectiveFullscreen, selectedAuditor, openFilter, canExitOnEscape, setFullscreen])

  const toggleBrowserFullscreen = async () => {
    if (typeof document === 'undefined') return
    try {
      if (document.fullscreenElement) {
        await document.exitFullscreen()
      } else if (document.documentElement?.requestFullscreen) {
        await document.documentElement.requestFullscreen()
      }
    } catch {
      // Ignore fullscreen API permission denials
    }
  }

  const pivotFilterMap = useMemo(() => {
    const map = new Map<string, PivotFilterCondition>()
    ;(pivotFilters || []).forEach((pf) => {
      if (pf.fieldName) map.set(pf.fieldName.toLowerCase(), pf)
    })
    return map
  }, [pivotFilters])

  const canShowColumnFilter = Boolean(enableColumnFilters && reportCode && onPivotFiltersChange)

  const handleApplyColumnFilter = useCallback(
    (fieldName: string, condition: PivotFilterCondition | null) => {
      if (!onPivotFiltersChange) return
      const others = (pivotFilters || []).filter(
        (pf) => pf.fieldName.toLowerCase() !== fieldName.toLowerCase()
      )
      onPivotFiltersChange(condition ? [...others, condition] : others)
    },
    [pivotFilters, onPivotFiltersChange]
  )

  const visibleColumns = columns.filter(
    (c) => c.isVisible !== false && c.fieldName !== '_srsBreakdown'
  )

  const isNonGroupedDigitsField = (col: ReportColumnMetadata, val?: any) => {
    const dt = col.dataType?.toLowerCase()
    if (dt === 'year' || dt === 'id' || dt === 'code') return true
    const fn = col.fieldName?.toLowerCase() || ''
    const lbl = col.persianLabel || ''
    if (
      fn === 'id' ||
      fn.endsWith('id') ||
      fn.includes('code') ||
      fn.includes('tin') ||
      fn.includes('year') ||
      fn.includes('fiscal') ||
      fn.includes('period') ||
      fn.includes('tracking') ||
      fn.includes('personnel') ||
      lbl.includes('شناسه') ||
      lbl.includes('سال') ||
      lbl.includes('کد') ||
      lbl.includes('تین') ||
      lbl.includes('دوره')
    ) {
      return true
    }
    if (typeof val === 'number' && Number.isInteger(val) && ((val >= 1300 && val <= 1450) || (val >= 1900 && val <= 2050))) {
      return true
    }
    if (typeof val === 'string' && /^(13\d{2}|14\d{2}|19\d{2}|20\d{2})$/.test(val.trim())) {
      return true
    }
    return false
  }

  const formatPlainDigits = (val: any) => {
    const cleanStr = String(val).replace(/[,،٬\s]/g, '')
    return toPersianDigits(cleanStr)
  }

  const isAuditorField = (col: ReportColumnMetadata) => {
    const fn = col.fieldName?.toLowerCase() || ''
    const lbl = col.persianLabel || ''
    return (
      fn === 'auditorname' ||
      fn === 'seniorauditorname' ||
      fn.includes('auditor') ||
      lbl.includes('نام حسابرس') ||
      lbl.includes('حسابرس مسئول') ||
      lbl.includes('حسابرس مسوول')
    )
  }

  const formatCellValue = (val: any, col: ReportColumnMetadata) => {
    if (val === null || val === undefined || val === '') {
      return <span className="text-slate-300">-</span>
    }

    switch (col.dataType?.toLowerCase()) {
      case 'year':
      case 'id':
      case 'code':
        return (
          <span className="font-mono font-semibold text-slate-700" dir="ltr">
            {formatPlainDigits(val)}
          </span>
        )

      case 'currency': {
        const numVal = typeof val === 'number' ? val : Number(val)
        return (
          <span className="font-mono font-bold text-slate-800" dir="ltr">
            {Number.isFinite(numVal) ? numVal.toLocaleString('fa-IR') : String(val)}
          </span>
        )
      }

      case 'number': {
        if (isNonGroupedDigitsField(col, val)) {
          return (
            <span className="font-mono font-semibold text-slate-700" dir="ltr">
              {formatPlainDigits(val)}
            </span>
          )
        }
        const numVal = typeof val === 'number' ? val : Number(val)
        return (
          <span className="font-mono font-semibold text-slate-700" dir="ltr">
            {Number.isFinite(numVal) ? numVal.toLocaleString('fa-IR') : String(val)}
          </span>
        )
      }

      case 'badge': {
        const badgeColors = semanticBadges
          ? getSemanticBadgeClass(String(val))
          : 'bg-amber-50 text-amber-800 border-amber-200'
        return (
          <span className={`inline-block px-2 py-0.5 text-[10px] font-bold rounded-md border ${badgeColors}`}>
            {String(val)}
          </span>
        )
      }

      case 'date':
        return <span className="font-mono text-slate-600 text-[11px]">{String(val)}</span>

      default:
        if (isNonGroupedDigitsField(col, val)) {
          return (
            <span className="font-mono font-semibold text-slate-700" dir="ltr">
              {formatPlainDigits(val)}
            </span>
          )
        }
        if (isAuditorField(col) && typeof val === 'string' && val.trim().length > 1) {
          return (
            <button
              type="button"
              onClick={() => setSelectedAuditor(val.trim())}
              className="inline-flex items-center gap-1.5 text-amber-700 hover:text-amber-900 font-bold hover:underline cursor-pointer group py-0.5 px-1.5 rounded-lg hover:bg-amber-100/60 transition-colors"
              title="مشاهده کارنامه ۳۶۰ درجه و شاخص‌های عملکرد حسابرس"
            >
              <Award className="w-3.5 h-3.5 text-amber-500 group-hover:scale-110 transition-transform" />
              <span>{String(val)}</span>
            </button>
          )
        }
        return <span className="text-slate-700">{String(val)}</span>
    }
  }

  const getAlignmentClass = (alignment?: string) => {
    switch (alignment?.toLowerCase()) {
      case 'left':
        return 'text-left'
      case 'center':
        return 'text-center'
      default:
        return 'text-right'
    }
  }

  const wrapClass = effectiveFullscreen && singleLineCells ? 'whitespace-nowrap' : ''

  const columnMaxMap = useMemo(() => {
    const map: Record<string, number> = {}
    if (!showDataBars || rows.length === 0) return map
    for (const col of visibleColumns) {
      const dt = col.dataType?.toLowerCase()
      if (dt !== 'currency' && dt !== 'number') continue
      if (dt === 'number' && isNonGroupedDigitsField(col)) continue
      let maxVal = 0
      for (const row of rows) {
        const raw = row[col.fieldName]
        const num = typeof raw === 'number' ? raw : Number(raw)
        if (Number.isFinite(num)) {
          const abs = Math.abs(num)
          if (abs > maxVal) maxVal = abs
        }
      }
      if (maxVal > 0) map[col.fieldName] = maxVal
    }
    return map
  }, [showDataBars, rows, visibleColumns])

  const cellPadClass =
    activeDensity === 'compact'
      ? 'py-1.5 px-3 text-[11px]'
      : activeDensity === 'comfortable'
      ? 'py-3.5 px-4 text-xs'
      : 'py-2.5 px-4 text-xs'

  const rowClass = (() => {
    switch (rowHighlightMode) {
      case 'clean':
        return 'bg-white hover:bg-amber-50/35'
      case 'spotlight':
        return 'odd:bg-white even:bg-slate-50/40 hover:bg-amber-50/60 hover:shadow-[inset_3px_0_0_0_#d97706]'
      default:
        return 'hover:bg-amber-50/40 odd:bg-white even:bg-slate-50/50'
    }
  })()

  const cycleDensity = () => {
    setActiveDensity((prev) =>
      prev === 'compact' ? 'normal' : prev === 'normal' ? 'comfortable' : 'compact'
    )
  }

  const densityLabel =
    activeDensity === 'compact' ? 'فشرده' : activeDensity === 'comfortable' ? 'باز' : 'متعادل'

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
                {reportTitle || 'نمای تمام‌صفحه جدول گزارش'}
              </h2>
              {reportCode && (
                <span className="font-mono text-[11px] font-bold px-2 py-0.5 rounded-md bg-slate-800 text-amber-300 border border-slate-700 shrink-0">
                  {reportCode}
                </span>
              )}
              <span className="hidden sm:inline-flex items-center text-[11px] font-semibold text-slate-300 bg-slate-800/80 px-2 py-0.5 rounded-md shrink-0">
                {toPersianDigits(totalRowCount.toLocaleString('fa-IR'))} رکورد
              </span>
            </div>

            <div className="flex items-center gap-1.5 sm:gap-2 flex-wrap shrink-0">
              {fullscreenFilterPanel && (
                <button
                  type="button"
                  onClick={() => setShowFullscreenFilters((prev) => !prev)}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                    showFullscreenFilters || hasActiveFilters
                      ? 'bg-amber-500 text-slate-950 border-amber-400 hover:bg-amber-400'
                      : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                  }`}
                  title="نمایش یا مخفی‌سازی فیلترهای گزارش"
                >
                  <Filter className="w-3.5 h-3.5" />
                  <span>فیلترها</span>
                  {hasActiveFilters && !showFullscreenFilters && (
                    <span className="w-1.5 h-1.5 rounded-full bg-slate-950" />
                  )}
                </button>
              )}

              <button
                type="button"
                onClick={() => setSingleLineCells((prev) => !prev)}
                className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                  singleLineCells
                    ? 'bg-sky-500/20 text-sky-300 border-sky-400/40 hover:bg-sky-500/30'
                    : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                }`}
                title={singleLineCells ? 'بازگشت به نمایش چندخطی سلول‌ها' : 'نمایش تک‌خطی بدون شکست خط'}
              >
                <WrapText className="w-3.5 h-3.5" />
                <span className="hidden md:inline">
                  {singleLineCells ? 'چندخطی' : 'تک‌خطی'}
                </span>
              </button>

              {fullscreenActions}

              {canUseBrowserFullscreen && (
                <button
                  type="button"
                  onClick={toggleBrowserFullscreen}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                    isBrowserFullscreen
                      ? 'bg-emerald-500/20 text-emerald-300 border-emerald-400/40 hover:bg-emerald-500/30'
                      : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                  }`}
                  title={isBrowserFullscreen ? 'خروج از تمام‌صفحه مرورگر' : 'تمام‌صفحه واقعی مرورگر (حذف نوار مرورگر)'}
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
                className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-rose-600 hover:bg-rose-500 text-white transition-colors cursor-pointer"
                title="خروج از حالت تمام‌صفحه (Esc)"
              >
                <Minimize2 className="w-3.5 h-3.5" />
                <span>خروج</span>
                <kbd className="hidden sm:inline-block text-[10px] font-mono bg-rose-700/80 px-1.5 py-0.5 rounded text-rose-100">
                  Esc
                </kbd>
              </button>
            </div>
          </div>
        )}

        {/* Collapsible Filter Panel inside Fullscreen */}
        {effectiveFullscreen && showFullscreenFilters && fullscreenFilterPanel && (
          <div className="px-4 pt-3 pb-1 bg-slate-50 border-b border-slate-200 max-h-[42vh] overflow-y-auto shrink-0 no-print">
            {fullscreenFilterPanel}
          </div>
        )}

        {/* Synced Top Horizontal Scrollbar (shown only when table overflows horizontally) */}
        {hasHorizontalOverflow && (
          <div
            ref={topScrollRef}
            onScroll={handleTopScroll}
            className="overflow-x-auto overflow-y-hidden h-3 bg-slate-50 border-b border-slate-200/80 shrink-0 no-print"
            aria-label="اسکرول افقی بالای جدول"
          >
            <div style={{ width: tableScrollWidth, height: 1 }} />
          </div>
        )}

        {/* Table Container */}
        <div
          className={`relative ${
            effectiveFullscreen
              ? 'flex-1 min-h-0 flex flex-col'
              : ''
          }`}
        >
          {hasHorizontalOverflow && canScrollLeft && (
            <button
              type="button"
              onClick={() => scrollHorizontallyBy(-320)}
              className="hidden sm:inline-flex items-center justify-center w-8 h-8 rounded-full bg-white/90 hover:bg-amber-50 text-slate-700 hover:text-amber-700 border border-slate-200 shadow-md backdrop-blur-xs absolute left-2 top-1/2 -translate-y-1/2 z-20 transition-all cursor-pointer no-print"
              title="مشاهده ستون‌های سمت چپ"
              aria-label="اسکرول به چپ"
            >
              <ChevronLeft className="w-4 h-4" />
            </button>
          )}
          {hasHorizontalOverflow && canScrollRight && (
            <button
              type="button"
              onClick={() => scrollHorizontallyBy(320)}
              className="hidden sm:inline-flex items-center justify-center w-8 h-8 rounded-full bg-white/90 hover:bg-amber-50 text-slate-700 hover:text-amber-700 border border-slate-200 shadow-md backdrop-blur-xs absolute right-2 top-1/2 -translate-y-1/2 z-20 transition-all cursor-pointer no-print"
              title="مشاهده ستون‌های سمت راست"
              aria-label="اسکرول به راست"
            >
              <ChevronRight className="w-4 h-4" />
            </button>
          )}

          <div
            ref={tableScrollRef}
            onScroll={handleTableScroll}
            className={`relative overflow-x-auto overflow-y-auto print:max-h-none print:overflow-visible ${
              effectiveFullscreen
                ? 'flex-1 min-h-0'
                : 'min-h-[300px] max-h-[calc(100vh-220px)]'
            }`}
          >
          {isLoading && (rows.length > 0 || !skeletonLoading) && (
            <div className="absolute inset-0 bg-white/70 backdrop-blur-xs flex items-center justify-center z-20">
              <div className="flex items-center gap-2 text-xs font-bold text-amber-600 bg-white px-4 py-2 rounded-xl shadow-md border border-slate-100">
                <span className="w-2.5 h-2.5 rounded-full bg-amber-500 animate-ping" />
                در حال فراخوانی داده‌ها...
              </div>
            </div>
          )}

          {canShowColumnFilter && pivotFilters.length > 0 && (
            <div className="px-3.5 py-2 bg-amber-50/60 border-b border-amber-200/70 flex items-center justify-between gap-2 flex-wrap no-print">
              <div className="flex items-center gap-1.5 flex-wrap">
                <span className="inline-flex items-center gap-1 text-[11px] font-extrabold text-amber-900 ml-1">
                  <Filter className="w-3.5 h-3.5 text-amber-600" />
                  <span>فیلترهای ستون:</span>
                </span>
                {pivotFilters.map((pf) => {
                  const colMeta = columns.find(
                    (c) => c.fieldName.toLowerCase() === pf.fieldName.toLowerCase()
                  )
                  const label = colMeta?.persianLabel || pf.fieldName
                  const summary =
                    pf.selectedValues.length === 1
                      ? pf.selectedValues[0]
                      : `${toPersianDigits(pf.selectedValues.length)} مقدار`
                  return (
                    <span
                      key={pf.fieldName}
                      className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full bg-white border border-amber-300 text-[11px] text-slate-800 shadow-2xs"
                    >
                      <span className="font-bold text-amber-800">{label}:</span>
                      <span className="max-w-[160px] truncate">{summary}</span>
                      <button
                        type="button"
                        onClick={() => handleApplyColumnFilter(pf.fieldName, null)}
                        className="text-slate-400 hover:text-rose-600 transition-colors cursor-pointer"
                        title={`حذف فیلتر ${label}`}
                      >
                        <X className="w-3 h-3" />
                      </button>
                    </span>
                  )
                })}
              </div>
              <button
                type="button"
                onClick={() => onPivotFiltersChange?.([])}
                className="text-[11px] font-bold text-rose-600 hover:text-rose-800 hover:underline cursor-pointer shrink-0"
              >
                پاک کردن همه
              </button>
            </div>
          )}

          <table ref={tableElRef} className="w-full text-xs text-right border-collapse print-table">
          {(() => {
            const headerColors = resolveTableHeaderColors(tableHeaderBg, tableHeaderText)
            const headerStyle: React.CSSProperties = {
              backgroundColor: headerColors.bg,
              color: headerColors.text,
              borderBottomColor: headerColors.border,
            }
            const hoverClass = headerColors.isLight
              ? 'cursor-pointer hover:bg-black/5 transition-colors'
              : 'cursor-pointer hover:bg-white/10 transition-colors'

            return (
              <thead className="sticky top-0 z-10 shadow-xs print:static">
                <tr className="select-none" style={headerStyle}>
                  <th
                    style={{ ...headerStyle, color: headerColors.mutedIcon }}
                    className="py-3 px-3.5 text-center font-bold text-[11px] w-12 border-b whitespace-nowrap"
                  >
                    #
                  </th>
                  {visibleColumns.map((col) => {
                    const isCurrentSort = sortBy?.toLowerCase() === col.fieldName.toLowerCase()
                    const activeColFilter = pivotFilterMap.get(col.fieldName.toLowerCase())
                    const isFiltered = Boolean(activeColFilter && activeColFilter.selectedValues.length > 0)
                    const isPopoverOpen =
                      openFilter?.column.fieldName.toLowerCase() === col.fieldName.toLowerCase()
                    return (
                      <th
                        key={col.fieldName}
                        style={headerStyle}
                        onClick={() => col.isSortable !== false && onSortChange && onSortChange(col.fieldName)}
                        className={`py-3 px-3 font-bold text-[11px] border-b ${wrapClass} ${getAlignmentClass(
                          col.alignment
                        )} ${col.isSortable !== false && onSortChange ? hoverClass : ''}`}
                      >
                        <div className={`inline-flex items-center gap-1.5 ${getAlignmentClass(col.alignment)}`}>
                          <span>{col.persianLabel}</span>
                          <span className="inline-flex items-center gap-0.5 shrink-0 no-print">
                            {col.isSortable !== false && onSortChange && (
                              <span style={{ color: headerColors.mutedIcon }}>
                                {isCurrentSort ? (
                                  sortDescending ? (
                                    <ArrowDown className="w-3.5 h-3.5 text-amber-400" />
                                  ) : (
                                    <ArrowUp className="w-3.5 h-3.5 text-amber-400" />
                                  )
                                ) : (
                                  <ArrowUpDown className="w-3 h-3 opacity-60 hover:opacity-100" />
                                )}
                              </span>
                            )}
                            {canShowColumnFilter && (
                              <button
                                type="button"
                                onClick={(e) => {
                                  e.stopPropagation()
                                  const rect = e.currentTarget.getBoundingClientRect()
                                  setOpenFilter((prev) =>
                                    prev?.column.fieldName.toLowerCase() === col.fieldName.toLowerCase()
                                      ? null
                                      : { column: col, rect }
                                  )
                                }}
                                style={isFiltered || isPopoverOpen ? undefined : { color: headerColors.mutedIcon }}
                                className={`p-1 rounded-md transition-colors cursor-pointer ${
                                  isFiltered || isPopoverOpen
                                    ? 'bg-amber-500/25 text-amber-500 ring-1 ring-amber-400/60'
                                    : 'opacity-70 hover:opacity-100 hover:bg-black/10'
                                }`}
                                title={
                                  isFiltered
                                    ? `فیلتر فعال (${toPersianDigits(activeColFilter!.selectedValues.length)} مقدار) — کلیک برای ویرایش`
                                    : `فیلتر ستون ${col.persianLabel}`
                                }
                                aria-label={`فیلتر ستون ${col.persianLabel}`}
                              >
                                <Filter className="w-3 h-3" />
                              </button>
                            )}
                          </span>
                        </div>
                      </th>
                    )
                  })}
                </tr>
              </thead>
            )
          })()}

            <tbody className="divide-y divide-slate-100">
              {isLoading && rows.length === 0 && skeletonLoading ? (
                Array.from({ length: 6 }).map((_, sIdx) => (
                  <tr key={`skel-${sIdx}`} className="bg-white">
                    <td className={`${cellPadClass} text-center`}>
                      <div className="h-3 w-5 mx-auto rounded bg-slate-200/80 animate-pulse" />
                    </td>
                    {visibleColumns.map((col, cIdx) => (
                      <td key={`skel-${sIdx}-${col.fieldName}`} className={cellPadClass}>
                        <div
                          className="h-3 rounded bg-slate-200/75 animate-pulse"
                          style={{
                            width: `${55 + ((sIdx * 17 + cIdx * 23) % 35)}%`,
                            animationDelay: `${sIdx * 60}ms`,
                          }}
                        />
                      </td>
                    ))}
                  </tr>
                ))
              ) : rows.length === 0 ? (
                <tr>
                  <td colSpan={visibleColumns.length + 1} className="py-12 text-center text-slate-400">
                    {emptyMessage}
                  </td>
                </tr>
              ) : (
                rows.map((row, rIdx) => {
                  const rowNumber = (pageNumber - 1) * pageSize + rIdx + 1
                  return (
                    <tr
                      key={rIdx}
                      onClick={(e) => {
                        if (!onRowClick) return
                        const target = e.target as HTMLElement
                        if (target.closest('button, a, input, select')) return
                        onRowClick(row, rowNumber)
                      }}
                      className={`transition-colors ${rowClass} ${
                        onRowClick ? 'cursor-pointer' : ''
                      }`}
                    >
                      <td className={`${cellPadClass} text-center font-mono text-[11px] text-slate-400 whitespace-nowrap`}>
                        <div className="inline-flex items-center justify-center gap-1">
                          <span>{rowNumber}</span>
                          {onRowClick && (
                            <button
                              type="button"
                              onClick={() => onRowClick(row, rowNumber)}
                              title="مشاهده جزئیات کامل رکورد"
                              className="p-0.5 rounded text-slate-400 hover:text-amber-700 hover:bg-amber-100/70 transition-colors no-print cursor-pointer"
                            >
                              <Eye className="w-3 h-3" />
                            </button>
                          )}
                          {canEditRows && onRowEdit && (
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation()
                                onRowEdit(row, rowNumber)
                              }}
                              title="ویرایش مقادیر سطر"
                              className="p-0.5 rounded text-slate-400 hover:text-emerald-700 hover:bg-emerald-100/70 transition-colors no-print cursor-pointer"
                            >
                              <Pencil className="w-3 h-3" />
                            </button>
                          )}
                        </div>
                      </td>
                      {visibleColumns.map((col) => {
                        const maxVal = columnMaxMap[col.fieldName]
                        const rawVal = row[col.fieldName]
                        const numVal = typeof rawVal === 'number' ? rawVal : Number(rawVal)
                        const barWidthPct =
                          maxVal && Number.isFinite(numVal)
                            ? Math.min(100, Math.max(4, Math.round((Math.abs(numVal) / maxVal) * 100)))
                            : 0
                        return (
                          <td
                            key={col.fieldName}
                            className={`relative ${cellPadClass} ${wrapClass} ${getAlignmentClass(col.alignment)}`}
                          >
                            {barWidthPct > 0 && (
                              <span
                                aria-hidden="true"
                                className={`absolute inset-y-1 end-1 rounded-md pointer-events-none transition-all duration-300 no-print ${accentDataBarClass}`}
                                style={{ width: `${barWidthPct * 0.85}%` }}
                              />
                            )}
                            <span className="relative z-[1]">
                              {col.fieldName === '_srsTotalPoints' ? (() => {
                                const pts = Number(rawVal ?? 0)
                                const bd = row['_srsBreakdown']
                                const isPos = pts > 0
                                const isNeg = pts < 0
                                const badgeClass = isPos
                                  ? 'bg-emerald-50 text-emerald-700 border-emerald-200 hover:bg-emerald-100'
                                  : isNeg
                                  ? 'bg-rose-50 text-rose-700 border-rose-200 hover:bg-rose-100'
                                  : 'bg-slate-100 text-slate-500 border-slate-200 hover:bg-slate-200'
                                const label = isPos
                                  ? `+${toPersianDigits(pts.toFixed(1))}`
                                  : toPersianDigits(pts.toFixed(1))
                                return (
                                  <button
                                    type="button"
                                    onClick={(e) => {
                                      e.stopPropagation()
                                      if (bd) {
                                        setSelectedSrsBreakdown({ breakdown: bd, rowNumber })
                                      }
                                    }}
                                    className={`inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-extrabold border transition-colors cursor-pointer tabular-nums ${badgeClass}`}
                                    title={bd ? 'مشاهده جزئیات امتیاز این ردیف (SRS)' : 'امتیاز صفر'}
                                  >
                                    <Award className="w-3 h-3 shrink-0" />
                                    <span dir="ltr">{label}</span>
                                  </button>
                                )
                              })() : (
                                formatCellValue(rawVal, col)
                              )}
                            </span>
                          </td>
                        )
                      })}
                    </tr>
                  )
                })
              )}
            </tbody>

            {/* Sticky Total Summary Aggregate Row */}
            {rows.length > 0 && summaryAggregates && Object.keys(summaryAggregates).length > 0 && (
              <tfoot className="sticky bottom-0 z-10 shadow-[0_-2px_8px_rgba(15,23,42,0.08)] print:static">
                <tr className="bg-slate-100 font-bold border-t-2 border-double border-slate-300 text-slate-900">
                  <td className="py-3 px-3.5 text-center text-amber-700 whitespace-nowrap">∑</td>
                  {visibleColumns.map((col, idx) => {
                    const aggregateVal = summaryAggregates[col.fieldName]
                    return (
                      <td
                        key={col.fieldName}
                        className={`py-3 px-4 text-xs ${wrapClass} ${getAlignmentClass(col.alignment)}`}
                      >
                        {idx === 0 && !aggregateVal ? (
                          <span className="text-slate-800 font-extrabold">جمع کل</span>
                        ) : aggregateVal !== undefined ? (
                          formatCellValue(aggregateVal, col)
                        ) : (
                          <span className="text-slate-300">-</span>
                        )}
                      </td>
                    )
                  })}
                </tr>
              </tfoot>
            )}
          </table>
          </div>
        </div>

        {/* Pagination & Row Count Footer */}
        <div className="flex items-center justify-between flex-wrap gap-3 px-5 py-3.5 bg-slate-50/90 border-t border-slate-200/80 text-xs text-slate-600 shrink-0 no-print">
          <div className="flex items-center gap-2">
            <span>نمایش ردیف‌های</span>
            <span className="font-mono font-bold text-slate-800">
              {totalRowCount > 0 ? (pageNumber - 1) * pageSize + 1 : 0}
            </span>
            <span>تا</span>
            <span className="font-mono font-bold text-slate-800">
              {Math.min(pageNumber * pageSize, totalRowCount)}
            </span>
            <span>از مجموع</span>
            <span className="font-mono font-bold text-amber-700">{totalRowCount.toLocaleString('fa-IR')}</span>
            <span>رکورد</span>
          </div>

          <div className="flex items-center gap-3 sm:gap-4 flex-wrap">
            {onPageSizeChange && (
              <div className="flex items-center gap-1.5">
                <span>تعداد در صفحه:</span>
                <select
                  value={pageSize}
                  onChange={(e) => onPageSizeChange(Number(e.target.value))}
                  className="bg-white border border-slate-200 rounded-lg px-2 py-1 text-xs focus:outline-none focus:ring-1 focus:ring-amber-500"
                >
                  <option value={15}>۱۵</option>
                  <option value={30}>۳۰</option>
                  <option value={50}>۵۰</option>
                  <option value={100}>۱۰۰</option>
                </select>
              </div>
            )}

            {onPageChange && totalPages > 1 && (
              <div className="flex items-center gap-1" dir="ltr">
                <button
                  type="button"
                  disabled={pageNumber <= 1}
                  onClick={() => onPageChange(pageNumber - 1)}
                  className="p-1.5 rounded-lg border border-slate-200 bg-white text-slate-600 hover:bg-slate-100 disabled:opacity-30 disabled:cursor-not-allowed cursor-pointer"
                  title="صفحه قبل"
                >
                  <ChevronLeft className="w-4 h-4" />
                </button>

                <span className="px-2 font-mono font-bold text-slate-700">
                  {pageNumber} / {totalPages}
                </span>

                <button
                  type="button"
                  disabled={pageNumber >= totalPages}
                  onClick={() => onPageChange(pageNumber + 1)}
                  className="p-1.5 rounded-lg border border-slate-200 bg-white text-slate-600 hover:bg-slate-100 disabled:opacity-30 disabled:cursor-not-allowed cursor-pointer"
                  title="صفحه بعد"
                >
                  <ChevronRight className="w-4 h-4" />
                </button>
              </div>
            )}

            <button
              type="button"
              onClick={cycleDensity}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg border border-slate-200 bg-white text-slate-600 hover:bg-slate-100 font-bold transition-colors cursor-pointer"
              title="تغییر تراکم ردیف‌های جدول"
            >
              <Rows3 className="w-3.5 h-3.5" />
              <span>تراکم: {densityLabel}</span>
            </button>

            {allowFullscreen && !effectiveFullscreen && (
              <button
                type="button"
                onClick={() => setFullscreen(true)}
                className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg border border-slate-200 bg-white text-slate-700 hover:bg-amber-50 hover:text-amber-800 hover:border-amber-300 font-bold transition-colors cursor-pointer shadow-2xs"
                title="نمایش تمام‌صفحه جدول"
              >
                <Maximize2 className="w-3.5 h-3.5" />
                <span>تمام‌صفحه</span>
              </button>
            )}
          </div>
        </div>

        {/* Auditor 360 Scorecard Drawer */}
        {selectedAuditor && (
          <AuditorScorecardDrawer
            auditorName={selectedAuditor}
            onClose={() => setSelectedAuditor(null)}
          />
        )}

        {/* Per-Row SRS Transparency Breakdown Modal */}
        {selectedSrsBreakdown && (
          <div
            className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 backdrop-blur-xs p-4"
            onClick={() => setSelectedSrsBreakdown(null)}
          >
            <div
              className="bg-white rounded-2xl border border-slate-200 shadow-2xl max-w-lg w-full overflow-hidden"
              onClick={(e) => e.stopPropagation()}
            >
              <div className="px-5 py-3.5 bg-slate-900 text-white flex items-center justify-between gap-2">
                <div className="flex items-center gap-2">
                  <Award className="w-4 h-4 text-amber-400" />
                  <div>
                    <h4 className="text-sm font-extrabold">
                      جزئیات امتیاز SRS ردیف {toPersianDigits(selectedSrsBreakdown.rowNumber)}
                    </h4>
                    <p className="text-[11px] text-slate-300">
                      دسته مالیاتی: {selectedSrsBreakdown.breakdown.categoryLabel || selectedSrsBreakdown.breakdown.categoryCode}
                    </p>
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => setSelectedSrsBreakdown(null)}
                  className="p-1.5 rounded-lg hover:bg-slate-800 text-slate-300 hover:text-white transition-colors"
                >
                  <X className="w-4 h-4" />
                </button>
              </div>

              <div className="p-4 max-h-[60vh] overflow-y-auto">
                {(!selectedSrsBreakdown.breakdown.indicators ||
                  selectedSrsBreakdown.breakdown.indicators.length === 0) ? (
                  <div className="py-8 text-center text-xs text-slate-500">
                    هیچ شاخصی از بخشنامه SRS برای این پرونده فعال نشده است.
                  </div>
                ) : (
                  <div className="space-y-2">
                    {selectedSrsBreakdown.breakdown.indicators.map((ind: any, idx: number) => {
                      const pts = Number(ind.points ?? 0)
                      const ded = Number(ind.deductionPoints ?? 0)
                      return (
                        <div
                          key={`${ind.indicatorCode}-${idx}`}
                          className="p-2.5 rounded-xl border border-slate-200 bg-slate-50/70 flex items-start justify-between gap-3 text-xs"
                        >
                          <div className="min-w-0">
                            <div className="font-bold text-slate-800">{ind.indicatorTitle}</div>
                            <div className="text-[11px] text-slate-500 mt-0.5 flex flex-wrap gap-x-2">
                              <span>ضریب: {toPersianDigits(ind.weight)}</span>
                              {ind.actualDays != null && ind.allowedDays != null && (
                                <span>
                                  مدت: {toPersianDigits(ind.actualDays)} / مجاز: {toPersianDigits(ind.allowedDays)} روز
                                </span>
                              )}
                              {ind.delayDays != null && ind.delayDays > 0 && (
                                <span className="text-rose-600 font-semibold">
                                  تأخیر: {toPersianDigits(ind.delayDays)} روز
                                </span>
                              )}
                            </div>
                          </div>
                          <div className="text-left shrink-0 tabular-nums">
                            <div
                              dir="ltr"
                              className={`font-extrabold ${
                                pts < 0 || ind.isNegative
                                  ? 'text-rose-600'
                                  : pts > 0
                                  ? 'text-emerald-700'
                                  : 'text-slate-600'
                              }`}
                            >
                              {pts > 0 && !ind.isNegative
                                ? `+${toPersianDigits(Number.isInteger(pts * 10) ? pts.toFixed(1) : pts.toFixed(2))}`
                                : toPersianDigits(Number.isInteger(pts * 10) ? pts.toFixed(1) : pts.toFixed(2))}
                            </div>
                            {ded > 0 && (
                              <div dir="ltr" className="text-[10px] font-bold text-rose-600">
                                جریمه تأخیر: -{toPersianDigits(ded.toFixed(2))}
                              </div>
                            )}
                          </div>
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>

              <div className="px-5 py-3 bg-slate-100 border-t border-slate-200 flex items-center justify-between text-xs">
                <div className="flex items-center gap-3">
                  <span className="text-emerald-700 font-bold">
                    مثبت: +{toPersianDigits(Number.isInteger(Number(selectedSrsBreakdown.breakdown.positivePoints ?? 0) * 10) ? Number(selectedSrsBreakdown.breakdown.positivePoints ?? 0).toFixed(1) : Number(selectedSrsBreakdown.breakdown.positivePoints ?? 0).toFixed(2))}
                  </span>
                  <span className="text-rose-600 font-bold">
                    کسورات: -{toPersianDigits(Number.isInteger(Number(selectedSrsBreakdown.breakdown.deductionPoints ?? 0) * 10) ? Number(selectedSrsBreakdown.breakdown.deductionPoints ?? 0).toFixed(1) : Number(selectedSrsBreakdown.breakdown.deductionPoints ?? 0).toFixed(2))}
                  </span>
                </div>
                <div className="font-extrabold text-slate-900">
                  خالص ردیف:{' '}
                  <span
                    dir="ltr"
                    className={
                      Number(selectedSrsBreakdown.breakdown.netPoints ?? 0) > 0
                        ? 'text-emerald-700'
                        : Number(selectedSrsBreakdown.breakdown.netPoints ?? 0) < 0
                        ? 'text-rose-600'
                        : 'text-slate-700'
                    }
                  >
                    {Number(selectedSrsBreakdown.breakdown.netPoints ?? 0) > 0 ? '+' : ''}
                    {toPersianDigits(Number.isInteger(Number(selectedSrsBreakdown.breakdown.netPoints ?? 0) * 10) ? Number(selectedSrsBreakdown.breakdown.netPoints ?? 0).toFixed(1) : Number(selectedSrsBreakdown.breakdown.netPoints ?? 0).toFixed(2))}
                  </span>
                </div>
              </div>
            </div>
          </div>
        )}

        {/* Excel-like Column Filter Popover */}
        {openFilter && reportCode && onPivotFiltersChange && (
          <ColumnFilterPopover
            reportCode={reportCode}
            column={openFilter.column}
            anchorRect={openFilter.rect}
            baseFilters={baseFilters}
            activeCondition={pivotFilterMap.get(openFilter.column.fieldName.toLowerCase())}
            sortBy={sortBy}
            sortDescending={sortDescending}
            onDirectSort={onDirectSort}
            onApply={(condition) => handleApplyColumnFilter(openFilter.column.fieldName, condition)}
            onClose={() => setOpenFilter(null)}
          />
        )}
      </div>
    </div>
  )
}
