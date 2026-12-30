'use client'

import React, { useEffect, useState } from 'react'
import Link from 'next/link'
import {
  ArrowLeft,
  Calendar,
  Columns,
  Database,
  FileSpreadsheet,
  Loader2,
  X,
  AlertCircle,
  Rows3,
} from 'lucide-react'
import { reportingApi } from '@/lib/api/reporting'
import type { ReportDefinition, ReportExecutionResult } from '@/types/reporting'
import { formatIsoToJalali, toPersianDigits } from '@/lib/jalali'

interface ReportQuickPreviewModalProps {
  report: ReportDefinition | null
  isOpen: boolean
  onClose: () => void
}

function formatCellValue(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—'
  if (typeof value === 'boolean') return value ? 'بله' : 'خیر'
  if (typeof value === 'number') return value.toLocaleString('fa-IR')
  return String(value)
}

export function ReportQuickPreviewModal({
  report,
  isOpen,
  onClose,
}: ReportQuickPreviewModalProps) {
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [result, setResult] = useState<ReportExecutionResult | null>(null)

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && isOpen) onClose()
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [isOpen, onClose])

  useEffect(() => {
    if (!isOpen || !report) return
    let cancelled = false

    setLoading(true)
    setError(null)
    setResult(null)

    reportingApi
      .executeStandardReport(report.code, { pageNumber: 1, pageSize: 5 })
      .then((res) => {
        if (cancelled) return
        setResult(res)
      })
      .catch((err: unknown) => {
        if (cancelled) return
        const msg =
          typeof err === 'object' && err !== null && 'response' in err
            ? (err as { response?: { data?: { error?: string } } }).response?.data?.error
            : undefined
        setError(msg || 'خطا در دریافت نمونه داده‌های پیش‌نمایش گزارش')
      })
      .finally(() => {
        if (!cancelled) setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [isOpen, report])

  if (!isOpen || !report) return null

  const sourceKind = report.sourceKind || 'System'
  const visibleColumns = (result?.columns || report.columns || []).filter(
    (c) => c.isVisible !== false
  )
  const sampleRows = result?.rows || []
  const refDate = report.freshness?.effectiveReferenceDate || report.updatedAt || report.createdAt

  return (
    <div
      className="fixed inset-0 z-50 bg-slate-900/50 backdrop-blur-[1px] flex items-center justify-center p-3 sm:p-5"
      dir="rtl"
      onClick={onClose}
    >
      <div
        onClick={(e) => e.stopPropagation()}
        className="bg-white rounded-2xl shadow-2xl border border-slate-200 w-full max-w-5xl max-h-[88vh] flex flex-col overflow-hidden animate-in fade-in zoom-in-95 duration-150"
      >
        {/* Header */}
        <div className="px-5 py-4 bg-slate-900 text-white flex items-start justify-between gap-3 shrink-0">
          <div className="min-w-0">
            <div className="flex items-center gap-2 flex-wrap">
              <h2 className="text-base font-extrabold truncate">{report.title}</h2>
              <span
                dir="ltr"
                className="font-mono text-[10px] px-2 py-0.5 rounded-md bg-slate-800 text-amber-300 border border-slate-700"
              >
                {report.code}
              </span>
              <span className="inline-flex items-center gap-1 text-[10px] px-2 py-0.5 rounded-full bg-white/10 text-slate-200">
                {sourceKind === 'SqlServer' ? (
                  <Database className="w-3 h-3 text-sky-300" />
                ) : (
                  <FileSpreadsheet className="w-3 h-3 text-emerald-300" />
                )}
                {sourceKind === 'SqlServer'
                  ? 'SQL Server زنده'
                  : sourceKind === 'Excel'
                    ? 'اکسل / مجموعه داده'
                    : 'سیستمی'}
              </span>
            </div>
            {report.description && (
              <p className="text-xs text-slate-300 mt-1 line-clamp-2">{report.description}</p>
            )}
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="بستن پیش‌نمایش"
            className="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors cursor-pointer shrink-0"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Metadata Strip */}
        <div className="px-5 py-2.5 bg-slate-50 border-b border-slate-200 flex flex-wrap items-center gap-x-5 gap-y-1.5 text-[11px] text-slate-600 shrink-0">
          <span className="inline-flex items-center gap-1.5 font-medium">
            <Rows3 className="w-3.5 h-3.5 text-amber-600" />
            تعداد کل ردیف‌ها:{' '}
            <strong className="text-slate-900">
              {result ? toPersianDigits(result.totalRowCount.toLocaleString('en-US')) : '...'}
            </strong>
          </span>
          <span className="inline-flex items-center gap-1.5 font-medium">
            <Columns className="w-3.5 h-3.5 text-indigo-600" />
            تعداد ستون‌ها:{' '}
            <strong className="text-slate-900">{toPersianDigits(visibleColumns.length)}</strong>
          </span>
          {refDate && (
            <span className="inline-flex items-center gap-1.5 font-medium">
              <Calendar className="w-3.5 h-3.5 text-teal-600" />
              آخرین بروزرسانی:{' '}
              <strong className="text-slate-900">{formatIsoToJalali(refDate, true)}</strong>
            </span>
          )}
          <div className="flex items-center gap-1 ms-auto flex-wrap">
            {report.resolvedCapabilities?.showPivotTab && (
              <span className="px-2 py-0.5 rounded-full bg-amber-50 text-amber-800 border border-amber-200 text-[10px] font-bold">
                Pivot
              </span>
            )}
            {report.resolvedCapabilities?.showExecutiveKpiTab && (
              <span className="px-2 py-0.5 rounded-full bg-sky-50 text-sky-800 border border-sky-200 text-[10px] font-bold">
                KPI
              </span>
            )}
            {report.resolvedCapabilities?.showPerformanceTab && (
              <span className="px-2 py-0.5 rounded-full bg-purple-50 text-purple-800 border border-purple-200 text-[10px] font-bold">
                کارنامه
              </span>
            )}
          </div>
        </div>

        {/* Column Chips */}
        {visibleColumns.length > 0 && (
          <div className="px-5 py-2 border-b border-slate-100 flex items-center gap-1.5 overflow-x-auto shrink-0">
            <span className="text-[10px] font-bold text-slate-400 shrink-0">ستون‌ها:</span>
            {visibleColumns.slice(0, 18).map((c) => (
              <span
                key={c.fieldName}
                className="px-2 py-0.5 rounded-md bg-slate-100 text-slate-700 text-[10px] font-medium whitespace-nowrap shrink-0"
              >
                {c.persianLabel}
              </span>
            ))}
            {visibleColumns.length > 18 && (
              <span className="text-[10px] text-slate-400 whitespace-nowrap shrink-0">
                +{toPersianDigits(visibleColumns.length - 18)} ستون دیگر
              </span>
            )}
          </div>
        )}

        {/* 5-Row Sample Table */}
        <div className="flex-1 overflow-auto p-4 bg-white min-h-[180px]">
          {loading ? (
            <div className="py-12 flex flex-col items-center justify-center gap-2 text-slate-500">
              <Loader2 className="w-7 h-7 animate-spin text-amber-500" />
              <span className="text-xs font-medium">در حال دریافت ۵ ردیف نمونه...</span>
            </div>
          ) : error ? (
            <div className="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-xs flex items-start gap-2">
              <AlertCircle className="w-4 h-4 shrink-0 mt-0.5" />
              <span>{error}</span>
            </div>
          ) : sampleRows.length === 0 ? (
            <div className="py-12 text-center text-xs text-slate-400">
              هیچ ردیف داده‌ای برای نمایش نمونه وجود ندارد.
            </div>
          ) : (
            <div className="overflow-x-auto rounded-xl border border-slate-200">
              <table className="w-full text-xs text-right border-collapse">
                <thead>
                  <tr className="bg-slate-900 text-white">
                    <th className="py-2.5 px-3 text-center text-[11px] font-bold text-slate-400 w-10">
                      #
                    </th>
                    {visibleColumns.map((col) => (
                      <th
                        key={col.fieldName}
                        className="py-2.5 px-3 text-[11px] font-bold whitespace-nowrap"
                      >
                        {col.persianLabel}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {sampleRows.map((row, idx) => (
                    <tr key={idx} className="odd:bg-white even:bg-slate-50/50 hover:bg-amber-50/40">
                      <td className="py-2 px-3 text-center text-[11px] text-slate-400 font-mono">
                        {toPersianDigits(idx + 1)}
                      </td>
                      {visibleColumns.map((col) => (
                        <td
                          key={col.fieldName}
                          className="py-2 px-3 text-[11px] text-slate-800 max-w-[220px] truncate whitespace-nowrap"
                          title={formatCellValue(row[col.fieldName])}
                        >
                          {formatCellValue(row[col.fieldName])}
                        </td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="px-5 py-3 bg-slate-50 border-t border-slate-200 flex items-center justify-between gap-2 shrink-0">
          <span className="text-[10px] text-slate-500">
            پیش‌نمایش سریع وضعیت «دیده‌نشده» را تغییر نمی‌دهد.
          </span>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={onClose}
              className="px-3.5 py-2 rounded-xl bg-white hover:bg-slate-100 text-slate-700 border border-slate-200 text-xs font-bold transition-colors cursor-pointer"
            >
              بستن
            </button>
            <Link
              href={`/reporting/standard/${encodeURIComponent(report.code)}`}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-amber-500 hover:bg-amber-600 text-slate-950 text-xs font-extrabold transition-colors shadow-xs"
            >
              <span>باز کردن گزارش کامل</span>
              <ArrowLeft className="w-3.5 h-3.5" />
            </Link>
          </div>
        </div>
      </div>
    </div>
  )
}
