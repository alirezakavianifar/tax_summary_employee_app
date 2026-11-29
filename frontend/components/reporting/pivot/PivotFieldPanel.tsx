'use client'

import React, { useMemo, useState, useEffect } from 'react'
import {
  GripVertical,
  Plus,
  X,
  ArrowUp,
  ArrowDown,
  ArrowUpDown,
  Search,
  Columns,
  Rows,
  Calculator,
  Filter,
  Sparkles,
  Calendar,
  Hash,
  Type,
  Tag,
  Check,
  Loader2,
  ChevronDown,
  ChevronUp,
  Play,
  RotateCcw,
} from 'lucide-react'
import type {
  ReportColumnMetadata,
  ReportFilterParameters,
  PivotDimensionSpec,
  PivotValueSpec,
  PivotFilterCondition,
  PivotAggregationType,
  PivotShowAsType,
  PivotDateGranularity,
  PivotSortDirection,
} from '@/types/reporting'
import { reportingApi } from '@/lib/api/reporting'
import { toPersianDigits } from '@/lib/jalali'

interface PivotFieldPanelProps {
  reportCode: string
  columns: ReportColumnMetadata[]
  baseFilters: ReportFilterParameters
  rowFields: PivotDimensionSpec[]
  columnFields: PivotDimensionSpec[]
  valueFields: PivotValueSpec[]
  pivotFilters: PivotFilterCondition[]
  maxColumnBuckets: number
  groupOverflowAsOther: boolean
  onChangeRowFields: (rows: PivotDimensionSpec[]) => void
  onChangeColumnFields: (cols: PivotDimensionSpec[]) => void
  onChangeValueFields: (vals: PivotValueSpec[]) => void
  onChangePivotFilters: (filters: PivotFilterCondition[]) => void
  onChangeMaxColumnBuckets: (max: number) => void
  onChangeGroupOverflowAsOther: (group: boolean) => void
  onApplyPresetLayout: (layout: {
    rows: PivotDimensionSpec[]
    cols: PivotDimensionSpec[]
    vals: PivotValueSpec[]
  }) => void
  onExecute: () => void
  onReset: () => void
  isLoading?: boolean
}

type ZoneType = 'rows' | 'columns' | 'values' | 'filters'

const AGGREGATION_LABELS: Record<PivotAggregationType, string> = {
  Count: 'تعداد',
  CountDistinct: 'تعداد یکتا',
  Sum: 'مجموع',
  Average: 'میانگین',
  Min: 'حداقل',
  Max: 'حداکثر',
}

const SHOW_AS_LABELS: Record<PivotShowAsType, string> = {
  Value: 'مقدار واقعی',
  PercentOfGrandTotal: '٪ از کل نهایی',
  PercentOfRowTotal: '٪ از جمع سطر',
  PercentOfColumnTotal: '٪ از جمع ستون',
}

const SORT_LABELS: Record<PivotSortDirection, string> = {
  asc: 'صعودی (الف-ی)',
  desc: 'نزولی (ی-الف)',
  metric_desc: 'بیشترین مقدار',
  metric_asc: 'کمترین مقدار',
}

export function PivotFieldPanel({
  reportCode,
  columns,
  baseFilters,
  rowFields,
  columnFields,
  valueFields,
  pivotFilters,
  maxColumnBuckets,
  groupOverflowAsOther,
  onChangeRowFields,
  onChangeColumnFields,
  onChangeValueFields,
  onChangePivotFilters,
  onChangeMaxColumnBuckets,
  onChangeGroupOverflowAsOther,
  onApplyPresetLayout,
  onExecute,
  onReset,
  isLoading = false,
}: PivotFieldPanelProps) {
  const [fieldSearch, setFieldSearch] = useState('')
  const [draggedField, setDraggedField] = useState<string | null>(null)
  const [dragOverZone, setDragOverZone] = useState<ZoneType | null>(null)

  // Slicer popover state
  const [openSlicerField, setOpenSlicerField] = useState<string | null>(null)
  const [slicerValuesCache, setSlicerValuesCache] = useState<Record<string, string[]>>({})
  const [slicerLoadingField, setSlicerLoadingField] = useState<string | null>(null)
  const [slicerSearch, setSlicerSearch] = useState('')
  const [isCollapsed, setIsCollapsed] = useState(false)

  const colMap = useMemo(() => {
    const m = new Map<string, ReportColumnMetadata>()
    columns.forEach((c) => m.set(c.fieldName, c))
    return m
  }, [columns])

  const filteredColumns = useMemo(() => {
    const q = fieldSearch.trim().toLowerCase()
    return columns.filter(
      (c) =>
        !q ||
        c.persianLabel.toLowerCase().includes(q) ||
        c.fieldName.toLowerCase().includes(q)
    )
  }, [columns, fieldSearch])

  const smartLayouts = useMemo(() => {
    const presets: Array<{
      id: string
      title: string
      rows: PivotDimensionSpec[]
      cols: PivotDimensionSpec[]
      vals: PivotValueSpec[]
    }> = []

    const findCol = (predicate: (c: ReportColumnMetadata) => boolean) =>
      columns.find((c) => c.isVisible !== false && predicate(c)) || columns.find(predicate)

    const officeCol = findCol(
      (c) =>
        (c.persianLabel.includes('اداره') || c.fieldName.toLowerCase().includes('office') || c.fieldName.toLowerCase().includes('dept')) &&
        !c.persianLabel.includes('اداره کل') &&
        !c.persianLabel.includes('کد')
    )
    const statusCol = findCol(
      (c) => c.dataType === 'badge' || c.persianLabel.includes('وضعیت') || c.persianLabel.includes('ریسک')
    )
    const sourceCol = findCol(
      (c) => c.persianLabel.includes('منبع') && c.fieldName !== statusCol?.fieldName
    )
    const yearCol = findCol((c) => c.dataType === 'year' || c.persianLabel.includes('سال'))
    const dateCol = findCol((c) => c.dataType === 'date')
    const numericCol = findCol((c) => c.dataType === 'currency' || c.hasAggregateSum)

    const defaultMeasure: PivotValueSpec = numericCol
      ? { fieldName: numericCol.fieldName, aggregation: 'Sum', showAs: 'Value' }
      : { fieldName: '_row_count', aggregation: 'Count', showAs: 'Value' }

    const secondaryCountMeasure: PivotValueSpec = {
      fieldName: '_row_count',
      aggregation: 'Count',
      showAs: 'Value',
    }

    if (officeCol && statusCol) {
      presets.push({
        id: 'office_x_status',
        title: `${officeCol.persianLabel} × ${statusCol.persianLabel}`,
        rows: [{ fieldName: officeCol.fieldName, sortDirection: 'metric_desc' }],
        cols: [{ fieldName: statusCol.fieldName, sortDirection: 'metric_desc' }],
        vals: numericCol ? [secondaryCountMeasure, defaultMeasure] : [defaultMeasure],
      })
    }

    if (officeCol && sourceCol) {
      presets.push({
        id: 'office_x_source',
        title: `${officeCol.persianLabel} × ${sourceCol.persianLabel}`,
        rows: [{ fieldName: officeCol.fieldName, sortDirection: 'metric_desc' }],
        cols: [{ fieldName: sourceCol.fieldName, sortDirection: 'metric_desc' }],
        vals: [defaultMeasure],
      })
    }

    if (statusCol && yearCol) {
      presets.push({
        id: 'status_x_year',
        title: `${statusCol.persianLabel} × ${yearCol.persianLabel}`,
        rows: [{ fieldName: statusCol.fieldName, sortDirection: 'metric_desc' }],
        cols: [{ fieldName: yearCol.fieldName, sortDirection: 'asc' }],
        vals: [defaultMeasure],
      })
    } else if (dateCol && (officeCol || statusCol)) {
      const targetRow = officeCol || statusCol!
      presets.push({
        id: 'row_x_month',
        title: `${targetRow.persianLabel} × ماه (${dateCol.persianLabel})`,
        rows: [{ fieldName: targetRow.fieldName, sortDirection: 'metric_desc' }],
        cols: [{ fieldName: dateCol.fieldName, dateGranularity: 'yearMonth', sortDirection: 'asc' }],
        vals: [defaultMeasure],
      })
    }

    if (presets.length === 0 && columns.length >= 2) {
      const catCols = columns.filter((c) => c.isVisible !== false && c.dataType !== 'currency' && c.dataType !== 'id')
      const rCol = catCols[0] || columns[0]
      const cCol = catCols[1] || columns[1]
      presets.push({
        id: 'auto_default',
        title: `${rCol.persianLabel} × ${cCol.persianLabel}`,
        rows: [{ fieldName: rCol.fieldName, sortDirection: 'metric_desc' }],
        cols: rCol.fieldName !== cCol.fieldName ? [{ fieldName: cCol.fieldName, sortDirection: 'metric_desc' }] : [],
        vals: [defaultMeasure],
      })
    }

    return presets
  }, [columns])

  const loadSlicerOptions = async (fieldName: string, search?: string) => {
    try {
      setSlicerLoadingField(fieldName)
      const vals = await reportingApi.getPivotFieldValues(reportCode, {
        fieldName,
        filterParameters: baseFilters,
        searchTerm: search || undefined,
        limit: 200,
      })
      setSlicerValuesCache((prev) => ({ ...prev, [fieldName]: vals }))
    } catch {
      setSlicerValuesCache((prev) => ({ ...prev, [fieldName]: [] }))
    } finally {
      setSlicerLoadingField(null)
    }
  }

  useEffect(() => {
    if (openSlicerField) {
      setSlicerSearch('')
      loadSlicerOptions(openSlicerField)
    }
  }, [openSlicerField])

  const addFieldToZone = (fieldName: string, zone: ZoneType) => {
    const meta = colMap.get(fieldName)

    if (zone === 'rows') {
      if (fieldName === '_row_count') return
      if (rowFields.length >= 3) return
      if (rowFields.some((r) => r.fieldName === fieldName) || columnFields.some((c) => c.fieldName === fieldName)) {
        return
      }
      const next: PivotDimensionSpec = {
        fieldName,
        dateGranularity: meta?.dataType === 'date' ? 'yearMonth' : undefined,
        sortDirection: rowFields.length === 0 ? 'metric_desc' : 'asc',
      }
      onChangeRowFields([...rowFields, next])
      return
    }

    if (zone === 'columns') {
      if (fieldName === '_row_count') return
      if (columnFields.length >= 2) return
      if (columnFields.some((c) => c.fieldName === fieldName) || rowFields.some((r) => r.fieldName === fieldName)) {
        return
      }
      const next: PivotDimensionSpec = {
        fieldName,
        dateGranularity: meta?.dataType === 'date' ? 'yearMonth' : undefined,
        sortDirection: 'metric_desc',
      }
      onChangeColumnFields([...columnFields, next])
      return
    }

    if (zone === 'values') {
      if (valueFields.length >= 4) return
      let defaultAgg: PivotAggregationType = 'Count'
      if (fieldName !== '_row_count') {
        if (meta?.dataType === 'currency' || meta?.dataType === 'number') {
          defaultAgg = 'Sum'
        } else {
          defaultAgg = 'CountDistinct'
        }
      }
      onChangeValueFields([
        ...valueFields,
        { fieldName, aggregation: defaultAgg, showAs: 'Value' },
      ])
      return
    }

    if (zone === 'filters') {
      if (fieldName === '_row_count') return
      if (!pivotFilters.some((f) => f.fieldName === fieldName)) {
        onChangePivotFilters([
          ...pivotFilters,
          {
            fieldName,
            selectedValues: [],
            includeNullOrEmpty: true,
            dateGranularity: meta?.dataType === 'date' ? 'exact' : undefined,
          },
        ])
      }
      setOpenSlicerField(fieldName)
    }
  }

  const handleDropOnZone = (e: React.DragEvent, zone: ZoneType) => {
    e.preventDefault()
    setDragOverZone(null)
    const fieldName = e.dataTransfer.getData('text/plain') || draggedField
    setDraggedField(null)
    if (fieldName) {
      addFieldToZone(fieldName, zone)
    }
  }

  const getTypeIcon = (dataType: string) => {
    switch (dataType?.toLowerCase()) {
      case 'currency':
      case 'number':
      case 'year':
        return <Hash className="w-3 h-3 text-emerald-600 shrink-0" />
      case 'date':
        return <Calendar className="w-3 h-3 text-blue-600 shrink-0" />
      case 'badge':
        return <Tag className="w-3 h-3 text-amber-600 shrink-0" />
      default:
        return <Type className="w-3 h-3 text-slate-400 shrink-0" />
    }
  }

  const moveItem = <T,>(arr: T[], idx: number, dir: -1 | 1): T[] => {
    const target = idx + dir
    if (target < 0 || target >= arr.length) return arr
    const copy = [...arr]
    const tmp = copy[idx]
    copy[idx] = copy[target]
    copy[target] = tmp
    return copy
  }

  const cycleSort = (current: PivotSortDirection): PivotSortDirection => {
    const order: PivotSortDirection[] = ['metric_desc', 'metric_asc', 'asc', 'desc']
    const idx = order.indexOf(current)
    return order[(idx + 1) % order.length]
  }

  const toggleSlicerValue = (fieldName: string, val: string) => {
    onChangePivotFilters(
      pivotFilters.map((pf) => {
        if (pf.fieldName !== fieldName) return pf
        const exists = pf.selectedValues.includes(val)
        const nextVals = exists
          ? pf.selectedValues.filter((v) => v !== val)
          : [...pf.selectedValues, val]
        return { ...pf, selectedValues: nextVals }
      })
    )
  }

  return (
    <div className="bg-white rounded-2xl border border-slate-200/90 shadow-xs overflow-hidden no-print">
      {/* Header Bar */}
      <div className="flex items-center justify-between flex-wrap gap-2 px-4 py-3 bg-gradient-to-l from-slate-900 via-slate-800 to-slate-900 text-white">
        <div className="flex items-center gap-2.5">
          <div className="w-8 h-8 rounded-xl bg-amber-500/20 text-amber-400 border border-amber-500/30 flex items-center justify-center">
            <Columns className="w-4 h-4" />
          </div>
          <div>
            <h3 className="text-xs sm:text-sm font-black">طراحی جدول محوری پویا (Excel Pivot Studio)</h3>
            <p className="text-[10px] text-slate-300">
              فیلدها را بکشید و رها کنید یا با دکمه‌های + در نواحی سطر، ستون، مقادیر و فیلتر قرار دهید
            </p>
          </div>
        </div>

        <div className="flex items-center gap-2 flex-wrap">
          <button
            type="button"
            onClick={onReset}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-semibold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 transition-colors cursor-pointer"
          >
            <RotateCcw className="w-3.5 h-3.5" />
            <span>بازنشانی</span>
          </button>

          <button
            type="button"
            onClick={onExecute}
            disabled={isLoading || (rowFields.length === 0 && columnFields.length === 0) || valueFields.length === 0}
            className="inline-flex items-center gap-1.5 px-4 py-1.5 rounded-xl text-xs font-extrabold bg-amber-500 hover:bg-amber-400 text-slate-950 transition-all shadow-xs disabled:opacity-50 cursor-pointer"
          >
            {isLoading ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Play className="w-3.5 h-3.5 fill-current" />}
            <span>محاسبه و نمایش ماتریس</span>
          </button>

          <button
            type="button"
            onClick={() => setIsCollapsed((prev) => !prev)}
            className="p-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-300 border border-slate-700 cursor-pointer"
            title={isCollapsed ? 'باز کردن پنل طراحی' : 'جمع کردن پنل طراحی'}
          >
            {isCollapsed ? <ChevronDown className="w-4 h-4" /> : <ChevronUp className="w-4 h-4" />}
          </button>
        </div>
      </div>

      {!isCollapsed && (
        <div className="p-4 space-y-4">
          {/* Smart One-Click Presets */}
          {smartLayouts.length > 0 && (
            <div className="flex items-center gap-2 flex-wrap pb-3 border-b border-slate-100">
              <span className="inline-flex items-center gap-1 text-[11px] font-bold text-amber-800 bg-amber-50 border border-amber-200 px-2.5 py-1 rounded-lg">
                <Sparkles className="w-3.5 h-3.5 text-amber-600" />
                <span>الگوهای پیشنهادی آماده:</span>
              </span>
              {smartLayouts.map((preset) => (
                <button
                  key={preset.id}
                  type="button"
                  onClick={() => onApplyPresetLayout({ rows: preset.rows, cols: preset.cols, vals: preset.vals })}
                  className="text-[11px] font-bold px-3 py-1 rounded-lg bg-slate-50 hover:bg-amber-50 text-slate-700 hover:text-amber-900 border border-slate-200 hover:border-amber-300 transition-colors cursor-pointer"
                >
                  {preset.title}
                </button>
              ))}
            </div>
          )}

          {/* Main 2-Column Studio Grid: Field List (right) + 4 Drop Zones (left) */}
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
            {/* Field List */}
            <div className="lg:col-span-4 border border-slate-200 rounded-xl bg-slate-50/70 p-3 flex flex-col max-h-[380px]">
              <div className="flex items-center justify-between mb-2">
                <span className="text-xs font-extrabold text-slate-800">فهرست ستون‌های گزارش</span>
                <span className="text-[10px] font-mono bg-white px-2 py-0.5 rounded border border-slate-200 text-slate-500">
                  {toPersianDigits(columns.length)} ستون
                </span>
              </div>

              <div className="relative mb-2.5">
                <input
                  type="text"
                  value={fieldSearch}
                  onChange={(e) => setFieldSearch(e.target.value)}
                  placeholder="جستجوی ستون..."
                  className="w-full text-xs pr-8 pl-2.5 py-1.5 rounded-lg border border-slate-200 bg-white focus:outline-none focus:border-amber-500"
                />
                <Search className="w-3.5 h-3.5 text-slate-400 absolute right-2.5 top-2" />
              </div>

              <div className="overflow-y-auto space-y-1.5 pr-0.5 flex-1">
                {/* Synthetic Record Count Measure */}
                <div
                  draggable
                  onDragStart={(e) => {
                    e.dataTransfer.setData('text/plain', '_row_count')
                    setDraggedField('_row_count')
                  }}
                  className="flex items-center justify-between gap-2 p-2 rounded-lg bg-amber-50/80 border border-amber-200/80 text-xs cursor-grab active:cursor-grabbing"
                >
                  <div className="flex items-center gap-1.5 min-w-0">
                    <GripVertical className="w-3.5 h-3.5 text-amber-500 shrink-0" />
                    <Calculator className="w-3.5 h-3.5 text-amber-700 shrink-0" />
                    <span className="font-bold text-amber-950 truncate">تعداد رکوردها (شمارش)</span>
                  </div>
                  <button
                    type="button"
                    onClick={() => addFieldToZone('_row_count', 'values')}
                    className="text-[10px] font-bold px-2 py-0.5 rounded bg-amber-600 hover:bg-amber-700 text-white shrink-0 cursor-pointer"
                  >
                    + مقدار
                  </button>
                </div>

                {filteredColumns.map((col) => {
                  const inRows = rowFields.some((r) => r.fieldName === col.fieldName)
                  const inCols = columnFields.some((c) => c.fieldName === col.fieldName)
                  return (
                    <div
                      key={col.fieldName}
                      draggable
                      onDragStart={(e) => {
                        e.dataTransfer.setData('text/plain', col.fieldName)
                        setDraggedField(col.fieldName)
                      }}
                      className="group flex items-center justify-between gap-1.5 p-2 rounded-lg bg-white border border-slate-200/90 hover:border-amber-300 shadow-2xs text-xs cursor-grab active:cursor-grabbing transition-colors"
                    >
                      <div className="flex items-center gap-1.5 min-w-0">
                        <GripVertical className="w-3.5 h-3.5 text-slate-300 group-hover:text-amber-500 shrink-0" />
                        {getTypeIcon(col.dataType)}
                        <span className="font-semibold text-slate-700 truncate" title={col.persianLabel}>
                          {col.persianLabel}
                        </span>
                      </div>

                      <div className="flex items-center gap-1 shrink-0">
                        <button
                          type="button"
                          disabled={inRows || inCols || rowFields.length >= 3}
                          onClick={() => addFieldToZone(col.fieldName, 'rows')}
                          title="افزودن به سطرها"
                          className="text-[10px] font-bold px-1.5 py-0.5 rounded bg-slate-100 hover:bg-indigo-600 hover:text-white text-slate-700 disabled:opacity-35 cursor-pointer transition-colors"
                        >
                          سطر
                        </button>
                        <button
                          type="button"
                          disabled={inRows || inCols || columnFields.length >= 2}
                          onClick={() => addFieldToZone(col.fieldName, 'columns')}
                          title="افزودن به ستون‌ها"
                          className="text-[10px] font-bold px-1.5 py-0.5 rounded bg-slate-100 hover:bg-emerald-600 hover:text-white text-slate-700 disabled:opacity-35 cursor-pointer transition-colors"
                        >
                          ستون
                        </button>
                        <button
                          type="button"
                          disabled={valueFields.length >= 4}
                          onClick={() => addFieldToZone(col.fieldName, 'values')}
                          title="افزودن به مقادیر"
                          className="text-[10px] font-bold px-1.5 py-0.5 rounded bg-slate-100 hover:bg-amber-600 hover:text-white text-slate-700 disabled:opacity-35 cursor-pointer transition-colors"
                        >
                          مقدار
                        </button>
                        <button
                          type="button"
                          onClick={() => addFieldToZone(col.fieldName, 'filters')}
                          title="افزودن به فیلترهای محوری"
                          className="p-1 rounded bg-slate-100 hover:bg-sky-600 hover:text-white text-slate-600 cursor-pointer transition-colors"
                        >
                          <Filter className="w-3 h-3" />
                        </button>
                      </div>
                    </div>
                  )
                })}
              </div>
            </div>

            {/* 4 Drop Zones */}
            <div className="lg:col-span-8 grid grid-cols-1 md:grid-cols-2 gap-3">
              {/* Zone 1: Rows */}
              <div
                onDragOver={(e) => {
                  e.preventDefault()
                  setDragOverZone('rows')
                }}
                onDragLeave={() => setDragOverZone(null)}
                onDrop={(e) => handleDropOnZone(e, 'rows')}
                className={`rounded-xl border-2 border-dashed p-3 transition-colors min-h-[175px] flex flex-col ${
                  dragOverZone === 'rows'
                    ? 'border-indigo-500 bg-indigo-50/70'
                    : 'border-slate-200 bg-slate-50/40'
                }`}
              >
                <div className="flex items-center justify-between mb-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-extrabold text-indigo-900">
                    <Rows className="w-3.5 h-3.5 text-indigo-600" />
                    <span>ردیف‌ها (Rows)</span>
                  </span>
                  <span className="text-[10px] text-slate-400">حداکثر ۳ سطح</span>
                </div>

                {rowFields.length === 0 ? (
                  <div className="flex-1 flex items-center justify-center text-[11px] text-slate-400 text-center px-3">
                    فیلدهای گروه‌بندی عمودی را اینجا رها کنید (مثلاً اداره، ریسک، نام حسابرس)
                  </div>
                ) : (
                  <div className="space-y-1.5">
                    {rowFields.map((rf, idx) => {
                      const meta = colMap.get(rf.fieldName)
                      return (
                        <div
                          key={`${rf.fieldName}_${idx}`}
                          className="bg-white border border-indigo-200 rounded-lg px-2.5 py-1.5 text-xs flex items-center justify-between gap-1.5 shadow-2xs"
                        >
                          <div className="flex items-center gap-1.5 min-w-0">
                            <span className="text-[10px] font-mono bg-indigo-50 text-indigo-700 px-1.5 py-0.5 rounded font-bold">
                              {toPersianDigits(idx + 1)}
                            </span>
                            <span className="font-bold text-slate-800 truncate">
                              {meta?.persianLabel || rf.fieldName}
                            </span>
                          </div>

                          <div className="flex items-center gap-1 shrink-0">
                            {meta?.dataType === 'date' && (
                              <select
                                value={rf.dateGranularity || 'exact'}
                                onChange={(e) => {
                                  const next = [...rowFields]
                                  next[idx] = { ...rf, dateGranularity: e.target.value as PivotDateGranularity }
                                  onChangeRowFields(next)
                                }}
                                className="text-[10px] border border-slate-200 rounded px-1 py-0.5 bg-slate-50 font-semibold"
                              >
                                <option value="exact">تاریخ دقیق</option>
                                <option value="year">فقط سال</option>
                                <option value="yearMonth">سال و ماه</option>
                              </select>
                            )}

                            <button
                              type="button"
                              onClick={() => {
                                const next = [...rowFields]
                                next[idx] = { ...rf, sortDirection: cycleSort(rf.sortDirection) }
                                onChangeRowFields(next)
                              }}
                              title={`مرتب‌سازی فعلی: ${SORT_LABELS[rf.sortDirection]}`}
                              className="inline-flex items-center gap-1 text-[10px] px-1.5 py-0.5 rounded bg-slate-100 hover:bg-indigo-100 text-slate-700 cursor-pointer"
                            >
                              <ArrowUpDown className="w-3 h-3" />
                              <span className="hidden sm:inline">{SORT_LABELS[rf.sortDirection]}</span>
                            </button>

                            {idx > 0 && (
                              <button
                                type="button"
                                onClick={() => onChangeRowFields(moveItem(rowFields, idx, -1))}
                                className="p-0.5 text-slate-400 hover:text-slate-700 cursor-pointer"
                              >
                                <ArrowUp className="w-3 h-3" />
                              </button>
                            )}
                            {idx < rowFields.length - 1 && (
                              <button
                                type="button"
                                onClick={() => onChangeRowFields(moveItem(rowFields, idx, 1))}
                                className="p-0.5 text-slate-400 hover:text-slate-700 cursor-pointer"
                              >
                                <ArrowDown className="w-3 h-3" />
                              </button>
                            )}
                            <button
                              type="button"
                              onClick={() => onChangeRowFields(rowFields.filter((_, i) => i !== idx))}
                              className="p-0.5 text-slate-400 hover:text-rose-600 cursor-pointer"
                            >
                              <X className="w-3.5 h-3.5" />
                            </button>
                          </div>
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>

              {/* Zone 2: Columns */}
              <div
                onDragOver={(e) => {
                  e.preventDefault()
                  setDragOverZone('columns')
                }}
                onDragLeave={() => setDragOverZone(null)}
                onDrop={(e) => handleDropOnZone(e, 'columns')}
                className={`rounded-xl border-2 border-dashed p-3 transition-colors min-h-[175px] flex flex-col ${
                  dragOverZone === 'columns'
                    ? 'border-emerald-500 bg-emerald-50/70'
                    : 'border-slate-200 bg-slate-50/40'
                }`}
              >
                <div className="flex items-center justify-between mb-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-extrabold text-emerald-900">
                    <Columns className="w-3.5 h-3.5 text-emerald-600" />
                    <span>ستون‌ها (Columns)</span>
                  </span>
                  <div className="flex items-center gap-1.5 text-[10px]">
                    <span className="text-slate-400">سقف:</span>
                    <select
                      value={maxColumnBuckets}
                      onChange={(e) => onChangeMaxColumnBuckets(Number(e.target.value))}
                      className="border border-slate-200 rounded bg-white px-1 py-0.5 font-mono text-[10px]"
                    >
                      <option value={15}>۱۵</option>
                      <option value={30}>۳۰</option>
                      <option value={50}>۵۰</option>
                    </select>
                  </div>
                </div>

                {columnFields.length === 0 ? (
                  <div className="flex-1 flex items-center justify-center text-[11px] text-slate-400 text-center px-3">
                    اختیاری: برای جدول ماتریسی دوبعدی یک فیلد دسته‌بندی (مثلاً وضعیت یا منبع) قرار دهید
                  </div>
                ) : (
                  <div className="space-y-1.5">
                    {columnFields.map((cf, idx) => {
                      const meta = colMap.get(cf.fieldName)
                      return (
                        <div
                          key={`${cf.fieldName}_${idx}`}
                          className="bg-white border border-emerald-200 rounded-lg px-2.5 py-1.5 text-xs flex items-center justify-between gap-1.5 shadow-2xs"
                        >
                          <span className="font-bold text-slate-800 truncate">
                            {meta?.persianLabel || cf.fieldName}
                          </span>

                          <div className="flex items-center gap-1 shrink-0">
                            {meta?.dataType === 'date' && (
                              <select
                                value={cf.dateGranularity || 'exact'}
                                onChange={(e) => {
                                  const next = [...columnFields]
                                  next[idx] = { ...cf, dateGranularity: e.target.value as PivotDateGranularity }
                                  onChangeColumnFields(next)
                                }}
                                className="text-[10px] border border-slate-200 rounded px-1 py-0.5 bg-slate-50 font-semibold"
                              >
                                <option value="exact">تاریخ دقیق</option>
                                <option value="year">فقط سال</option>
                                <option value="yearMonth">سال و ماه</option>
                              </select>
                            )}

                            <button
                              type="button"
                              onClick={() => {
                                const next = [...columnFields]
                                next[idx] = { ...cf, sortDirection: cycleSort(cf.sortDirection) }
                                onChangeColumnFields(next)
                              }}
                              title={`مرتب‌سازی فعلی: ${SORT_LABELS[cf.sortDirection]}`}
                              className="inline-flex items-center gap-1 text-[10px] px-1.5 py-0.5 rounded bg-slate-100 hover:bg-emerald-100 text-slate-700 cursor-pointer"
                            >
                              <ArrowUpDown className="w-3 h-3" />
                              <span className="hidden sm:inline">{SORT_LABELS[cf.sortDirection]}</span>
                            </button>

                            <button
                              type="button"
                              onClick={() => onChangeColumnFields(columnFields.filter((_, i) => i !== idx))}
                              className="p-0.5 text-slate-400 hover:text-rose-600 cursor-pointer"
                            >
                              <X className="w-3.5 h-3.5" />
                            </button>
                          </div>
                        </div>
                      )
                    })}

                    <label className="flex items-center gap-1.5 text-[10px] text-slate-600 pt-1 cursor-pointer select-none">
                      <input
                        type="checkbox"
                        checked={groupOverflowAsOther}
                        onChange={(e) => onChangeGroupOverflowAsOther(e.target.checked)}
                        className="rounded border-slate-300 text-emerald-600 focus:ring-emerald-500"
                      />
                      <span>در صورت بیش از سقف ستون، مابقی در «سایر مقادیر» جمع شود</span>
                    </label>
                  </div>
                )}
              </div>

              {/* Zone 3: Values */}
              <div
                onDragOver={(e) => {
                  e.preventDefault()
                  setDragOverZone('values')
                }}
                onDragLeave={() => setDragOverZone(null)}
                onDrop={(e) => handleDropOnZone(e, 'values')}
                className={`rounded-xl border-2 border-dashed p-3 transition-colors min-h-[175px] flex flex-col ${
                  dragOverZone === 'values'
                    ? 'border-amber-500 bg-amber-50/70'
                    : 'border-slate-200 bg-slate-50/40'
                }`}
              >
                <div className="flex items-center justify-between mb-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-extrabold text-amber-900">
                    <Calculator className="w-3.5 h-3.5 text-amber-600" />
                    <span>مقادیر و محاسبات (Values)</span>
                  </span>
                  <span className="text-[10px] text-slate-400">حداکثر ۴ شاخص</span>
                </div>

                {valueFields.length === 0 ? (
                  <div className="flex-1 flex items-center justify-center text-[11px] text-slate-400 text-center px-3">
                    حداقل یک شاخص (تعداد، مجموع، میانگین یا تعداد یکتا) اضافه کنید
                  </div>
                ) : (
                  <div className="space-y-1.5">
                    {valueFields.map((vf, idx) => {
                      const meta = colMap.get(vf.fieldName)
                      const isRowCount = vf.fieldName === '_row_count'
                      const isDate = meta?.dataType === 'date'
                      return (
                        <div
                          key={`${vf.fieldName}_${idx}`}
                          className="bg-white border border-amber-200 rounded-lg px-2.5 py-1.5 text-xs flex flex-col gap-1.5 shadow-2xs"
                        >
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-bold text-slate-800 truncate">
                              {isRowCount ? 'تعداد رکوردها' : meta?.persianLabel || vf.fieldName}
                            </span>
                            {valueFields.length > 1 && (
                              <button
                                type="button"
                                onClick={() => onChangeValueFields(valueFields.filter((_, i) => i !== idx))}
                                className="p-0.5 text-slate-400 hover:text-rose-600 cursor-pointer"
                              >
                                <X className="w-3.5 h-3.5" />
                              </button>
                            )}
                          </div>

                          <div className="flex items-center gap-1.5 flex-wrap">
                            <select
                              value={vf.aggregation}
                              disabled={isRowCount}
                              onChange={(e) => {
                                const next = [...valueFields]
                                next[idx] = { ...vf, aggregation: e.target.value as PivotAggregationType }
                                onChangeValueFields(next)
                              }}
                              className="text-[10px] font-bold border border-slate-200 rounded-md px-1.5 py-0.5 bg-amber-50 text-amber-900 disabled:opacity-70"
                            >
                              <option value="Count">{AGGREGATION_LABELS.Count}</option>
                              {!isRowCount && <option value="CountDistinct">{AGGREGATION_LABELS.CountDistinct}</option>}
                              {!isRowCount && !isDate && <option value="Sum">{AGGREGATION_LABELS.Sum}</option>}
                              {!isRowCount && !isDate && <option value="Average">{AGGREGATION_LABELS.Average}</option>}
                              {!isRowCount && !isDate && <option value="Min">{AGGREGATION_LABELS.Min}</option>}
                              {!isRowCount && !isDate && <option value="Max">{AGGREGATION_LABELS.Max}</option>}
                            </select>

                            <select
                              value={vf.showAs}
                              onChange={(e) => {
                                const next = [...valueFields]
                                next[idx] = { ...vf, showAs: e.target.value as PivotShowAsType }
                                onChangeValueFields(next)
                              }}
                              className="text-[10px] font-semibold border border-slate-200 rounded-md px-1.5 py-0.5 bg-slate-50 text-slate-700"
                            >
                              {Object.entries(SHOW_AS_LABELS).map(([k, label]) => (
                                <option key={k} value={k}>
                                  {label}
                                </option>
                              ))}
                            </select>
                          </div>
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>

              {/* Zone 4: Slicers / Pivot Filters */}
              <div
                onDragOver={(e) => {
                  e.preventDefault()
                  setDragOverZone('filters')
                }}
                onDragLeave={() => setDragOverZone(null)}
                onDrop={(e) => handleDropOnZone(e, 'filters')}
                className={`rounded-xl border-2 border-dashed p-3 transition-colors min-h-[175px] flex flex-col relative ${
                  dragOverZone === 'filters'
                    ? 'border-sky-500 bg-sky-50/70'
                    : 'border-slate-200 bg-slate-50/40'
                }`}
              >
                <div className="flex items-center justify-between mb-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-extrabold text-sky-900">
                    <Filter className="w-3.5 h-3.5 text-sky-600" />
                    <span>فیلترهای برش‌گر (Slicers)</span>
                  </span>
                  <span className="text-[10px] text-slate-400">چندانتخابی اکسل</span>
                </div>

                {pivotFilters.length === 0 ? (
                  <div className="flex-1 flex items-center justify-center text-[11px] text-slate-400 text-center px-3">
                    فیلدها را برای تیک زدن مقادیر مجاز اینجا قرار دهید
                  </div>
                ) : (
                  <div className="space-y-1.5">
                    {pivotFilters.map((pf) => {
                      const meta = colMap.get(pf.fieldName)
                      const isOpen = openSlicerField === pf.fieldName
                      const cachedVals = slicerValuesCache[pf.fieldName] || []
                      const visibleSlicerVals = cachedVals.filter(
                        (v) => !slicerSearch.trim() || v.toLowerCase().includes(slicerSearch.trim().toLowerCase())
                      )

                      return (
                        <div key={pf.fieldName} className="relative">
                          <div className="bg-white border border-sky-200 rounded-lg px-2.5 py-1.5 text-xs flex items-center justify-between gap-2 shadow-2xs">
                            <button
                              type="button"
                              onClick={() => setOpenSlicerField(isOpen ? null : pf.fieldName)}
                              className="flex items-center gap-1.5 min-w-0 flex-1 text-right cursor-pointer"
                            >
                              <span className="font-bold text-slate-800 truncate">
                                {meta?.persianLabel || pf.fieldName}
                              </span>
                              {pf.selectedValues.length > 0 ? (
                                <span className="text-[10px] bg-sky-100 text-sky-800 px-1.5 py-0.5 rounded font-bold shrink-0">
                                  {toPersianDigits(pf.selectedValues.length)} مورد
                                </span>
                              ) : (
                                <span className="text-[10px] text-slate-400 shrink-0">همه مقادیر</span>
                              )}
                            </button>

                            <button
                              type="button"
                              onClick={() => {
                                if (isOpen) setOpenSlicerField(null)
                                onChangePivotFilters(pivotFilters.filter((f) => f.fieldName !== pf.fieldName))
                              }}
                              className="p-0.5 text-slate-400 hover:text-rose-600 cursor-pointer"
                            >
                              <X className="w-3.5 h-3.5" />
                            </button>
                          </div>

                          {isOpen && (
                            <div className="mt-1 rounded-xl border border-slate-200 bg-white shadow-xl p-2.5 z-30 space-y-2">
                              <div className="flex items-center gap-1.5">
                                <input
                                  type="text"
                                  value={slicerSearch}
                                  onChange={(e) => setSlicerSearch(e.target.value)}
                                  placeholder="جستجو در مقادیر..."
                                  className="flex-1 text-[11px] px-2 py-1 rounded-lg border border-slate-200 focus:outline-none focus:border-sky-500"
                                />
                                <button
                                  type="button"
                                  onClick={() => loadSlicerOptions(pf.fieldName, slicerSearch)}
                                  className="text-[10px] font-bold px-2 py-1 rounded-lg bg-sky-50 text-sky-700 hover:bg-sky-100 cursor-pointer"
                                >
                                  جستجو
                                </button>
                              </div>

                              <div className="flex items-center justify-between text-[10px] border-b border-slate-100 pb-1">
                                <button
                                  type="button"
                                  onClick={() =>
                                    onChangePivotFilters(
                                      pivotFilters.map((f) =>
                                        f.fieldName === pf.fieldName ? { ...f, selectedValues: [] } : f
                                      )
                                    )
                                  }
                                  className="text-sky-700 font-bold hover:underline cursor-pointer"
                                >
                                  پاکسازی انتخاب (همه)
                                </button>
                                <button
                                  type="button"
                                  onClick={() => setOpenSlicerField(null)}
                                  className="text-slate-500 font-bold hover:text-slate-800 cursor-pointer"
                                >
                                  بستن
                                </button>
                              </div>

                              {slicerLoadingField === pf.fieldName ? (
                                <div className="py-4 flex items-center justify-center gap-1.5 text-[11px] text-slate-500">
                                  <Loader2 className="w-3.5 h-3.5 animate-spin text-sky-600" />
                                  <span>در حال دریافت مقادیر...</span>
                                </div>
                              ) : visibleSlicerVals.length === 0 ? (
                                <div className="py-3 text-center text-[11px] text-slate-400">مقداری یافت نشد</div>
                              ) : (
                                <div className="max-h-40 overflow-y-auto space-y-1">
                                  {visibleSlicerVals.map((val) => {
                                    const checked = pf.selectedValues.includes(val)
                                    return (
                                      <label
                                        key={val}
                                        className="flex items-center gap-2 px-1.5 py-1 rounded hover:bg-slate-50 text-[11px] cursor-pointer"
                                      >
                                        <span
                                          onClick={(e) => {
                                            e.preventDefault()
                                            toggleSlicerValue(pf.fieldName, val)
                                          }}
                                          className={`w-4 h-4 rounded border flex items-center justify-center shrink-0 ${
                                            checked
                                              ? 'bg-sky-600 border-sky-600 text-white'
                                              : 'bg-white border-slate-300'
                                          }`}
                                        >
                                          {checked && <Check className="w-3 h-3" />}
                                        </span>
                                        <span
                                          onClick={() => toggleSlicerValue(pf.fieldName, val)}
                                          className="truncate text-slate-700"
                                        >
                                          {val}
                                        </span>
                                      </label>
                                    )
                                  })}
                                </div>
                              )}
                            </div>
                          )}
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
