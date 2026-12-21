'use client'

import React, { useMemo, useRef, useState } from 'react'
import { ChevronLeft, ChevronRight, ChevronsLeft, ChevronsRight, Download, Search } from 'lucide-react'
import { toPersianDigits } from '@/lib/jalali'
import { classifyCredit, displayDebtType, fmtFaDate, fmtFaNum, normText } from '@/lib/taxDebtEngine'
import type { TaxStatementEntry } from '@/types/taxDebt'

interface TaxDebtAllRowsTableProps {
  entries: TaxStatementEntry[]
  years: string[]
  onExportAll: () => void
  isExporting?: boolean
}

export function TaxDebtAllRowsTable({
  entries,
  years,
  onExportAll,
  isExporting = false,
}: TaxDebtAllRowsTableProps) {
  const [yearFilter, setYearFilter] = useState('')
  const [txnFilter, setTxnFilter] = useState('')
  const [dirFilter, setDirFilter] = useState<'' | 'debit' | 'credit'>('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(50)
  const scrollContainerRef = useRef<HTMLDivElement>(null)

  const txnTypes = useMemo(
    () =>
      Array.from(new Set(entries.map((r) => r.txnType).filter((t) => t && t !== '-'))).sort((a, b) =>
        a.localeCompare(b, 'fa')
      ),
    [entries]
  )

  const filtered = useMemo(() => {
    const q = normText(search)
    return entries.filter((r) => {
      if (yearFilter && r.year !== yearFilter) return false
      if (txnFilter && r.txnType !== txnFilter) return false
      if (dirFilter === 'debit' && r.debit <= 0) return false
      if (dirFilter === 'credit' && r.credit <= 0) return false
      if (q) {
        const hay = normText(`${displayDebtType(r.debtType)} ${r.desc} ${r.txnType} ${r.entity}`)
        if (!hay.includes(q)) return false
      }
      return true
    })
  }, [entries, yearFilter, txnFilter, dirFilter, search])

  const { sumDr, sumCr } = useMemo(() => {
    let dr = 0
    let cr = 0
    for (const r of filtered) {
      dr += r.debit
      cr += r.credit
    }
    return { sumDr: dr, sumCr: cr }
  }, [filtered])

  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize))
  const safePage = Math.min(page, totalPages)
  const startIdx = (safePage - 1) * pageSize
  const endIdx = Math.min(startIdx + pageSize, filtered.length)

  const paginatedRows = useMemo(
    () => filtered.slice(startIdx, startIdx + pageSize),
    [filtered, startIdx, pageSize]
  )

  const goToPage = (target: number) => {
    const clamped = Math.max(1, Math.min(target, totalPages))
    setPage(clamped)
    scrollContainerRef.current?.scrollTo({ top: 0, behavior: 'smooth' })
  }

  return (
    <section className="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
      <div className="px-6 py-4 bg-slate-50 border-b border-slate-200 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-extrabold text-slate-900">جدول کامل ریز تراکنش‌های پرونده</h3>
          <p className="text-xs text-slate-500 mt-0.5">جستجو و فیلتر پیشرفته روی تک‌تک ردیف‌های صورت وضعیت</p>
        </div>
        <button
          type="button"
          onClick={onExportAll}
          disabled={isExporting || entries.length === 0}
          className="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-bold rounded-xl bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm hover:brightness-105 disabled:opacity-50 print:hidden"
        >
          <Download className="w-3.5 h-3.5" />
          <span>خروجی اکسل کل ردیف‌ها</span>
        </button>
      </div>

      <div className="px-6 py-4 border-b border-slate-200 flex flex-wrap items-end gap-3.5 print:hidden">
        <div className="flex flex-col gap-1 min-w-[140px]">
          <label className="text-[11.5px] font-bold text-slate-500">سال مالیاتی</label>
          <select
            value={yearFilter}
            onChange={(e) => {
              setYearFilter(e.target.value)
              setPage(1)
            }}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="">همه سنوات</option>
            {years.map((y) => (
              <option key={y} value={y}>
                {toPersianDigits(y)}
              </option>
            ))}
          </select>
        </div>

        <div className="flex flex-col gap-1 min-w-[170px]">
          <label className="text-[11.5px] font-bold text-slate-500">نوع تراکنش</label>
          <select
            value={txnFilter}
            onChange={(e) => {
              setTxnFilter(e.target.value)
              setPage(1)
            }}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="">همه انواع</option>
            {txnTypes.map((t) => (
              <option key={t} value={t}>
                {t}
              </option>
            ))}
          </select>
        </div>

        <div className="flex flex-col gap-1 min-w-[170px]">
          <label className="text-[11.5px] font-bold text-slate-500">ماهیت</label>
          <select
            value={dirFilter}
            onChange={(e) => {
              setDirFilter(e.target.value as '' | 'debit' | 'credit')
              setPage(1)
            }}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="">همه (بدهکاری و بستانکاری)</option>
            <option value="debit">فقط بدهکاری</option>
            <option value="credit">فقط بستانکاری</option>
          </select>
        </div>

        <div className="flex flex-col gap-1 min-w-[230px] flex-1 max-w-sm">
          <label className="text-[11.5px] font-bold text-slate-500">جستجو در شرح یا نوع بدهی</label>
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute right-3 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={search}
              onChange={(e) => {
                setSearch(e.target.value)
                setPage(1)
              }}
              placeholder="عبارت مورد نظر..."
              className="w-full pr-8 pl-3 py-2 text-xs border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
            />
          </div>
        </div>
      </div>

      <div
        ref={scrollContainerRef}
        className="overflow-auto max-h-[70vh] print:max-h-none print:overflow-visible"
      >
        <table className="w-full border-separate border-spacing-0 text-xs sm:text-sm">
          <thead>
            <tr className="bg-[#e8eef6] text-slate-800 text-xs font-extrabold">
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-12">ردیف</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-16">سال</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-14">دوره</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 text-right">نوع بدهی</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-32">نوع تراکنش</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-24">ماهیت</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-24">دسته</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-40">مبلغ (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-28">تاریخ ارزش</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-28">تاریخ اعمال</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-2.5 border-b-2 border-slate-300 w-28">تاریخ تسویه</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 text-right">شرح پرداخت</th>
            </tr>
          </thead>

          <tbody>
            {filtered.length === 0 ? (
              <tr>
                <td colSpan={12} className="py-12 text-center text-slate-500">
                  تراکنشی با این فیلتر یافت نشد.
                </td>
              </tr>
            ) : (
              paginatedRows.map((r, i) => {
                const isCr = r.credit > 0
                const cat = isCr ? classifyCredit(r) : null
                const absoluteIdx = startIdx + i + 1
                return (
                  <tr key={`${r.rowOrder}-${absoluteIdx}`} className="even:bg-slate-50/70 hover:bg-blue-50/60">
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center">{toPersianDigits(absoluteIdx)}</td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center">{toPersianDigits(r.year)}</td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center">{toPersianDigits(r.period)}</td>
                    <td className="py-3 px-3 border-b border-slate-200 text-right font-bold text-slate-900">
                      {displayDebtType(r.debtType)}
                    </td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center text-xs">{r.txnType}</td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center">
                      {isCr ? (
                        <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-emerald-50 text-emerald-700 border border-emerald-200">
                          بستانکاری
                        </span>
                      ) : (
                        <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-red-50 text-red-700 border border-red-200">
                          بدهکاری
                        </span>
                      )}
                    </td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center">
                      {cat === 'offset' ? (
                        <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-blue-50 text-blue-700 border border-blue-200">
                          تهاتر
                        </span>
                      ) : cat === 'payment' ? (
                        <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-teal-50 text-teal-700 border border-teal-200">
                          پرداختی
                        </span>
                      ) : (
                        '—'
                      )}
                    </td>
                    <td
                      dir="ltr"
                      className={`py-3 px-3 border-b border-slate-200 text-left font-bold tabular-nums ${
                        isCr ? 'text-teal-700' : 'text-red-600'
                      }`}
                    >
                      {fmtFaNum(r.amount)}
                    </td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center text-xs">{fmtFaDate(r.valueDate)}</td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center text-xs">{fmtFaDate(r.applyDate)}</td>
                    <td className="py-3 px-2.5 border-b border-slate-200 text-center text-xs">{fmtFaDate(r.settleDate)}</td>
                    <td className="py-3 px-3 border-b border-slate-200 text-right max-w-xs text-xs text-slate-600 leading-relaxed">
                      {r.desc}
                    </td>
                  </tr>
                )
              })
            )}
          </tbody>

          {filtered.length > 0 && (
            <tfoot>
              <tr className="bg-[#e8eef6] font-extrabold text-slate-900">
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-right">
                  جمع کل ({toPersianDigits(filtered.length)} سند)
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td
                  colSpan={2}
                  className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-right text-xs"
                >
                  بدهکاری: <span className="text-red-600">{fmtFaNum(sumDr)}</span> | بستانکاری:{' '}
                  <span className="text-teal-700">{fmtFaNum(sumCr)}</span>
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-2.5 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
              </tr>
            </tfoot>
          )}
        </table>
      </div>

      {/* Pagination Footer */}
      {filtered.length > 0 && (
        <div className="px-4 py-3 bg-slate-50 border-t border-slate-200 flex flex-wrap items-center justify-between gap-3 text-xs print:hidden">
          <div className="text-slate-600 font-medium">
            نمایش{' '}
            <strong className="text-slate-900">{toPersianDigits((startIdx + 1).toLocaleString('fa-IR'))}</strong> تا{' '}
            <strong className="text-slate-900">{toPersianDigits(endIdx.toLocaleString('fa-IR'))}</strong> از{' '}
            <strong className="text-slate-900">{toPersianDigits(filtered.length.toLocaleString('fa-IR'))}</strong> سند
          </div>

          <div className="flex items-center gap-1.5">
            <button
              type="button"
              onClick={() => goToPage(1)}
              disabled={safePage <= 1}
              className="p-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 disabled:cursor-not-allowed text-slate-700 transition-colors"
              title="صفحه اول"
            >
              <ChevronsRight className="w-3.5 h-3.5" />
            </button>
            <button
              type="button"
              onClick={() => goToPage(safePage - 1)}
              disabled={safePage <= 1}
              className="p-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 disabled:cursor-not-allowed text-slate-700 transition-colors"
              title="صفحه قبلی"
            >
              <ChevronRight className="w-3.5 h-3.5" />
            </button>
            <span className="px-3 py-1 rounded-lg bg-white border border-slate-200 text-slate-700 font-bold">
              صفحه {toPersianDigits(safePage.toLocaleString('fa-IR'))} از{' '}
              {toPersianDigits(totalPages.toLocaleString('fa-IR'))}
            </span>
            <button
              type="button"
              onClick={() => goToPage(safePage + 1)}
              disabled={safePage >= totalPages}
              className="p-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 disabled:cursor-not-allowed text-slate-700 transition-colors"
              title="صفحه بعدی"
            >
              <ChevronLeft className="w-3.5 h-3.5" />
            </button>
            <button
              type="button"
              onClick={() => goToPage(totalPages)}
              disabled={safePage >= totalPages}
              className="p-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 disabled:cursor-not-allowed text-slate-700 transition-colors"
              title="صفحه آخر"
            >
              <ChevronsLeft className="w-3.5 h-3.5" />
            </button>
          </div>

          <div className="flex items-center gap-2">
            <span className="text-slate-600 font-semibold">نمایش در هر صفحه:</span>
            <select
              value={pageSize}
              onChange={(e) => {
                setPageSize(Number(e.target.value))
                setPage(1)
              }}
              className="px-2 py-1 text-xs font-bold bg-white border border-slate-300 rounded focus:outline-none focus:border-blue-500"
            >
              <option value={50}>{toPersianDigits(50)}</option>
              <option value={100}>{toPersianDigits(100)}</option>
              <option value={250}>{toPersianDigits(250)}</option>
              <option value={500}>{toPersianDigits(500)}</option>
            </select>
          </div>
        </div>
      )}
    </section>
  )
}
