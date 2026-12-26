'use client'

import React, { useState, useEffect, useRef } from 'react'
import { Filter, Search, RotateCcw, BookmarkPlus, ChevronDown, ChevronUp, X, UserCheck } from 'lucide-react'
import { ReportFilterParameters } from '@/types/reporting'
import type { QuickFilterOption } from '@/types/sqlServerReport'

interface ReportFilterBarProps {
  filters: ReportFilterParameters
  onChange: (newFilters: ReportFilterParameters) => void
  onApply: () => void
  onReset: () => void
  onSavePreset?: () => void
  departmentsList?: string[]
  quickFilterOptions?: QuickFilterOption[]
  isLoading?: boolean
  defaultExpanded?: boolean
}

export function ReportFilterBar({
  filters,
  onChange,
  onApply,
  onReset,
  onSavePreset,
  departmentsList = [],
  quickFilterOptions = [],
  isLoading = false,
  defaultExpanded = false,
}: ReportFilterBarProps) {
  const [isExpanded, setIsExpanded] = useState(defaultExpanded)
  const [searchDraft, setSearchDraft] = useState(filters.searchTerm || '')
  const filtersRef = useRef(filters)
  filtersRef.current = filters

  useEffect(() => {
    setSearchDraft(filters.searchTerm || '')
  }, [filters.searchTerm])

  useEffect(() => {
    const trimmed = searchDraft.trim()
    const current = (filtersRef.current.searchTerm || '').trim()
    if (trimmed === current) return

    const timer = setTimeout(() => {
      onChange({
        ...filtersRef.current,
        searchTerm: trimmed ? searchDraft : undefined,
        pageNumber: 1,
      })
    }, 350)

    return () => clearTimeout(timer)
  }, [searchDraft])

  const handleChange = (field: keyof ReportFilterParameters, value: any) => {
    onChange({
      ...filters,
      [field]: value,
      pageNumber: 1, // reset page on filter change
    })
  }

  const handleColumnFilterChange = (fieldName: string, value: string) => {
    const nextMap = { ...(filters.columnFilters || {}) }
    if (!value) {
      delete nextMap[fieldName]
    } else {
      nextMap[fieldName] = value
    }
    onChange({
      ...filters,
      columnFilters: nextMap,
      pageNumber: 1,
    })
  }

  const activeFilterCount =
    (filters.searchTerm ? 1 : 0) +
    (filters.auditorName ? 1 : 0) +
    (filters.shamsiDateFrom ? 1 : 0) +
    (filters.shamsiDateTo ? 1 : 0) +
    (filters.department ? 1 : 0) +
    Object.values(filters.columnFilters || {}).filter(Boolean).length

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    const trimmed = searchDraft.trim()
    if (trimmed !== (filters.searchTerm || '').trim()) {
      onChange({
        ...filters,
        searchTerm: trimmed ? searchDraft : undefined,
        pageNumber: 1,
      })
    }
    onApply()
  }

  return (
    <div className="bg-white rounded-xl border border-slate-200/90 shadow-xs overflow-hidden mb-3">
      {/* Header bar (entire row toggles expand/collapse) */}
      <div
        role="button"
        tabIndex={0}
        onClick={() => setIsExpanded((prev) => !prev)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault()
            setIsExpanded((prev) => !prev)
          }
        }}
        className={`flex items-center justify-between px-4 py-2 bg-slate-50/70 hover:bg-slate-100/70 transition-colors cursor-pointer select-none ${
          isExpanded ? 'border-b border-slate-200/80' : ''
        }`}
      >
        <div className="flex items-center gap-2 text-slate-800 font-bold text-xs">
          <Filter className="w-3.5 h-3.5 text-amber-600" />
          <span>فیلترهای پارامتریک گزارش</span>
          {activeFilterCount > 0 && (
            <span className="text-[10px] bg-amber-100 text-amber-800 font-semibold px-2 py-0.5 rounded-full">
              {activeFilterCount.toLocaleString('fa-IR')} فیلتر فعال
            </span>
          )}
          <span className="text-[11px] font-normal text-slate-400 hidden sm:inline">
            {isExpanded ? '(برای بستن کلیک کنید)' : '(برای نمایش کلیک کنید)'}
          </span>
        </div>

        <div className="flex items-center gap-1.5">
          {activeFilterCount > 0 && (
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation()
                onReset()
              }}
              className="inline-flex items-center gap-1 text-[11px] text-slate-600 hover:text-rose-700 bg-white hover:bg-rose-50 px-2 py-1 rounded-lg border border-slate-200 hover:border-rose-200 font-semibold transition-colors cursor-pointer"
              title="پاکسازی همه فیلترها"
            >
              <RotateCcw className="w-3 h-3" />
              <span>پاکسازی</span>
            </button>
          )}

          {onSavePreset && (
            <button
              type="button"
              onClick={(e) => {
                e.stopPropagation()
                onSavePreset()
              }}
              className="inline-flex items-center gap-1 text-[11px] text-amber-700 hover:text-amber-900 bg-amber-50 hover:bg-amber-100 px-2.5 py-1 rounded-lg border border-amber-200 font-semibold transition-colors cursor-pointer"
            >
              <BookmarkPlus className="w-3.5 h-3.5" />
              <span>ذخیره الگو</span>
            </button>
          )}

          <span
            className="p-1 text-slate-500 rounded-lg"
            title={isExpanded ? 'بستن پنل فیلتر' : 'باز کردن پنل فیلتر'}
          >
            {isExpanded ? <ChevronUp className="w-4 h-4" /> : <ChevronDown className="w-4 h-4" />}
          </span>
        </div>
      </div>

      {/* Filter inputs */}
      {isExpanded && (
        <form onSubmit={handleSubmit} className="p-3.5">
          {/* Active Auditor Tag if present */}
          {filters.auditorName && (
            <div className="flex items-center gap-2 mb-4 p-2.5 bg-amber-50 rounded-xl border border-amber-200 text-xs">
              <UserCheck className="w-4 h-4 text-amber-700 shrink-0" />
              <span className="font-semibold text-slate-700">فیلتر حسابرس:</span>
              <span className="font-extrabold text-amber-900 bg-amber-100 px-2 py-0.5 rounded-md">
                {filters.auditorName}
              </span>
              <button
                type="button"
                onClick={() => handleChange('auditorName', undefined)}
                className="mr-auto inline-flex items-center gap-1 text-[11px] font-bold text-slate-500 hover:text-rose-700 hover:bg-rose-50 px-2 py-1 rounded-lg transition-colors cursor-pointer"
                title="حذف فیلتر حسابرس"
              >
                <X className="w-3.5 h-3.5" />
                <span>حذف فیلتر حسابرس</span>
              </button>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3 mb-3">
            {/* Search Term */}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                جستجوی متن / کدملی / نام
              </label>
              <div className="relative">
                <input
                  type="text"
                  value={searchDraft}
                  onChange={(e) => setSearchDraft(e.target.value)}
                  placeholder="جستجو در تمام ستون‌ها..."
                  className="w-full text-xs pr-8 pl-8 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white"
                />
                <Search className="w-4 h-4 text-slate-400 absolute right-2.5 top-2.5" />
                {searchDraft && (
                  <button
                    type="button"
                    onClick={() => {
                      setSearchDraft('')
                      handleChange('searchTerm', undefined)
                    }}
                    className="absolute left-2 top-2 p-0.5 rounded-full text-slate-400 hover:text-rose-600 hover:bg-rose-50 transition-colors cursor-pointer"
                    title="پاک کردن جستجو"
                  >
                    <X className="w-3.5 h-3.5" />
                  </button>
                )}
              </div>
            </div>

            {/* Department */}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                اداره / واحد سازمانی
              </label>
              {departmentsList.length > 0 ? (
                <select
                  value={filters.department || ''}
                  onChange={(e) => handleChange('department', e.target.value || undefined)}
                  className="w-full text-xs px-3 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white"
                >
                  <option value="">تمام ادارات استان خوزستان</option>
                  {departmentsList.map((dept, i) => (
                    <option key={i} value={dept}>
                      {dept}
                    </option>
                  ))}
                </select>
              ) : (
                <input
                  type="text"
                  value={filters.department || ''}
                  onChange={(e) => handleChange('department', e.target.value || undefined)}
                  placeholder="مثال: امور مالیاتی اهواز"
                  className="w-full text-xs px-3 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white"
                />
              )}
            </div>

            {/* Shamsi Date From */}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                از تاریخ شمسی (۱۴۰۴/۰۱/۰۱)
              </label>
              <input
                type="text"
                value={filters.shamsiDateFrom || ''}
                onChange={(e) => handleChange('shamsiDateFrom', e.target.value || undefined)}
                placeholder="۱۴۰۴/۰۱/۰۱"
                dir="ltr"
                className="w-full text-xs px-3 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white font-mono text-center"
              />
            </div>

            {/* Shamsi Date To */}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                تا تاریخ شمسی (۱۴۰۴/۱۲/۲۹)
              </label>
              <input
                type="text"
                value={filters.shamsiDateTo || ''}
                onChange={(e) => handleChange('shamsiDateTo', e.target.value || undefined)}
                placeholder="۱۴۰۴/۱۲/۲۹"
                dir="ltr"
                className="w-full text-xs px-3 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white font-mono text-center"
              />
            </div>
          </div>

          {/* Dynamic Quick Filter Columns */}
          {quickFilterOptions.length > 0 && (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4 mb-4 pt-3 border-t border-slate-100">
              {quickFilterOptions.map((opt) => (
                <div key={opt.fieldName}>
                  <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                    {opt.persianLabel}
                  </label>
                  <select
                    value={filters.columnFilters?.[opt.fieldName] || ''}
                    onChange={(e) => handleColumnFilterChange(opt.fieldName, e.target.value)}
                    className="w-full text-xs px-3 py-2 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white"
                  >
                    <option value="">همه مقادیر</option>
                    {opt.values.map((v) => (
                      <option key={v} value={v}>
                        {v}
                      </option>
                    ))}
                  </select>
                </div>
              ))}
            </div>
          )}

          {/* Action buttons */}
          <div className="flex items-center justify-end gap-2.5 pt-3 border-t border-slate-100">
            <button
              type="button"
              onClick={onReset}
              className="inline-flex items-center gap-1.5 px-3.5 py-1.5 text-xs text-slate-600 hover:text-slate-800 bg-slate-100 hover:bg-slate-200 rounded-xl font-semibold transition-colors cursor-pointer"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              <span>پاکسازی فیلترها</span>
            </button>

            <button
              type="submit"
              disabled={isLoading}
              className="inline-flex items-center gap-1.5 px-5 py-1.5 text-xs font-bold text-white bg-gradient-to-r from-amber-600 to-orange-600 hover:from-amber-700 hover:to-orange-700 rounded-xl shadow-xs transition-all disabled:opacity-60 cursor-pointer"
            >
              <Filter className="w-3.5 h-3.5" />
              <span>{isLoading ? 'در حال دریافت...' : 'اعمال فیلترها'}</span>
            </button>
          </div>
        </form>
      )}
    </div>
  )
}
