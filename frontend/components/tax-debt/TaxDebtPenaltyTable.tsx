'use client'

import React, { useMemo, useState } from 'react'
import { Download, Eye } from 'lucide-react'
import { toEnglishDigits, toPersianDigits } from '@/lib/jalali'
import { fmtFaNum } from '@/lib/taxDebtEngine'
import type { TaxDebtPenaltyGroup } from '@/types/taxDebt'

interface TaxDebtPenaltyTableProps {
  penalties: TaxDebtPenaltyGroup[]
  onExportPenalty: () => void
  isExporting?: boolean
}

export function TaxDebtPenaltyTable({
  penalties,
  onExportPenalty,
  isExporting = false,
}: TaxDebtPenaltyTableProps) {
  const [yearFilter, setYearFilter] = useState('')
  const [periodFilter, setPeriodFilter] = useState('')
  const [expandedIdx, setExpandedIdx] = useState<Set<number>>(new Set())

  const years = useMemo(
    () =>
      Array.from(new Set(penalties.map((p) => p.year))).sort(
        (a, b) => Number(toEnglishDigits(b) || 0) - Number(toEnglishDigits(a) || 0)
      ),
    [penalties]
  )

  const periods = useMemo(() => Array.from(new Set(penalties.map((p) => p.period))).sort(), [penalties])

  const filtered = useMemo(() => {
    return penalties.filter(
      (p) => (!yearFilter || p.year === yearFilter) && (!periodFilter || p.period === periodFilter)
    )
  }, [penalties, yearFilter, periodFilter])

  const toggleRow = (idx: number) => {
    setExpandedIdx((prev) => {
      const next = new Set(prev)
      if (next.has(idx)) next.delete(idx)
      else next.add(idx)
      return next
    })
  }

  let totalBase = 0
  let totalPenalty = 0
  let totalDays = 0
  for (const p of filtered) {
    totalBase += p.baseAmount
    totalPenalty += p.penalty
    totalDays += p.delayDays
  }

  return (
    <section className="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
      <div className="px-6 py-4 bg-slate-50 border-b border-slate-200 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-extrabold text-slate-900">محاسبه خودکار جریمه دیرکرد پرداخت</h3>
          <p className="text-xs text-slate-500 mt-0.5">
            محاسبه روزشمار از تاریخ ارزش ارزیابی تا تاریخ اولین بستانکاری با تفکیک ماه‌به‌ماه
          </p>
        </div>
        <button
          type="button"
          onClick={onExportPenalty}
          disabled={isExporting || penalties.length === 0}
          className="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-bold rounded-xl bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm hover:brightness-105 disabled:opacity-50 print:hidden"
        >
          <Download className="w-3.5 h-3.5" />
          <span>خروجی اکسل جریمه</span>
        </button>
      </div>

      <div className="px-6 py-4 border-b border-slate-200 flex flex-wrap items-end gap-4 print:hidden">
        <div className="flex flex-col gap-1 min-w-[150px]">
          <label className="text-[11.5px] font-bold text-slate-500">سال مالیاتی</label>
          <select
            value={yearFilter}
            onChange={(e) => setYearFilter(e.target.value)}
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

        <div className="flex flex-col gap-1 min-w-[150px]">
          <label className="text-[11.5px] font-bold text-slate-500">دوره مالیاتی</label>
          <select
            value={periodFilter}
            onChange={(e) => setPeriodFilter(e.target.value)}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="">همه دوره‌ها</option>
            {periods.map((p) => (
              <option key={p} value={p}>
                {toPersianDigits(p)}
              </option>
            ))}
          </select>
        </div>

        <div className="mr-auto text-xs font-semibold text-slate-500">
          نرخ: ماده ۱۹۰ ق.م.م <strong className="text-slate-800">۲/۵٪ ماهانه</strong> · ارزش افزوده{' '}
          <strong className="text-slate-800">۲٪ ماهانه</strong>
        </div>
      </div>

      <div className="overflow-auto max-h-[70vh] print:max-h-none print:overflow-visible">
        <table className="w-full border-separate border-spacing-0 text-sm">
          <thead>
            <tr className="bg-[#e8eef6] text-slate-800 text-xs font-extrabold">
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-12">ردیف</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-20">سال مالیاتی</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-16">دوره</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 text-right">نوع بدهی</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-44">مبلغ ارزیابی (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-32">تاریخ ارزش ارزیابی</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-32">تاریخ اولین بستانکاری</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-32">مدت تأخیر</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-44">نرخ ماهانه</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-44">جریمه محاسبه‌شده (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-24 print:hidden">جزئیات ماه‌ها</th>
            </tr>
          </thead>

          <tbody>
            {filtered.length === 0 ? (
              <tr>
                <td colSpan={11} className="py-12 text-center text-slate-500">
                  ردیفی برای محاسبه جریمه یافت نشد.
                </td>
              </tr>
            ) : (
              filtered.map((p, i) => {
                const isExp = expandedIdx.has(i)
                const delayStr =
                  p.delayMonths > 0
                    ? `${toPersianDigits(p.delayMonths)} ماه${p.remainingDays > 0 ? ' و ' + toPersianDigits(p.remainingDays) + ' روز' : ''}`
                    : `${toPersianDigits(p.remainingDays)} روز`

                return (
                  <React.Fragment key={`${p.year}-${p.period}-${p.debtType}-${i}`}>
                    <tr className="even:bg-slate-50/70 hover:bg-blue-50/60">
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">{toPersianDigits(i + 1)}</td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">{toPersianDigits(p.year)}</td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">{toPersianDigits(p.period)}</td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-right font-bold text-slate-900">
                        {p.debtType}
                      </td>
                      <td dir="ltr" className="py-3.5 px-4 border-b border-slate-200 text-left font-bold tabular-nums">
                        {fmtFaNum(p.baseAmount)}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">{toPersianDigits(p.startDate)}</td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">
                        {toPersianDigits(p.endDate)}
                        {p.endDateIsToday && (
                          <span className="block text-[11px] font-bold text-amber-600">(تا امروز)</span>
                        )}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center text-xs font-semibold">{delayStr}</td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">
                        <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-amber-50 text-amber-800 border border-amber-200">
                          {p.rateLabel}
                        </span>
                      </td>
                      <td dir="ltr" className="py-3.5 px-4 border-b border-slate-200 text-left font-extrabold text-amber-600 tabular-nums">
                        {fmtFaNum(p.penalty)}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center print:hidden">
                        <button
                          type="button"
                          onClick={() => toggleRow(i)}
                          className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-bold rounded-lg border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
                        >
                          <Eye className="w-3.5 h-3.5" />
                          <span>ماه‌ها</span>
                        </button>
                      </td>
                    </tr>

                    {isExp && (
                      <tr className="bg-slate-100/80">
                        <td colSpan={11} className="p-4 border-b-2 border-slate-300">
                          <div className="rounded-xl overflow-hidden border border-slate-300 shadow-sm bg-white">
                            <table className="w-full text-xs border-collapse">
                              <thead>
                                <tr className="bg-[#dce5f0] text-slate-800 font-bold">
                                  <th className="py-2 px-3 border-b border-slate-300">ماه</th>
                                  <th className="py-2 px-3 border-b border-slate-300">از تاریخ</th>
                                  <th className="py-2 px-3 border-b border-slate-300">تا تاریخ</th>
                                  <th className="py-2 px-3 border-b border-slate-300">تعداد روز</th>
                                  <th className="py-2 px-3 border-b border-slate-300">جریمه ماه (ریال)</th>
                                </tr>
                              </thead>
                              <tbody>
                                {p.monthlyRows.map((m) => (
                                  <tr key={m.index} className="even:bg-slate-50/70">
                                    <td className="py-2 px-3 border-b border-slate-200 text-center">{toPersianDigits(m.index)}</td>
                                    <td className="py-2 px-3 border-b border-slate-200 text-center">{toPersianDigits(m.from)}</td>
                                    <td className="py-2 px-3 border-b border-slate-200 text-center">{toPersianDigits(m.to)}</td>
                                    <td className="py-2 px-3 border-b border-slate-200 text-center">{toPersianDigits(m.days)}</td>
                                    <td dir="ltr" className="py-2 px-4 border-b border-slate-200 text-left font-bold tabular-nums">
                                      {fmtFaNum(m.penalty)}
                                    </td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </div>
                        </td>
                      </tr>
                    )}
                  </React.Fragment>
                )
              })
            )}
          </tbody>

          {filtered.length > 0 && (
            <tfoot>
              <tr className="bg-[#e8eef6] font-extrabold text-slate-900">
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-right">
                  جمع کل ({toPersianDigits(filtered.length)} ردیف)
                </td>
                <td dir="ltr" className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-4 border-t-2 border-slate-400 text-left tabular-nums">
                  {fmtFaNum(totalBase)}
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">
                  {toPersianDigits(Math.floor(totalDays / 30))} ماه
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td dir="ltr" className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-4 border-t-2 border-slate-400 text-left text-amber-600 tabular-nums">
                  {fmtFaNum(totalPenalty)}
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 print:hidden" />
              </tr>
            </tfoot>
          )}
        </table>
      </div>
    </section>
  )
}
