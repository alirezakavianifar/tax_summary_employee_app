'use client'

import React, { useState, useEffect, useRef, useMemo } from 'react'
import { createPortal } from 'react-dom'
import {
  ArrowDown,
  ArrowUp,
  Check,
  Loader2,
  Search,
  Trash2,
  X,
} from 'lucide-react'
import {
  PivotFilterCondition,
  ReportColumnMetadata,
  ReportFilterParameters,
} from '@/types/reporting'
import { reportingApi } from '@/lib/api/reporting'
import { toPersianDigits } from '@/lib/jalali'

const EMPTY_VALUE_LABEL = '(خالی)'
const MAX_FETCH_VALUES = 200

interface ColumnFilterPopoverProps {
  reportCode: string
  column: ReportColumnMetadata
  anchorRect: DOMRect
  baseFilters?: ReportFilterParameters
  activeCondition?: PivotFilterCondition
  sortBy?: string
  sortDescending?: boolean
  onDirectSort?: (fieldName: string, descending: boolean) => void
  onApply: (condition: PivotFilterCondition | null) => void
  onClose: () => void
}

export function ColumnFilterPopover({
  reportCode,
  column,
  anchorRect,
  baseFilters,
  activeCondition,
  sortBy,
  sortDescending = false,
  onDirectSort,
  onApply,
  onClose,
}: ColumnFilterPopoverProps) {
  const popoverRef = useRef<HTMLDivElement | null>(null)
  const searchInputRef = useRef<HTMLInputElement | null>(null)
  const [mounted, setMounted] = useState(false)

  const [searchTerm, setSearchTerm] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [values, setValues] = useState<string[]>([])
  const [isLoading, setIsLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  // Local selection state (null means "all values selected / no filter")
  const [selectedSet, setSelectedSet] = useState<Set<string>>(() => {
    if (activeCondition && activeCondition.selectedValues.length > 0) {
      return new Set(activeCondition.selectedValues)
    }
    return new Set()
  })
  const [hasExplicitSelection, setHasExplicitSelection] = useState<boolean>(
    Boolean(activeCondition && activeCondition.selectedValues.length > 0)
  )

  useEffect(() => {
    setMounted(true)
  }, [])

  // Focus search input when opened
  useEffect(() => {
    if (mounted) {
      const t = window.setTimeout(() => searchInputRef.current?.focus(), 40)
      return () => window.clearTimeout(t)
    }
  }, [mounted])

  // Debounce search input
  useEffect(() => {
    const t = window.setTimeout(() => setDebouncedSearch(searchTerm.trim()), 250)
    return () => window.clearTimeout(t)
  }, [searchTerm])

  // Exclude this column's own pivot filter so users always see all values to toggle back on
  const scopedFilterParams = useMemo<ReportFilterParameters>(() => {
    const src = baseFilters || { pageNumber: 1, pageSize: 50 }
    const otherPivotFilters = (src.pivotFilters || []).filter(
      (pf) => pf.fieldName.toLowerCase() !== column.fieldName.toLowerCase()
    )
    return {
      ...src,
      pivotFilters: otherPivotFilters.length > 0 ? otherPivotFilters : undefined,
    }
  }, [baseFilters, column.fieldName])

  // Fetch distinct values from existing backend endpoint
  useEffect(() => {
    let cancelled = false
    setIsLoading(true)
    setError(null)

    reportingApi
      .getPivotFieldValues(reportCode, {
        fieldName: column.fieldName,
        filterParameters: scopedFilterParams,
        searchTerm: debouncedSearch || undefined,
        limit: MAX_FETCH_VALUES,
      })
      .then((res) => {
        if (cancelled) return
        const fetched = Array.isArray(res) ? res : []
        // Ensure any currently active selections remain visible only when no search term is active
        if (!debouncedSearch && activeCondition?.selectedValues?.length && hasExplicitSelection) {
          const merged = new Set(fetched)
          for (const sv of activeCondition.selectedValues) {
            if (!merged.has(sv)) fetched.push(sv)
          }
        }
        setValues(fetched)
        if (!hasExplicitSelection) {
          setSelectedSet(new Set(fetched))
        }
      })
      .catch((err) => {
        if (cancelled) return
        console.error('Failed to load column distinct values:', err)
        setError(err?.response?.data?.error || 'خطا در دریافت مقادیر ستون')
      })
      .finally(() => {
        if (!cancelled) setIsLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [reportCode, column.fieldName, debouncedSearch, scopedFilterParams])

  // Close on Escape (stop propagation so table fullscreen doesn't also close)
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        e.stopPropagation()
        e.preventDefault()
        onClose()
      }
    }
    window.addEventListener('keydown', handleKeyDown, true)
    return () => window.removeEventListener('keydown', handleKeyDown, true)
  }, [onClose])

  // Close on outside click
  useEffect(() => {
    const handlePointerDown = (e: MouseEvent) => {
      if (popoverRef.current && !popoverRef.current.contains(e.target as Node)) {
        onClose()
      }
    }
    document.addEventListener('mousedown', handlePointerDown)
    return () => document.removeEventListener('mousedown', handlePointerDown)
  }, [onClose])

  // Compute safe fixed viewport position (RTL-friendly, never clipped by overflow-x-auto)
  const POPOVER_WIDTH = 288
  const POPOVER_EST_HEIGHT = 420
  const positionStyle = useMemo<React.CSSProperties>(() => {
    if (typeof window === 'undefined') return { top: 0, left: 0, width: POPOVER_WIDTH }
    const vw = window.innerWidth
    const vh = window.innerHeight
    const pad = 12

    // Align popover's right edge with anchor's right edge in RTL
    let left = anchorRect.right - POPOVER_WIDTH
    if (left < pad) left = Math.min(anchorRect.left, vw - POPOVER_WIDTH - pad)
    left = Math.max(pad, Math.min(left, vw - POPOVER_WIDTH - pad))

    let top = anchorRect.bottom + 6
    if (top + POPOVER_EST_HEIGHT > vh - pad && anchorRect.top > POPOVER_EST_HEIGHT) {
      top = Math.max(pad, anchorRect.top - POPOVER_EST_HEIGHT - 6)
    }
    const maxHeight = Math.max(240, vh - top - pad)

    return {
      position: 'fixed',
      top,
      left,
      width: POPOVER_WIDTH,
      maxHeight,
      zIndex: 9999,
    }
  }, [anchorRect])

  const isCurrentSort = sortBy?.toLowerCase() === column.fieldName.toLowerCase()
  const visibleSelectedCount = useMemo(
    () => values.reduce((acc, v) => acc + (selectedSet.has(v) ? 1 : 0), 0),
    [values, selectedSet]
  )
  const allVisibleSelected = values.length > 0 && visibleSelectedCount === values.length
  const someVisibleSelected = visibleSelectedCount > 0 && visibleSelectedCount < values.length

  const toggleValue = (val: string) => {
    setHasExplicitSelection(true)
    setSelectedSet((prev) => {
      const next = new Set(prev)
      if (next.has(val)) {
        next.delete(val)
      } else {
        next.add(val)
      }
      return next
    })
  }

  const handleToggleSelectAllVisible = () => {
    setHasExplicitSelection(true)
    setSelectedSet((prev) => {
      const next = new Set(prev)
      if (allVisibleSelected) {
        values.forEach((v) => next.delete(v))
      } else {
        values.forEach((v) => next.add(v))
      }
      return next
    })
  }

  const handleClear = () => {
    onApply(null)
    onClose()
  }

  const isSearchMode = debouncedSearch.length > 0
  const effectiveSelectedValues = useMemo(() => {
    if (isSearchMode) {
      return values.filter((v) => selectedSet.has(v))
    }
    return Array.from(selectedSet)
  }, [isSearchMode, values, selectedSet])

  const handleApply = () => {
    if (effectiveSelectedValues.length === 0) {
      return
    }

    // If user selected every unfiltered value (and list wasn't capped), clear filter
    if (
      !isSearchMode &&
      values.length > 0 &&
      values.length < MAX_FETCH_VALUES &&
      effectiveSelectedValues.length === values.length &&
      values.every((v) => selectedSet.has(v))
    ) {
      onApply(null)
      onClose()
      return
    }

    const includesEmpty = effectiveSelectedValues.includes(EMPTY_VALUE_LABEL)
    onApply({
      fieldName: column.fieldName,
      selectedValues: effectiveSelectedValues,
      includeNullOrEmpty: includesEmpty,
      dateGranularity: null,
    })
    onClose()
  }

  if (!mounted) return null

  return createPortal(
    <div
      ref={popoverRef}
      dir="rtl"
      style={positionStyle}
      onClick={(e) => e.stopPropagation()}
      className="bg-white rounded-2xl border border-slate-200 shadow-2xl flex flex-col overflow-hidden text-xs text-slate-800 animate-in fade-in zoom-in-95 duration-100"
    >
      {/* Header */}
      <div className="px-3.5 py-2.5 bg-slate-900 text-white flex items-center justify-between gap-2 shrink-0">
        <div className="min-w-0">
          <div className="font-extrabold text-xs truncate" title={column.persianLabel}>
            {column.persianLabel}
          </div>
          {activeCondition && activeCondition.selectedValues.length > 0 && (
            <div className="text-[10px] text-amber-300 font-medium mt-0.5">
              فیلتر فعال ({toPersianDigits(activeCondition.selectedValues.length)} مقدار)
            </div>
          )}
        </div>
        <div className="flex items-center gap-1 shrink-0">
          {activeCondition && (
            <button
              type="button"
              onClick={handleClear}
              className="inline-flex items-center gap-1 px-2 py-1 rounded-lg bg-rose-500/20 hover:bg-rose-500/35 text-rose-200 text-[10px] font-bold transition-colors cursor-pointer"
              title="حذف فیلتر این ستون"
            >
              <Trash2 className="w-3 h-3" />
              <span>پاک</span>
            </button>
          )}
          <button
            type="button"
            onClick={onClose}
            className="p-1 rounded-lg hover:bg-slate-700 text-slate-300 hover:text-white transition-colors cursor-pointer"
            title="بستن"
          >
            <X className="w-4 h-4" />
          </button>
        </div>
      </div>

      {/* Quick Sort Section */}
      {column.isSortable !== false && onDirectSort && (
        <div className="px-2.5 py-2 border-b border-slate-100 bg-slate-50/70 grid grid-cols-2 gap-1.5 shrink-0">
          <button
            type="button"
            onClick={() => {
              onDirectSort(column.fieldName, false)
              onClose()
            }}
            className={`inline-flex items-center justify-center gap-1.5 px-2 py-1.5 rounded-lg text-[11px] font-bold border transition-colors cursor-pointer ${
              isCurrentSort && !sortDescending
                ? 'bg-amber-50 border-amber-300 text-amber-800'
                : 'bg-white border-slate-200 text-slate-700 hover:bg-slate-100'
            }`}
          >
            <ArrowUp className="w-3 h-3" />
            <span>صعودی</span>
          </button>
          <button
            type="button"
            onClick={() => {
              onDirectSort(column.fieldName, true)
              onClose()
            }}
            className={`inline-flex items-center justify-center gap-1.5 px-2 py-1.5 rounded-lg text-[11px] font-bold border transition-colors cursor-pointer ${
              isCurrentSort && sortDescending
                ? 'bg-amber-50 border-amber-300 text-amber-800'
                : 'bg-white border-slate-200 text-slate-700 hover:bg-slate-100'
            }`}
          >
            <ArrowDown className="w-3 h-3" />
            <span>نزولی</span>
          </button>
        </div>
      )}

      {/* Search Box */}
      <div className="p-2.5 border-b border-slate-100 shrink-0">
        <div className="relative">
          <Search className="w-3.5 h-3.5 text-slate-400 absolute right-2.5 top-2" />
          <input
            ref={searchInputRef}
            type="text"
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            placeholder="جستجو در مقادیر..."
            className="w-full pr-8 pl-7 py-1.5 text-xs rounded-lg border border-slate-200 bg-slate-50 focus:bg-white focus:outline-none focus:ring-2 focus:ring-amber-500/30 focus:border-amber-500"
          />
          {searchTerm && (
            <button
              type="button"
              onClick={() => setSearchTerm('')}
              className="absolute left-2 top-2 text-slate-400 hover:text-slate-600 cursor-pointer"
              title="پاک کردن جستجو"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          )}
        </div>
      </div>

      {/* Select All Toggle */}
      {!isLoading && !error && values.length > 0 && (
        <div className="px-3 py-1.5 border-b border-slate-100 bg-slate-50/50 flex items-center justify-between shrink-0">
          <label className="inline-flex items-center gap-2 cursor-pointer select-none font-bold text-[11px] text-slate-700">
            <input
              type="checkbox"
              checked={allVisibleSelected}
              ref={(el) => {
                if (el) el.indeterminate = someVisibleSelected
              }}
              onChange={handleToggleSelectAllVisible}
              className="w-3.5 h-3.5 rounded border-slate-300 text-amber-600 focus:ring-amber-500/40 cursor-pointer"
            />
            <span>{allVisibleSelected ? 'لغو انتخاب همه' : 'انتخاب همه'}</span>
          </label>
          <span className="text-[10px] text-slate-400 font-mono">
            {toPersianDigits(visibleSelectedCount)} / {toPersianDigits(values.length)}
          </span>
        </div>
      )}

      {/* Values Checklist */}
      <div className="flex-1 overflow-y-auto p-1.5 min-h-[120px] max-h-[220px]">
        {isLoading ? (
          <div className="flex flex-col items-center justify-center py-8 text-slate-400 gap-2">
            <Loader2 className="w-5 h-5 animate-spin text-amber-500" />
            <span className="text-[11px]">در حال دریافت مقادیر...</span>
          </div>
        ) : error ? (
          <div className="p-3 text-center text-[11px] text-rose-600 bg-rose-50 rounded-lg m-1">
            {error}
          </div>
        ) : values.length === 0 ? (
          <div className="py-8 text-center text-[11px] text-slate-400">
            مقداری یافت نشد
          </div>
        ) : (
          <div className="space-y-0.5">
            {values.map((val) => {
              const checked = selectedSet.has(val)
              const isEmpty = val === EMPTY_VALUE_LABEL
              return (
                <label
                  key={val}
                  className={`flex items-center gap-2 px-2 py-1.5 rounded-lg cursor-pointer transition-colors ${
                    checked ? 'bg-amber-50/60 hover:bg-amber-50' : 'hover:bg-slate-50'
                  }`}
                >
                  <input
                    type="checkbox"
                    checked={checked}
                    onChange={() => toggleValue(val)}
                    className="w-3.5 h-3.5 rounded border-slate-300 text-amber-600 focus:ring-amber-500/40 shrink-0 cursor-pointer"
                  />
                  <span
                    className={`truncate text-xs ${
                      isEmpty ? 'italic text-slate-400' : 'text-slate-800'
                    }`}
                    title={val}
                  >
                    {val}
                  </span>
                </label>
              )
            })}
            {values.length >= MAX_FETCH_VALUES && (
              <div className="px-2 py-1.5 text-[10px] text-amber-700 bg-amber-50/70 rounded-lg text-center mt-1">
                حداکثر {toPersianDigits(MAX_FETCH_VALUES)} مقدار نمایش داده شد؛ برای سایر موارد جستجو کنید.
              </div>
            )}
          </div>
        )}
      </div>

      {/* Footer Actions */}
      <div className="px-3 py-2.5 border-t border-slate-100 bg-slate-50/80 flex flex-col gap-1.5 shrink-0">
        {!isLoading && !error && effectiveSelectedValues.length === 0 && (
          <div className="text-[10px] text-amber-700 text-center">
            حداقل یک مقدار انتخاب کنید یا برای حذف فیلتر از دکمه «پاک» استفاده کنید.
          </div>
        )}
        <div className="flex items-center justify-between gap-2">
          <button
            type="button"
            onClick={handleApply}
            disabled={isLoading || Boolean(error) || effectiveSelectedValues.length === 0}
            className="flex-1 inline-flex items-center justify-center gap-1.5 px-3 py-1.5 rounded-xl bg-amber-500 hover:bg-amber-600 text-slate-950 font-extrabold text-xs transition-colors cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed shadow-2xs"
          >
            <Check className="w-3.5 h-3.5" />
            <span>تایید</span>
          </button>
          <button
            type="button"
            onClick={onClose}
            className="px-3 py-1.5 rounded-xl bg-white hover:bg-slate-100 text-slate-600 font-bold text-xs border border-slate-200 transition-colors cursor-pointer"
          >
            انصراف
          </button>
        </div>
      </div>
    </div>,
    document.body
  )
}
