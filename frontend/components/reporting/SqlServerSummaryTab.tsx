'use client'

import React, { useEffect, useState } from 'react'
import { BarChart3, Calculator, Loader2, AlertCircle, Layers, RefreshCw } from 'lucide-react'
import { sqlServerReportApi } from '@/lib/api/sqlServerReport'
import type { ReportColumnMetadata, ReportFilterParameters } from '@/types/reporting'
import type { SqlServerReportSummaryResult } from '@/types/sqlServerReport'
import { toPersianDigits } from '@/lib/jalali'

interface SqlServerSummaryTabProps {
  reportCode: string
  columns: ReportColumnMetadata[]
  filters: ReportFilterParameters
}

export function SqlServerSummaryTab({
  reportCode,
  columns,
  filters,
}: SqlServerSummaryTabProps) {
  const [groupByField, setGroupByField] = useState<string>('')
  const [summary, setSummary] = useState<SqlServerReportSummaryResult | null>(null)
  const [isLoading, setIsLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const groupableColumns = columns.filter(
    (c) => c.isVisible !== false && (c.dataType === 'badge' || c.dataType === 'string' || c.dataType === 'year')
  )

  const loadSummary = async (targetGroup?: string) => {
    setIsLoading(true)
    setError(null)
    try {
      const res = await sqlServerReportApi.getSummary(reportCode, {
        groupByField: targetGroup || groupByField || undefined,
        filterParameters: filters,
      })
      setSummary(res)
      if (!groupByField && res.groupByField) {
        setGroupByField(res.groupByField)
      }
    } catch (err: any) {
      setError(err.response?.data?.error || err.message || 'خطا در محاسبه خلاصه آماری و نمودار')
    } finally {
      setIsLoading(false)
    }
  }

  useEffect(() => {
    loadSummary()
  }, [
    reportCode,
    groupByField,
    filters.searchTerm,
    filters.department,
    filters.shamsiDateFrom,
    filters.shamsiDateTo,
    filters.fiscalYear,
    filters.caseStatus,
    filters.taxSourceCode,
    filters.auditorName,
    JSON.stringify(filters.columnFilters || {}),
  ])

  const formatMetric = (val: number) => toPersianDigits(Math.round(val).toLocaleString('en-US'))

  if (isLoading && !summary) {
    return (
      <div className="flex items-center justify-center py-20 gap-2 text-xs font-bold text-slate-500">
        <Loader2 className="h-5 w-5 animate-spin text-blue-600" />
        <span>در حال محاسبه شاخص‌های آماری و گروه‌بندی زنده از SQL Server...</span>
      </div>
    )
  }

  if (error) {
    return (
      <div className="p-4 bg-rose-50 border border-rose-200 text-rose-700 rounded-2xl text-xs flex items-center gap-2">
        <AlertCircle className="w-4 h-4 shrink-0" />
        <span>{error}</span>
      </div>
    )
  }

  if (!summary) return null

  return (
    <div className="space-y-5">
      {/* Top KPI Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <div className="rounded-2xl border border-blue-200 bg-gradient-to-br from-blue-50 to-white p-4 shadow-xs">
          <div className="text-[11px] font-bold text-blue-700 mb-1">کل رکوردهای منطبق</div>
          <div className="text-2xl font-black text-slate-900 font-mono">
            {toPersianDigits(summary.totalRowCount.toLocaleString('en-US'))}
          </div>
          <div className="text-[11px] text-slate-500 mt-1">کوئری مستقیم از SQL Server</div>
        </div>

        {summary.kpiMetrics.map((m) => (
          <div key={m.fieldName} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-xs space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <span className="text-[11px] font-bold text-slate-600 truncate">{m.persianLabel}</span>
              <Calculator className="w-3.5 h-3.5 text-indigo-500 shrink-0" />
            </div>
            <div className="text-lg font-black text-slate-900 font-mono">
              {formatMetric(m.sum)}
              {m.dataType === 'currency' && <span className="text-[10px] font-normal text-slate-500 mr-1">ریال</span>}
            </div>
            <div className="flex items-center justify-between text-[10px] text-slate-500 pt-1 border-t border-slate-100">
              <span>میانگین: {formatMetric(m.average)}</span>
              <span>حداکثر: {formatMetric(m.max)}</span>
            </div>
          </div>
        ))}
      </div>

      {/* Group Breakdown Chart */}
      <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-xs space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 pb-3">
          <div className="flex items-center gap-2">
            <BarChart3 className="h-5 w-5 text-blue-600" />
            <div>
              <h3 className="text-sm font-extrabold text-slate-800">
                توزیع فراوانی و گروه‌بندی (۱۰ گروه اول)
              </h3>
              {summary.groupByPersianLabel && (
                <p className="text-[11px] text-slate-500">
                  تفکیک بر اساس ستون: <span className="font-bold text-slate-700">{summary.groupByPersianLabel}</span>
                </p>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2">
            {groupableColumns.length > 0 && (
              <div className="flex items-center gap-1.5 text-xs">
                <Layers className="h-3.5 w-3.5 text-slate-400" />
                <select
                  value={groupByField}
                  onChange={(e) => setGroupByField(e.target.value)}
                  className="rounded-xl border border-slate-200 bg-slate-50 px-3 py-1.5 text-xs font-bold text-slate-700 focus:border-blue-500 focus:outline-hidden"
                >
                  {groupableColumns.map((c) => (
                    <option key={c.fieldName} value={c.fieldName}>
                      گروه‌بندی بر اساس: {c.persianLabel}
                    </option>
                  ))}
                </select>
              </div>
            )}
            <button
              type="button"
              onClick={() => loadSummary()}
              disabled={isLoading}
              className="p-2 rounded-xl border border-slate-200 hover:bg-slate-50 text-slate-600 cursor-pointer"
              title="بروزرسانی نمودار"
            >
              <RefreshCw className={`h-3.5 w-3.5 ${isLoading ? 'animate-spin' : ''}`} />
            </button>
          </div>
        </div>

        {summary.groups.length === 0 ? (
          <div className="py-10 text-center text-xs text-slate-400">
            ستون مناسبی برای گروه‌بندی یافت نشد یا رکوردی موجود نیست.
          </div>
        ) : (
          <div className="space-y-3">
            {summary.groups.map((grp, idx) => (
              <div key={idx} className="space-y-1.5 p-2 rounded-xl hover:bg-slate-50 transition-colors">
                <div className="flex items-center justify-between text-xs gap-3">
                  <span className="font-bold text-slate-800 truncate">{grp.groupValue}</span>
                  <div className="flex items-center gap-3 shrink-0 font-mono text-[11px]">
                    {grp.primaryMetricSum !== null && grp.primaryMetricSum !== undefined && summary.primaryMetricLabel && (
                      <span className="text-slate-600">
                        {summary.primaryMetricLabel}: <b className="text-slate-900">{formatMetric(grp.primaryMetricSum)}</b>
                      </span>
                    )}
                    <span className="font-bold text-blue-700">
                      {toPersianDigits(grp.rowCount.toLocaleString('en-US'))} رکورد
                    </span>
                    <span className="px-2 py-0.5 rounded-md bg-blue-50 text-blue-800 font-bold text-[10px]">
                      {toPersianDigits(grp.percentage.toFixed(1))}٪
                    </span>
                  </div>
                </div>
                <div className="w-full h-2.5 bg-slate-100 rounded-full overflow-hidden">
                  <div
                    className="h-full bg-gradient-to-l from-blue-600 to-indigo-500 rounded-full transition-all duration-500"
                    style={{ width: `${Math.min(Math.max(grp.percentage, 2), 100)}%` }}
                  />
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  )
}
