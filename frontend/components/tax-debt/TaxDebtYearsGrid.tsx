'use client'

import React from 'react'
import { Search } from 'lucide-react'
import { toPersianDigits } from '@/lib/jalali'
import { fmtFaNum } from '@/lib/taxDebtEngine'
import type { TaxDebtYearSummary } from '@/types/taxDebt'

interface TaxDebtYearsGridProps {
  yearSummaries: TaxDebtYearSummary[]
  onSelectYear: (year: string) => void
}

export function TaxDebtYearsGrid({ yearSummaries, onSelectYear }: TaxDebtYearsGridProps) {
  return (
    <section className="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
      <div className="px-6 py-4 bg-slate-50 border-b border-slate-200">
        <h3 className="text-base font-extrabold text-slate-900">تفکیک عملکرد سنوات مالیاتی</h3>
        <p className="text-xs text-slate-500 mt-0.5">
          مقایسه جمع بدهکاری، تهاتر، پرداختی و مانده خالص به تفکیک هر سال مالیاتی
        </p>
      </div>

      {yearSummaries.length === 0 ? (
        <div className="p-12 text-center text-slate-500 text-sm">اطلاعات سنواتی برای نمایش وجود ندارد.</div>
      ) : (
        <div className="p-6 grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          {yearSummaries.map((y) => {
            const netColor = y.net > 0 ? 'text-red-600' : y.net < 0 ? 'text-teal-700' : 'text-slate-900'
            return (
              <div
                key={y.year}
                className="relative bg-white border border-slate-200 rounded-2xl p-5 shadow-xs hover:shadow-md hover:border-blue-300 transition-all overflow-hidden"
              >
                <div className="absolute top-0 inset-x-0 h-1 bg-gradient-to-l from-blue-600 to-teal-500 opacity-80" />
                <div className="flex items-center justify-between pb-3 mb-3 border-b border-slate-200">
                  <span className="text-base font-extrabold text-slate-900">
                    سال مالیاتی {toPersianDigits(y.year)}
                  </span>
                  <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-blue-50 text-blue-700 border border-blue-200">
                    {toPersianDigits(y.count)} تراکنش
                  </span>
                </div>

                <div className="space-y-2 text-xs">
                  <div className="flex items-center justify-between">
                    <span className="font-semibold text-slate-500">جمع بدهکاری:</span>
                    <span dir="ltr" className="font-extrabold text-red-600 tabular-nums">
                      {fmtFaNum(y.debit)}
                    </span>
                  </div>
                  <div className="flex items-center justify-between">
                    <span className="font-semibold text-slate-500">تهاتر و تعدیلات:</span>
                    <span dir="ltr" className="font-extrabold text-blue-600 tabular-nums">
                      {fmtFaNum(y.offset)}
                    </span>
                  </div>
                  <div className="flex items-center justify-between">
                    <span className="font-semibold text-slate-500">پرداختی تسویه‌شده:</span>
                    <span dir="ltr" className="font-extrabold text-teal-700 tabular-nums">
                      {fmtFaNum(y.payment)}
                    </span>
                  </div>
                  <div className="flex items-center justify-between border-t border-dashed border-slate-300 pt-2.5 mt-2.5">
                    <span className="font-bold text-slate-700">مانده خالص:</span>
                    <span dir="ltr" className={`text-sm font-black tabular-nums ${netColor}`}>
                      {fmtFaNum(y.net)}
                    </span>
                  </div>
                </div>

                <button
                  type="button"
                  onClick={() => onSelectYear(y.year)}
                  className="mt-4 w-full inline-flex items-center justify-center gap-1.5 px-3 py-2 text-xs font-bold rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
                >
                  <Search className="w-3.5 h-3.5" />
                  <span>مشاهده جزئیات سال {toPersianDigits(y.year)}</span>
                </button>
              </div>
            )
          })}
        </div>
      )}
    </section>
  )
}
