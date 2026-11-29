'use client'

import React, { useEffect, useState } from 'react'
import { X, Table2, ArrowRightCircle, AlertCircle } from 'lucide-react'
import { reportingApi } from '@/lib/api/reporting'
import type {
  ReportExecutionResult,
  ReportFilterParameters,
  PivotFilterCondition,
} from '@/types/reporting'
import { DynamicDataTable } from '@/components/reporting/DynamicDataTable'
import { RowDetailDrawer } from '@/components/reporting/RowDetailDrawer'
import { toPersianDigits } from '@/lib/jalali'

export interface DrillThroughTarget {
  title: string
  chips: Array<{ label: string; value: string }>
  pivotFilters: PivotFilterCondition[]
}

interface PivotDrillThroughDrawerProps {
  reportCode: string
  baseFilters: ReportFilterParameters
  globalPivotFilters: PivotFilterCondition[]
  target: DrillThroughTarget | null
  onClose: () => void
  onApplyToMainTable?: (mergedFilters: ReportFilterParameters) => void
}

export function PivotDrillThroughDrawer({
  reportCode,
  baseFilters,
  globalPivotFilters,
  target,
  onClose,
  onApplyToMainTable,
}: PivotDrillThroughDrawerProps) {
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [sortBy, setSortBy] = useState<string | undefined>(baseFilters.sortBy)
  const [sortDescending, setSortDescending] = useState<boolean>(Boolean(baseFilters.sortDescending))
  const [result, setResult] = useState<ReportExecutionResult | null>(null)
  const [isLoading, setIsLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [inspectedRow, setInspectedRow] = useState<{ row: Record<string, any>; rowNumber: number } | null>(null)

  const buildMergedFilters = (pNum: number, pSize: number): ReportFilterParameters => {
    const mergedPivot: PivotFilterCondition[] = [
      ...(baseFilters.pivotFilters || []),
      ...globalPivotFilters.filter((g) => g.selectedValues.length > 0 || !g.includeNullOrEmpty),
      ...(target?.pivotFilters || []),
    ]

    return {
      ...baseFilters,
      pageNumber: pNum,
      pageSize: pSize,
      sortBy,
      sortDescending,
      pivotFilters: mergedPivot.length > 0 ? mergedPivot : undefined,
    }
  }

  useEffect(() => {
    if (!target) return
    setPageNumber(1)
  }, [target])

  useEffect(() => {
    if (!target || !reportCode) return
    let active = true

    const load = async () => {
      try {
        setIsLoading(true)
        setError(null)
        const res = await reportingApi.executeStandardReport(
          reportCode,
          buildMergedFilters(pageNumber, pageSize)
        )
        if (active) setResult(res)
      } catch (err: any) {
        if (active) {
          setError(err?.response?.data?.error || err?.message || 'خطا در دریافت رکوردهای جزئیات')
        }
      } finally {
        if (active) setIsLoading(false)
      }
    }

    load()
    return () => {
      active = false
    }
  }, [target, reportCode, pageNumber, pageSize, sortBy, sortDescending])

  if (!target) return null

  return (
    <>
      <div className="fixed inset-0 z-50 bg-slate-900/50 backdrop-blur-xs flex justify-end no-print" dir="rtl">
        <div className="bg-white w-full max-w-6xl h-full shadow-2xl flex flex-col animate-in slide-in-from-left duration-200">
          {/* Header */}
          <div className="px-5 py-4 bg-slate-900 text-white flex items-center justify-between gap-3 shrink-0">
            <div className="min-w-0">
              <div className="flex items-center gap-2 text-xs text-amber-300 font-bold mb-1">
                <Table2 className="w-4 h-4 shrink-0" />
                <span>برش و مشاهده ریز رکوردهای سلول جدول محوری (Drill-Through)</span>
              </div>
              <h3 className="text-sm sm:text-base font-black truncate">{target.title}</h3>
            </div>

            <div className="flex items-center gap-2 shrink-0">
              {onApplyToMainTable && (
                <button
                  type="button"
                  onClick={() => {
                    onApplyToMainTable(buildMergedFilters(1, 15))
                    onClose()
                  }}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-amber-500 hover:bg-amber-400 text-slate-950 transition-colors cursor-pointer"
                >
                  <ArrowRightCircle className="w-4 h-4" />
                  <span>اعمال در جدول اصلی</span>
                </button>
              )}

              <button
                type="button"
                onClick={onClose}
                className="p-1.5 rounded-xl bg-slate-800 hover:bg-rose-600 text-slate-200 hover:text-white transition-colors cursor-pointer"
                title="بستن"
              >
                <X className="w-5 h-5" />
              </button>
            </div>
          </div>

          {/* Active Dimension Chips */}
          <div className="px-5 py-3 bg-slate-50 border-b border-slate-200 flex items-center justify-between flex-wrap gap-2 shrink-0">
            <div className="flex items-center gap-2 flex-wrap">
              <span className="text-[11px] font-bold text-slate-500">شرایط تقاطع انتخاب‌شده:</span>
              {target.chips.map((chip, idx) => (
                <span
                  key={idx}
                  className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg bg-white border border-amber-200 text-xs"
                >
                  <span className="text-slate-500">{chip.label}:</span>
                  <span className="font-extrabold text-amber-900">{chip.value}</span>
                </span>
              ))}
            </div>

            {result && (
              <span className="text-xs font-bold text-slate-700 bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                تعداد رکورد منطبق: {toPersianDigits(result.totalRowCount.toLocaleString('fa-IR'))}
              </span>
            )}
          </div>

          {/* Body */}
          <div className="flex-1 overflow-y-auto p-4 sm:p-5 bg-slate-50/40">
            {error && (
              <div className="p-3 mb-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-xs flex items-center gap-2">
                <AlertCircle className="w-4 h-4 shrink-0" />
                <span>{error}</span>
              </div>
            )}

            <DynamicDataTable
              columns={result?.columns || []}
              rows={result?.rows || []}
              summaryAggregates={result?.summaryAggregates}
              totalRowCount={result?.totalRowCount || 0}
              pageNumber={pageNumber}
              pageSize={pageSize}
              totalPages={result?.totalPages || 1}
              sortBy={sortBy}
              sortDescending={sortDescending}
              onSortChange={(field) => {
                if (sortBy === field) {
                  setSortDescending((prev) => !prev)
                } else {
                  setSortBy(field)
                  setSortDescending(false)
                }
              }}
              onPageChange={(p) => setPageNumber(p)}
              onPageSizeChange={(s) => {
                setPageSize(s)
                setPageNumber(1)
              }}
              onRowClick={(row, rowNumber) => setInspectedRow({ row, rowNumber })}
              isLoading={isLoading}
              allowFullscreen={false}
            />
          </div>
        </div>
      </div>

      <RowDetailDrawer
        isOpen={!!inspectedRow}
        row={inspectedRow?.row || null}
        rowNumber={inspectedRow?.rowNumber}
        columns={result?.columns || []}
        reportTitle={result?.reportTitle}
        onClose={() => setInspectedRow(null)}
      />
    </>
  )
}
