'use client'

import React, { useEffect, useMemo, useRef, useState } from 'react'
import {
  Database,
  Eye,
  Filter,
  FolderArchive,
  Loader2,
  RefreshCw,
  Search,
  ChevronRight,
  ChevronLeft,
  ChevronsRight,
  ChevronsLeft,
  ArrowUp,
  ArrowDown,
  ArrowUpDown,
  X,
  Columns3,
  RotateCcw,
  GripVertical,
} from 'lucide-react'
import { toEnglishDigits, toPersianDigits } from '@/lib/jalali'
import { fmtFaNum } from '@/lib/taxDebtEngine'
import type { TaxSqlStatementSource } from '@/types/taxDebt'

export interface TaxDebtDirectoryRow {
  key: string
  dossierId?: string
  nationalId: string
  taxpayerName: string
  taxOffice?: string | null
  taxSource?: string | null
  economicCode?: string | null
  yearsSpan?: string | null
  rowCount: number
  totalDebit: number
  totalCredit: number
  netBalance: number
  sourceTypeLabel?: string
  updatedAt?: string | null
}

type ColumnKey =
  | 'taxpayerName'
  | 'nationalId'
  | 'taxOffice'
  | 'taxSource'
  | 'economicCode'
  | 'yearsSpan'
  | 'rowCount'
  | 'totalDebit'
  | 'totalCredit'
  | 'netBalance'
  | 'updatedAt'

type SortField =
  | 'taxpayerName'
  | 'nationalId'
  | 'taxOffice'
  | 'taxSource'
  | 'rowCount'
  | 'totalDebit'
  | 'totalCredit'
  | 'netBalance'
  | 'updatedAt'

const DIRECTORY_COLUMNS: Array<{ key: ColumnKey; label: string }> = [
  { key: 'taxpayerName', label: 'نام مؤدی' },
  { key: 'nationalId', label: 'شناسه ملی' },
  { key: 'taxOffice', label: 'واحد مالیاتی' },
  { key: 'taxSource', label: 'منبع مالیاتی' },
  { key: 'economicCode', label: 'کد اقتصادی (TIN)' },
  { key: 'yearsSpan', label: 'سنوات' },
  { key: 'rowCount', label: 'تعداد اسناد' },
  { key: 'totalDebit', label: 'بدهکار (ریال)' },
  { key: 'totalCredit', label: 'بستانکار (ریال)' },
  { key: 'netBalance', label: 'مانده خالص (ریال)' },
  { key: 'updatedAt', label: 'آخرین بروزرسانی' },
]

const COLUMN_LABEL_MAP: Record<ColumnKey, string> = DIRECTORY_COLUMNS.reduce(
  (acc, c) => {
    acc[c.key] = c.label
    return acc
  },
  {} as Record<ColumnKey, string>
)

const ALL_COLUMN_KEYS: ColumnKey[] = DIRECTORY_COLUMNS.map((c) => c.key)
const STORAGE_VISIBLE_KEY = 'taxDebtDirectoryVisibleColumns_v1'
const STORAGE_ORDER_KEY = 'taxDebtDirectoryColumnOrder_v1'

function reorderColumns(order: ColumnKey[], source: ColumnKey, target: ColumnKey): ColumnKey[] {
  if (source === target) return order
  const next = [...order]
  const fromIdx = next.indexOf(source)
  const toIdx = next.indexOf(target)
  if (fromIdx < 0 || toIdx < 0) return order
  const [moved] = next.splice(fromIdx, 1)
  next.splice(toIdx, 0, moved)
  return next
}

const tehranDateTimeFmt = new Intl.DateTimeFormat('fa-IR', {
  timeZone: 'Asia/Tehran',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
})

function formatUpdatedAt(iso?: string | null): string {
  if (!iso) return '—'
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return '—'
  return tehranDateTimeFmt.format(d)
}

interface TaxDebtDirectoryGridProps {
  mode: 'local' | 'sql'
  selectedSqlSourceId: string
  sqlSources: TaxSqlStatementSource[]
  canUseSql: boolean
  rows: TaxDebtDirectoryRow[]
  loading: boolean
  loadingRowKey: string | null
  error?: string | null
  sqlTotalTaxpayers?: number
  sqlPageNumber?: number
  sqlTotalPages?: number
  sqlPageSize?: number
  sqlSearch?: string
  onSwitchToLocal: () => void
  onSelectSqlSource: (sourceId: string) => void
  onRefresh: () => void
  onOpenRow: (row: TaxDebtDirectoryRow) => void
  onSqlSearchChange?: (q: string) => void
  onSqlPageChange?: (page: number) => void
  onSqlPageSizeChange?: (size: number) => void
  onOpenImportModal: () => void
}

const DEFAULT_FILTERS = {
  taxpayerName: '',
  nationalId: '',
  taxOffice: '',
  taxSource: '',
  economicCode: '',
  yearsSpan: '',
}

export function TaxDebtDirectoryGrid({
  mode,
  selectedSqlSourceId,
  sqlSources,
  canUseSql,
  rows,
  loading,
  loadingRowKey,
  error,
  sqlTotalTaxpayers = 0,
  sqlPageNumber = 1,
  sqlTotalPages = 1,
  sqlPageSize = 50,
  sqlSearch = '',
  onSwitchToLocal,
  onSelectSqlSource,
  onRefresh,
  onOpenRow,
  onSqlSearchChange,
  onSqlPageChange,
  onSqlPageSizeChange,
  onOpenImportModal,
}: TaxDebtDirectoryGridProps) {
  const [globalSearch, setGlobalSearch] = useState('')
  const [colFilters, setColFilters] = useState(DEFAULT_FILTERS)
  const [sortField, setSortField] = useState<SortField>('netBalance')
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('desc')
  const [localPage, setLocalPage] = useState(1)
  const [localPageSize, setLocalPageSize] = useState(50)

  const [visibleCols, setVisibleCols] = useState<ColumnKey[]>(ALL_COLUMN_KEYS)
  const [columnOrder, setColumnOrder] = useState<ColumnKey[]>(ALL_COLUMN_KEYS)
  const [colsHydrated, setColsHydrated] = useState(false)
  const [colMenuOpen, setColMenuOpen] = useState(false)
  const [draggedCol, setDraggedCol] = useState<ColumnKey | null>(null)
  const [dragOverCol, setDragOverCol] = useState<ColumnKey | null>(null)
  const colMenuRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    try {
      const rawVisible = localStorage.getItem(STORAGE_VISIBLE_KEY)
      if (rawVisible) {
        const parsed = JSON.parse(rawVisible)
        if (Array.isArray(parsed)) {
          const valid = parsed.filter((k): k is ColumnKey => ALL_COLUMN_KEYS.includes(k as ColumnKey))
          if (valid.length > 0) setVisibleCols(valid)
        }
      }
      const rawOrder = localStorage.getItem(STORAGE_ORDER_KEY)
      if (rawOrder) {
        const parsed = JSON.parse(rawOrder)
        if (Array.isArray(parsed)) {
          const valid = parsed.filter((k): k is ColumnKey => ALL_COLUMN_KEYS.includes(k as ColumnKey))
          const missing = ALL_COLUMN_KEYS.filter((k) => !valid.includes(k))
          if (valid.length > 0) setColumnOrder([...valid, ...missing])
        }
      }
    } catch {
      // Ignore corrupt storage
    } finally {
      setColsHydrated(true)
    }
  }, [])

  useEffect(() => {
    if (!colsHydrated) return
    try {
      localStorage.setItem(STORAGE_VISIBLE_KEY, JSON.stringify(visibleCols))
    } catch {
      // Ignore storage quota errors
    }
  }, [visibleCols, colsHydrated])

  useEffect(() => {
    if (!colsHydrated) return
    try {
      localStorage.setItem(STORAGE_ORDER_KEY, JSON.stringify(columnOrder))
    } catch {
      // Ignore storage quota errors
    }
  }, [columnOrder, colsHydrated])

  useEffect(() => {
    if (!colMenuOpen) return
    const handleOutside = (e: MouseEvent) => {
      if (colMenuRef.current && !colMenuRef.current.contains(e.target as Node)) {
        setColMenuOpen(false)
      }
    }
    document.addEventListener('mousedown', handleOutside)
    return () => document.removeEventListener('mousedown', handleOutside)
  }, [colMenuOpen])

  const isColVisible = (key: ColumnKey) => visibleCols.includes(key)

  const toggleColumn = (key: ColumnKey) => {
    setVisibleCols((prev) => {
      if (prev.includes(key)) {
        if (prev.length <= 1) return prev
        return prev.filter((k) => k !== key)
      }
      return [...prev, key]
    })
  }

  const orderedVisibleColumns = useMemo(
    () => columnOrder.filter((k) => visibleCols.includes(k)),
    [columnOrder, visibleCols]
  )

  const handleDragStart = (key: ColumnKey, e: React.DragEvent) => {
    setDraggedCol(key)
    e.dataTransfer.effectAllowed = 'move'
    try {
      e.dataTransfer.setData('text/plain', key)
    } catch {
      // Ignore if dataTransfer is restricted
    }
  }

  const handleDragOver = (key: ColumnKey, e: React.DragEvent) => {
    e.preventDefault()
    e.dataTransfer.dropEffect = 'move'
    if (draggedCol && draggedCol !== key && dragOverCol !== key) {
      setDragOverCol(key)
    }
  }

  const handleDrop = (targetKey: ColumnKey, e: React.DragEvent) => {
    e.preventDefault()
    const sourceKey =
      draggedCol ||
      (ALL_COLUMN_KEYS.includes(e.dataTransfer.getData('text/plain') as ColumnKey)
        ? (e.dataTransfer.getData('text/plain') as ColumnKey)
        : null)
    if (sourceKey && sourceKey !== targetKey) {
      setColumnOrder((prev) => reorderColumns(prev, sourceKey, targetKey))
    }
    setDraggedCol(null)
    setDragOverCol(null)
  }

  const handleDragEnd = () => {
    setDraggedCol(null)
    setDragOverCol(null)
  }

  const hiddenCount = ALL_COLUMN_KEYS.length - visibleCols.length
  const emptyColSpan = 2 + orderedVisibleColumns.length

  const norm = (v?: string | null) => toEnglishDigits(v || '').trim().toLowerCase()

  const filteredLocalRows = useMemo(() => {
    const g = norm(globalSearch)
    const fName = norm(colFilters.taxpayerName)
    const fNid = norm(colFilters.nationalId)
    const fOffice = norm(colFilters.taxOffice)
    const fSource = norm(colFilters.taxSource)
    const fEco = norm(colFilters.economicCode)
    const fYears = norm(colFilters.yearsSpan)

    const out = rows.filter((r) => {
      if (g) {
        const hay = `${norm(r.taxpayerName)} ${norm(r.nationalId)} ${norm(r.taxOffice)} ${norm(r.taxSource)} ${norm(r.economicCode)}`
        if (!hay.includes(g)) return false
      }
      if (fName && !norm(r.taxpayerName).includes(fName)) return false
      if (fNid && !norm(r.nationalId).includes(fNid)) return false
      if (fOffice && !norm(r.taxOffice).includes(fOffice)) return false
      if (fSource && !norm(r.taxSource).includes(fSource)) return false
      if (fEco && !norm(r.economicCode).includes(fEco)) return false
      if (fYears && !norm(r.yearsSpan).includes(fYears)) return false
      return true
    })

    out.sort((a, b) => {
      let cmp = 0
      switch (sortField) {
        case 'taxpayerName':
          cmp = (a.taxpayerName || '').localeCompare(b.taxpayerName || '', 'fa')
          break
        case 'nationalId':
          cmp = (a.nationalId || '').localeCompare(b.nationalId || '')
          break
        case 'taxOffice':
          cmp = (a.taxOffice || '').localeCompare(b.taxOffice || '', 'fa')
          break
        case 'taxSource':
          cmp = (a.taxSource || '').localeCompare(b.taxSource || '', 'fa')
          break
        case 'rowCount':
          cmp = a.rowCount - b.rowCount
          break
        case 'totalDebit':
          cmp = a.totalDebit - b.totalDebit
          break
        case 'totalCredit':
          cmp = a.totalCredit - b.totalCredit
          break
        case 'updatedAt': {
          const ta = a.updatedAt ? Date.parse(a.updatedAt) : 0
          const tb = b.updatedAt ? Date.parse(b.updatedAt) : 0
          cmp = (Number.isNaN(ta) ? 0 : ta) - (Number.isNaN(tb) ? 0 : tb)
          break
        }
        case 'netBalance':
        default:
          cmp = a.netBalance - b.netBalance
          break
      }
      return sortDir === 'asc' ? cmp : -cmp
    })

    return out
  }, [rows, globalSearch, colFilters, sortField, sortDir])

  const effectiveTotalCount = mode === 'sql' ? sqlTotalTaxpayers : filteredLocalRows.length
  const effectivePageSize = mode === 'sql' ? sqlPageSize : localPageSize
  const effectiveTotalPages = mode === 'sql'
    ? Math.max(1, sqlTotalPages)
    : Math.max(1, Math.ceil(filteredLocalRows.length / localPageSize))
  const effectivePage = mode === 'sql'
    ? Math.min(Math.max(1, sqlPageNumber), effectiveTotalPages)
    : Math.min(Math.max(1, localPage), effectiveTotalPages)

  const displayedRows = useMemo(() => {
    if (mode === 'sql') return filteredLocalRows
    const start = (effectivePage - 1) * localPageSize
    return filteredLocalRows.slice(start, start + localPageSize)
  }, [mode, filteredLocalRows, effectivePage, localPageSize])

  const hasActiveFilters =
    Boolean(globalSearch.trim()) ||
    Object.values(colFilters).some((v) => v.trim().length > 0)

  const handleSort = (field: SortField) => {
    if (sortField === field) {
      setSortDir((prev) => (prev === 'asc' ? 'desc' : 'asc'))
    } else {
      setSortField(field)
      setSortDir(field === 'taxpayerName' || field === 'nationalId' ? 'asc' : 'desc')
    }
    setLocalPage(1)
  }

  const renderSortIcon = (field: SortField) => {
    if (sortField !== field) return <ArrowUpDown className="w-3 h-3 text-slate-400 shrink-0" />
    return sortDir === 'asc'
      ? <ArrowUp className="w-3 h-3 text-blue-700 shrink-0" />
      : <ArrowDown className="w-3 h-3 text-blue-700 shrink-0" />
  }

  const setPage = (p: number) => {
    const clamped = Math.min(Math.max(1, p), effectiveTotalPages)
    if (mode === 'sql') onSqlPageChange?.(clamped)
    else setLocalPage(clamped)
  }

  const setPageSize = (size: number) => {
    if (mode === 'sql') onSqlPageSizeChange?.(size)
    else {
      setLocalPageSize(size)
      setLocalPage(1)
    }
  }

  const clearFilters = () => {
    setGlobalSearch('')
    setColFilters(DEFAULT_FILTERS)
    setLocalPage(1)
    if (mode === 'sql') onSqlSearchChange?.('')
  }

  const renderHeaderCell = (key: ColumnKey) => {
    const isOver = dragOverCol === key && draggedCol !== key
    const isDragging = draggedCol === key
    const dragCls = `${isDragging ? 'opacity-50' : ''} ${
      isOver ? 'bg-blue-200 ring-2 ring-inset ring-blue-500' : 'hover:bg-sky-200/70'
    }`

    const commonProps = {
      'data-col-key': key,
      draggable: true,
      onDragStart: (e: React.DragEvent<HTMLTableCellElement>) => handleDragStart(key, e),
      onDragOver: (e: React.DragEvent<HTMLTableCellElement>) => handleDragOver(key, e),
      onDrop: (e: React.DragEvent<HTMLTableCellElement>) => handleDrop(key, e),
      onDragEnd: handleDragEnd,
      title: 'برای جابه‌جایی ستون بکشید و رها کنید',
    }

    const grip = <GripVertical className="w-3 h-3 text-slate-400 shrink-0 cursor-grab active:cursor-grabbing" />

    switch (key) {
      case 'taxpayerName':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('taxpayerName')}
            className={`min-w-[210px] px-2.5 py-2.5 border-l border-slate-300 text-right font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-between gap-1">
              <div className="flex items-center gap-1">
                {grip}
                <span>نام مؤدی</span>
              </div>
              {renderSortIcon('taxpayerName')}
            </div>
          </th>
        )
      case 'nationalId':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('nationalId')}
            className={`min-w-[135px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>شناسه ملی</span>
              {renderSortIcon('nationalId')}
            </div>
          </th>
        )
      case 'taxOffice':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('taxOffice')}
            className={`min-w-[160px] px-2.5 py-2.5 border-l border-slate-300 text-right font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-between gap-1">
              <div className="flex items-center gap-1">
                {grip}
                <span>واحد مالیاتی</span>
              </div>
              {renderSortIcon('taxOffice')}
            </div>
          </th>
        )
      case 'taxSource':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('taxSource')}
            className={`min-w-[160px] px-2.5 py-2.5 border-l border-slate-300 text-right font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-between gap-1">
              <div className="flex items-center gap-1">
                {grip}
                <span>منبع مالیاتی</span>
              </div>
              {renderSortIcon('taxSource')}
            </div>
          </th>
        )
      case 'economicCode':
        return (
          <th
            key={key}
            {...commonProps}
            className={`min-w-[135px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-grab active:cursor-grabbing ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>کد اقتصادی (TIN)</span>
            </div>
          </th>
        )
      case 'yearsSpan':
        return (
          <th
            key={key}
            {...commonProps}
            className={`min-w-[105px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-grab active:cursor-grabbing ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>سنوات</span>
            </div>
          </th>
        )
      case 'rowCount':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('rowCount')}
            className={`min-w-[95px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>تعداد اسناد</span>
              {renderSortIcon('rowCount')}
            </div>
          </th>
        )
      case 'totalDebit':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('totalDebit')}
            className={`min-w-[135px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>بدهکار (ریال)</span>
              {renderSortIcon('totalDebit')}
            </div>
          </th>
        )
      case 'totalCredit':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('totalCredit')}
            className={`min-w-[135px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>بستانکار (ریال)</span>
              {renderSortIcon('totalCredit')}
            </div>
          </th>
        )
      case 'netBalance':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('netBalance')}
            className={`min-w-[140px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>مانده خالص (ریال)</span>
              {renderSortIcon('netBalance')}
            </div>
          </th>
        )
      case 'updatedAt':
        return (
          <th
            key={key}
            {...commonProps}
            onClick={() => handleSort('updatedAt')}
            className={`min-w-[145px] px-2.5 py-2.5 border-l border-slate-300 text-center font-extrabold cursor-pointer ${dragCls}`}
          >
            <div className="flex items-center justify-center gap-1 whitespace-nowrap">
              {grip}
              <span>آخرین بروزرسانی</span>
              {renderSortIcon('updatedAt')}
            </div>
          </th>
        )
    }
  }

  const renderFilterCell = (key: ColumnKey) => {
    switch (key) {
      case 'taxpayerName':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.taxpayerName}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, taxpayerName: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="فیلتر نام..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
            />
          </th>
        )
      case 'nationalId':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.nationalId}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, nationalId: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="فیلتر شناسه..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500 text-center"
            />
          </th>
        )
      case 'taxOffice':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.taxOffice}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, taxOffice: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="فیلتر واحد..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
            />
          </th>
        )
      case 'taxSource':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.taxSource}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, taxSource: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="فیلتر منبع..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
            />
          </th>
        )
      case 'economicCode':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.economicCode}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, economicCode: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="فیلتر TIN..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500 text-center"
            />
          </th>
        )
      case 'yearsSpan':
        return (
          <th key={key} className="px-1.5 py-1.5 border-l border-slate-300">
            <input
              type="text"
              value={colFilters.yearsSpan}
              onChange={(e) => {
                setColFilters((prev) => ({ ...prev, yearsSpan: e.target.value }))
                setLocalPage(1)
              }}
              placeholder="سال..."
              className="w-full px-2 py-1 text-[11px] font-normal bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500 text-center"
            />
          </th>
        )
      default:
        return <th key={key} className="border-l border-slate-300" />
    }
  }

  const renderBodyCell = (row: TaxDebtDirectoryRow, key: ColumnKey) => {
    const netColor =
      row.netBalance > 0
        ? 'text-rose-700'
        : row.netBalance < 0
        ? 'text-emerald-700'
        : 'text-slate-700'

    switch (key) {
      case 'taxpayerName':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 font-bold text-slate-900">
            <div className="truncate max-w-[260px]" title={row.taxpayerName}>
              {row.taxpayerName}
            </div>
          </td>
        )
      case 'nationalId':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-center font-mono font-bold text-slate-800" dir="ltr">
            {row.nationalId || '—'}
          </td>
        )
      case 'taxOffice':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-slate-700">
            <div className="truncate max-w-[200px]" title={row.taxOffice || ''}>
              {row.taxOffice || '—'}
            </div>
          </td>
        )
      case 'taxSource':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-slate-700">
            <div className="truncate max-w-[200px]" title={row.taxSource || ''}>
              {row.taxSource || '—'}
            </div>
          </td>
        )
      case 'economicCode':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-center font-mono text-slate-700" dir="ltr">
            {row.economicCode || '—'}
          </td>
        )
      case 'yearsSpan':
        return (
          <td key={key} className="px-2.5 py-2 border-l border-slate-200 text-center text-slate-700 whitespace-nowrap">
            {row.yearsSpan ? toPersianDigits(row.yearsSpan) : '—'}
          </td>
        )
      case 'rowCount':
        return (
          <td key={key} className="px-2.5 py-2 border-l border-slate-200 text-center font-bold text-slate-800">
            {toPersianDigits(row.rowCount)}
          </td>
        )
      case 'totalDebit':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-left font-semibold text-slate-800 tabular-nums" dir="ltr">
            {fmtFaNum(row.totalDebit)}
          </td>
        )
      case 'totalCredit':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-left font-semibold text-slate-800 tabular-nums" dir="ltr">
            {fmtFaNum(row.totalCredit)}
          </td>
        )
      case 'netBalance':
        return (
          <td key={key} className={`px-3 py-2 border-l border-slate-200 text-left font-extrabold tabular-nums ${netColor}`} dir="ltr">
            {fmtFaNum(row.netBalance)}
          </td>
        )
      case 'updatedAt':
        return (
          <td key={key} className="px-3 py-2 border-l border-slate-200 text-center text-[11px] font-semibold text-slate-600 whitespace-nowrap">
            {formatUpdatedAt(row.updatedAt)}
          </td>
        )
    }
  }

  return (
    <section className="bg-white border border-slate-300 rounded-2xl shadow-sm overflow-hidden">
      {/* Toolbar */}
      <div className="px-4 py-3 bg-gradient-to-l from-sky-50 to-slate-50 border-b border-slate-300 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2.5">
          <div className="flex items-center gap-1.5 text-xs font-extrabold text-slate-800">
            {mode === 'sql' ? (
              <Database className="w-4 h-4 text-cyan-700" />
            ) : (
              <FolderArchive className="w-4 h-4 text-blue-700" />
            )}
            <span>منبع داده فعال:</span>
          </div>

          <select
            aria-label="انتخاب منبع داده دایرکتوری مؤدیان"
            value={mode === 'sql' ? `sql:${selectedSqlSourceId}` : 'local'}
            onChange={(e) => {
              const val = e.target.value
              if (val === 'local') {
                onSwitchToLocal()
              } else if (val.startsWith('sql:')) {
                onSelectSqlSource(val.slice(4))
              }
              setLocalPage(1)
            }}
            className="text-xs font-bold text-slate-800 bg-white border border-slate-300 rounded-lg px-2.5 py-1.5 focus:outline-none focus:border-blue-500 max-w-[280px]"
          >
            <option value="local">بایگانی و فایل‌های بارگذاری‌شده</option>
            {canUseSql &&
              sqlSources.map((src) => (
                <option key={src.id} value={`sql:${src.id}`}>
                  SQL Server: {src.title}
                </option>
              ))}
          </select>

          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-blue-100 text-blue-900 text-[11px] font-extrabold border border-blue-200">
            {toPersianDigits(effectiveTotalCount)} مؤدی یکتا
          </span>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute right-2.5 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={mode === 'sql' ? sqlSearch : globalSearch}
              onChange={(e) => {
                if (mode === 'sql') {
                  onSqlSearchChange?.(e.target.value)
                } else {
                  setGlobalSearch(e.target.value)
                  setLocalPage(1)
                }
              }}
              placeholder="جستجو در نام مؤدی، شناسه ملی..."
              className="w-56 sm:w-64 pr-8 pl-3 py-1.5 text-xs bg-white border border-slate-300 rounded-lg focus:outline-none focus:border-blue-500"
            />
          </div>

          {/* Column Visibility & Reorder Configurator */}
          <div className="relative" ref={colMenuRef}>
            <button
              type="button"
              onClick={() => setColMenuOpen((prev) => !prev)}
              className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg text-xs font-bold border transition-colors ${
                hiddenCount > 0 || colMenuOpen
                  ? 'bg-blue-50 border-blue-400 text-blue-800'
                  : 'bg-white border-slate-300 text-slate-700 hover:bg-slate-50'
              }`}
            >
              <Columns3 className="w-3.5 h-3.5" />
              <span>ستون‌ها</span>
              {hiddenCount > 0 && (
                <span className="px-1.5 py-0.2 rounded-full bg-blue-600 text-white text-[10px] font-extrabold">
                  {toPersianDigits(visibleCols.length)}/{toPersianDigits(ALL_COLUMN_KEYS.length)}
                </span>
              )}
            </button>

            {colMenuOpen && (
              <div className="absolute left-0 mt-1.5 w-64 bg-white border border-slate-300 rounded-xl shadow-xl z-40 overflow-hidden">
                <div className="px-3 py-2 bg-slate-50 border-b border-slate-200 flex items-center justify-between">
                  <div>
                    <div className="text-xs font-extrabold text-slate-800">تنظیم و چیدمان ستون‌ها</div>
                    <div className="text-[10px] text-slate-500">برای تغییر ترتیب بکشید و رها کنید</div>
                  </div>
                  <button
                    type="button"
                    onClick={() => setColMenuOpen(false)}
                    className="p-0.5 rounded text-slate-400 hover:text-slate-700"
                    aria-label="بستن"
                  >
                    <X className="w-3.5 h-3.5" />
                  </button>
                </div>

                <div className="max-h-72 overflow-y-auto p-2 space-y-1">
                  {columnOrder.map((key) => {
                    const checked = isColVisible(key)
                    const disableUncheck = checked && visibleCols.length <= 1
                    const isOver = dragOverCol === key && draggedCol !== key
                    const isDragging = draggedCol === key
                    return (
                      <div
                        key={key}
                        draggable
                        onDragStart={(e) => handleDragStart(key, e)}
                        onDragOver={(e) => handleDragOver(key, e)}
                        onDrop={(e) => handleDrop(key, e)}
                        onDragEnd={handleDragEnd}
                        className={`flex items-center gap-1.5 px-2 py-1.5 rounded-lg text-xs font-semibold border transition-colors ${
                          isDragging
                            ? 'opacity-50 border-dashed border-blue-400 bg-blue-50'
                            : isOver
                            ? 'border-blue-500 bg-blue-50'
                            : 'border-transparent hover:bg-sky-50'
                        }`}
                      >
                        <GripVertical className="w-3.5 h-3.5 text-slate-400 cursor-grab active:cursor-grabbing shrink-0" />
                        <label
                          className={`flex items-center gap-2 flex-1 min-w-0 ${
                            disableUncheck ? 'opacity-60 cursor-not-allowed' : 'cursor-pointer'
                          }`}
                        >
                          <input
                            type="checkbox"
                            checked={checked}
                            disabled={disableUncheck}
                            onChange={() => toggleColumn(key)}
                            className="rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                          />
                          <span className="text-slate-800 truncate">{COLUMN_LABEL_MAP[key]}</span>
                        </label>
                      </div>
                    )
                  })}
                </div>

                <div className="px-3 py-2 bg-slate-50 border-t border-slate-200 flex items-center justify-between gap-2 text-[11px]">
                  <button
                    type="button"
                    onClick={() => setVisibleCols(ALL_COLUMN_KEYS)}
                    className="font-bold text-blue-700 hover:underline"
                  >
                    نمایش همه
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setVisibleCols(ALL_COLUMN_KEYS)
                      setColumnOrder(ALL_COLUMN_KEYS)
                    }}
                    className="inline-flex items-center gap-1 font-semibold text-slate-600 hover:text-slate-900"
                  >
                    <RotateCcw className="w-3 h-3" />
                    <span>بازنشانی</span>
                  </button>
                </div>
              </div>
            )}
          </div>

          {hasActiveFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-[11px] font-bold bg-amber-50 border border-amber-300 text-amber-800 hover:bg-amber-100"
            >
              <X className="w-3.5 h-3.5" />
              <span>پاک کردن فیلتر</span>
            </button>
          )}

          <button
            type="button"
            onClick={onRefresh}
            disabled={loading}
            title="بروزرسانی فهرست"
            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-bold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
            <span className="hidden sm:inline">بروزرسانی</span>
          </button>
        </div>
      </div>

      {error && (
        <div className="px-4 py-2.5 bg-rose-50 border-b border-rose-200 text-xs font-bold text-rose-700">
          {error}
        </div>
      )}

      {/* Classic Dense Persian Enterprise Data Grid */}
      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-xs">
          <thead>
            {/* Column Headers (draggable) */}
            <tr className="bg-sky-100 text-slate-900 border-b border-slate-300 select-none">
              <th className="w-12 px-2 py-2.5 border-l border-slate-300 text-center font-extrabold sticky right-0 bg-sky-100 z-20 shadow-[4px_0_8px_-4px_rgba(15,23,42,0.12)]">
                ردیف
              </th>

              {orderedVisibleColumns.map(renderHeaderCell)}

              <th className="w-28 min-w-[108px] px-3 py-2.5 text-center font-extrabold sticky left-0 bg-sky-100 z-20 border-r border-slate-300 shadow-[-4px_0_8px_-4px_rgba(15,23,42,0.12)]">
                عملیات
              </th>
            </tr>

            {/* Inline Per-Column Filter Row */}
            <tr className="bg-slate-50 border-b border-slate-300">
              <th className="px-2 py-1.5 border-l border-slate-300 text-center text-slate-400 sticky right-0 bg-slate-50 z-20 shadow-[4px_0_8px_-4px_rgba(15,23,42,0.08)]">
                <Filter className="w-3.5 h-3.5 mx-auto" />
              </th>

              {orderedVisibleColumns.map(renderFilterCell)}

              <th className="sticky left-0 bg-slate-50 z-20 border-r border-slate-300 shadow-[-4px_0_8px_-4px_rgba(15,23,42,0.08)]" />
            </tr>
          </thead>

          <tbody>
            {loading ? (
              <tr>
                <td colSpan={emptyColSpan} className="py-12 text-center text-slate-500 font-bold">
                  <div className="inline-flex items-center gap-2">
                    <Loader2 className="w-4 h-4 animate-spin text-blue-600" />
                    <span>در حال دریافت فهرست مؤدیان...</span>
                  </div>
                </td>
              </tr>
            ) : displayedRows.length === 0 ? (
              <tr>
                <td colSpan={emptyColSpan} className="py-12 text-center text-slate-500">
                  <div className="text-xs font-bold mb-2">
                    {rows.length === 0
                      ? 'هیچ مؤدی‌ای از منبع داده متصل‌شده دریافت نشده است.'
                      : 'مؤدی‌ای مطابق با فیلترهای انتخاب‌شده یافت نشد.'}
                  </div>
                  {rows.length === 0 && (
                    <button
                      type="button"
                      onClick={onOpenImportModal}
                      className="mt-1 inline-flex items-center gap-1.5 px-4 py-2 rounded-xl text-xs font-bold bg-blue-600 text-white hover:bg-blue-700"
                    >
                      <span>بارگذاری / اتصال به منبع داده</span>
                    </button>
                  )}
                </td>
              </tr>
            ) : (
              displayedRows.map((row, idx) => {
                const absoluteIdx = (effectivePage - 1) * effectivePageSize + idx + 1
                const isRowLoading = loadingRowKey === row.key
                const zebraBg = idx % 2 === 0 ? 'bg-white' : 'bg-[#fffbeb]'

                return (
                  <tr
                    key={row.key}
                    className={`group ${zebraBg} hover:bg-sky-50 border-b border-slate-200 transition-colors`}
                  >
                    <td
                      className={`px-2 py-2 border-l border-slate-200 text-center font-bold text-slate-600 sticky right-0 z-10 ${zebraBg} group-hover:bg-sky-50 shadow-[4px_0_8px_-4px_rgba(15,23,42,0.08)]`}
                    >
                      {toPersianDigits(absoluteIdx)}
                    </td>

                    {orderedVisibleColumns.map((key) => renderBodyCell(row, key))}

                    <td
                      className={`px-2 py-1.5 text-center sticky left-0 z-10 border-r border-slate-200 ${zebraBg} group-hover:bg-sky-50 shadow-[-4px_0_8px_-4px_rgba(15,23,42,0.12)]`}
                    >
                      <button
                        type="button"
                        onClick={() => onOpenRow(row)}
                        disabled={loadingRowKey !== null}
                        className="inline-flex items-center justify-center gap-1 px-3 py-1.5 rounded-lg text-[11px] font-extrabold bg-blue-600 text-white hover:bg-blue-700 shadow-xs disabled:opacity-60 w-full"
                      >
                        {isRowLoading ? (
                          <Loader2 className="w-3.5 h-3.5 animate-spin" />
                        ) : (
                          <Eye className="w-3.5 h-3.5" />
                        )}
                        <span>مشاهده</span>
                      </button>
                    </td>
                  </tr>
                )
              })
            )}
          </tbody>
        </table>
      </div>

      {/* Bottom Pagination Bar */}
      <div className="px-4 py-2.5 bg-slate-100 border-t border-slate-300 flex flex-wrap items-center justify-between gap-3 text-xs">
        <div className="flex items-center gap-1.5">
          <button
            type="button"
            onClick={() => setPage(1)}
            disabled={effectivePage <= 1 || loading}
            className="p-1.5 rounded border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 disabled:opacity-40"
            title="صفحه اول"
          >
            <ChevronsRight className="w-3.5 h-3.5" />
          </button>
          <button
            type="button"
            onClick={() => setPage(effectivePage - 1)}
            disabled={effectivePage <= 1 || loading}
            className="p-1.5 rounded border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 disabled:opacity-40"
            title="صفحه قبل"
          >
            <ChevronRight className="w-3.5 h-3.5" />
          </button>

          <span className="px-1 text-slate-600 font-semibold">صفحه</span>
          <input
            type="number"
            min={1}
            max={effectiveTotalPages}
            value={effectivePage}
            onChange={(e) => {
              const n = parseInt(e.target.value, 10)
              if (!Number.isNaN(n)) setPage(n)
            }}
            className="w-14 px-1.5 py-1 text-center text-xs font-bold bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
          />
          <span className="px-1 text-slate-700 font-bold">
            از {toPersianDigits(effectiveTotalPages)} ({toPersianDigits(effectiveTotalCount)} مؤدی)
          </span>

          <button
            type="button"
            onClick={() => setPage(effectivePage + 1)}
            disabled={effectivePage >= effectiveTotalPages || loading}
            className="p-1.5 rounded border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 disabled:opacity-40"
            title="صفحه بعد"
          >
            <ChevronLeft className="w-3.5 h-3.5" />
          </button>
          <button
            type="button"
            onClick={() => setPage(effectiveTotalPages)}
            disabled={effectivePage >= effectiveTotalPages || loading}
            className="p-1.5 rounded border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 disabled:opacity-40"
            title="صفحه آخر"
          >
            <ChevronsLeft className="w-3.5 h-3.5" />
          </button>
        </div>

        <div className="flex items-center gap-2">
          <span className="text-slate-600 font-semibold">نمایش در هر صفحه:</span>
          <select
            value={effectivePageSize}
            onChange={(e) => setPageSize(Number(e.target.value))}
            className="px-2 py-1 text-xs font-bold bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
          >
            <option value={25}>{toPersianDigits(25)}</option>
            <option value={50}>{toPersianDigits(50)}</option>
            <option value={100}>{toPersianDigits(100)}</option>
          </select>
        </div>
      </div>
    </section>
  )
}
