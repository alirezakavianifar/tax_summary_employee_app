'use client'

import React, { useState } from 'react'
import { ChevronLeft, Download, Search } from 'lucide-react'
import { toPersianDigits } from '@/lib/jalali'
import { classifyCredit, fmtFaDate, fmtFaNum } from '@/lib/taxDebtEngine'
import type {
  TaxDebtGroupByOption,
  TaxDebtGroupSummary,
  TaxDebtSortByOption,
} from '@/types/taxDebt'

interface TaxDebtGroupedTableProps {
  groups: TaxDebtGroupSummary[]
  years: string[]
  groupBy: TaxDebtGroupByOption
  onGroupByChange: (v: TaxDebtGroupByOption) => void
  yearFilter: string
  onYearFilterChange: (v: string) => void
  search: string
  onSearchChange: (v: string) => void
  sortBy: TaxDebtSortByOption
  onSortByChange: (v: TaxDebtSortByOption) => void
  selectedKeys: Set<string>
  onToggleSelect: (key: string) => void
  onSelectAllVisible: () => void
  onSelectNoneVisible: () => void
  onExportSelected: () => void
  isExporting?: boolean
}

const GROUP_LABELS: Record<TaxDebtGroupByOption, string> = {
  debtType: 'نوع بدهی',
  'debtType+txnType': 'نوع بدهی + نوع تراکنش',
  'year+debtType': 'سال مالیاتی + نوع بدهی',
  txnType: 'نوع تراکنش',
  desc: 'شرح پرداخت',
  period: 'دوره زمانی',
}

export function TaxDebtGroupedTable({
  groups,
  years,
  groupBy,
  onGroupByChange,
  yearFilter,
  onYearFilterChange,
  search,
  onSearchChange,
  sortBy,
  onSortByChange,
  selectedKeys,
  onToggleSelect,
  onSelectAllVisible,
  onSelectNoneVisible,
  onExportSelected,
  isExporting = false,
}: TaxDebtGroupedTableProps) {
  const [expandedKeys, setExpandedKeys] = useState<Set<string>>(new Set())

  const toggleExpand = (key: string) => {
    setExpandedKeys((prev) => {
      const next = new Set(prev)
      if (next.has(key)) next.delete(key)
      else next.add(key)
      return next
    })
  }

  const allSelected = groups.length > 0 && groups.every((g) => selectedKeys.has(g.key))

  let totalDebit = 0
  let totalCredit = 0
  let totalNet = 0
  let totalCount = 0
  let totalOffset = 0
  let totalPayment = 0
  let maxLastPayment = ''

  for (const g of groups) {
    totalDebit += g.debit
    totalCredit += g.credit
    totalNet += g.net
    totalCount += g.count
    totalOffset += g.creditOffset
    totalPayment += g.creditPayment
    if (g.lastPaymentDate > maxLastPayment) maxLastPayment = g.lastPaymentDate
  }

  return (
    <section className="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
      <div className="px-6 py-4 bg-slate-50 border-b border-slate-200 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-extrabold text-slate-900">گزارش تجمیعی و گروه‌بندی بدهی‌ها</h3>
          <p className="text-xs text-slate-500 mt-0.5">
            امکان تجمیع بر اساس نوع بدهی، نوع تراکنش، سال مالیاتی و مشاهده ریز اسناد هر گروه
          </p>
        </div>
      </div>

      {/* Toolbar */}
      <div className="px-6 py-4 border-b border-slate-200 flex flex-wrap items-end gap-3.5 print:hidden">
        <div className="flex flex-col gap-1 min-w-[180px]">
          <label className="text-[11.5px] font-bold text-slate-500">گروه‌بندی بر اساس</label>
          <select
            value={groupBy}
            onChange={(e) => {
              setExpandedKeys(new Set())
              onGroupByChange(e.target.value as TaxDebtGroupByOption)
            }}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="debtType">نوع بدهی</option>
            <option value="debtType+txnType">نوع بدهی + نوع تراکنش</option>
            <option value="year+debtType">سال مالیاتی + نوع بدهی</option>
            <option value="txnType">نوع تراکنش</option>
            <option value="desc">شرح پرداخت</option>
            <option value="period">دوره زمانی</option>
          </select>
        </div>

        <div className="flex flex-col gap-1 min-w-[140px]">
          <label className="text-[11.5px] font-bold text-slate-500">فیلتر سال مالیاتی</label>
          <select
            value={yearFilter}
            onChange={(e) => {
              setExpandedKeys(new Set())
              onYearFilterChange(e.target.value)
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

        <div className="flex flex-col gap-1 min-w-[200px]">
          <label className="text-[11.5px] font-bold text-slate-500">جست‌وجو در گروه‌ها</label>
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute right-3 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={search}
              onChange={(e) => onSearchChange(e.target.value)}
              placeholder="بخشی از عنوان را بنویسید..."
              className="w-full pr-8 pl-3 py-2 text-xs border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
            />
          </div>
        </div>

        <div className="flex flex-col gap-1 min-w-[220px]">
          <label className="text-[11.5px] font-bold text-slate-500">مرتب‌سازی</label>
          <select
            value={sortBy}
            onChange={(e) => onSortByChange(e.target.value as TaxDebtSortByOption)}
            className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-blue-500 focus:outline-none"
          >
            <option value="customOrder">ترتیب استاندارد (مالیات، عوارض، هزینه رسیدگی...)</option>
            <option value="netDesc">مانده خالص (بیشترین بدهی)</option>
            <option value="netAsc">مانده خالص (کمترین / بستانکار)</option>
            <option value="debitDesc">جمع بدهکاری (نزولی)</option>
            <option value="creditDesc">جمع بستانکاری (نزولی)</option>
            <option value="name">عنوان (الفبایی)</option>
          </select>
        </div>

        <div className="flex-1" />

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={onSelectAllVisible}
            className="px-3 py-2 text-xs font-bold rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            انتخاب همه
          </button>
          <button
            type="button"
            onClick={onSelectNoneVisible}
            className="px-3 py-2 text-xs font-bold rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            حذف انتخاب
          </button>
          <button
            type="button"
            onClick={onExportSelected}
            disabled={isExporting || groups.length === 0}
            className="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-bold rounded-xl bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm hover:brightness-105 disabled:opacity-50"
          >
            <Download className="w-3.5 h-3.5" />
            <span>خروجی اکسل</span>
          </button>
        </div>
      </div>

      {/* Legend */}
      <div className="px-6 py-2.5 bg-slate-50 border-b border-slate-200 flex flex-wrap items-center gap-5 text-xs text-slate-600">
        <div className="flex items-center gap-2 font-semibold">
          <span className="w-2.5 h-2.5 rounded-full bg-red-600" />
          <span>بدهکاری (اصل مالیات و جرایم)</span>
        </div>
        <div className="flex items-center gap-2 font-semibold">
          <span className="w-2.5 h-2.5 rounded-full bg-blue-600" />
          <span>تهاتر شده (تخصیص مجدد / تعدیلات)</span>
        </div>
        <div className="flex items-center gap-2 font-semibold">
          <span className="w-2.5 h-2.5 rounded-full bg-teal-600" />
          <span>پرداختی تسویه‌شده (انتقال بانکی / پرداخت خارجی)</span>
        </div>
        <div className="mr-auto font-bold text-slate-800 print:hidden">
          برای مشاهده ریز تراکنش‌های هر گروه، روی ردیف آن کلیک کنید
        </div>
      </div>

      {/* Table */}
      <div className="overflow-auto max-h-[70vh] print:max-h-none print:overflow-visible">
        <table className="w-full border-separate border-spacing-0 text-sm">
          <thead>
            <tr className="bg-slate-200/70 text-slate-800 text-xs font-extrabold">
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-10" />
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-14">ردیف</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 text-right">
                {GROUP_LABELS[groupBy]}
              </th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-24">تعداد سند</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-44">جمع بدهکاری (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-56">جمع بستانکاری (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-44">مانده خالص (ریال)</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-36">آخرین پرداخت/اعمال</th>
              <th className="sticky top-0 z-10 bg-[#e8eef6] py-3.5 px-3 border-b-2 border-slate-300 w-12 print:hidden">
                <input
                  type="checkbox"
                  checked={allSelected}
                  onChange={(e) => (e.target.checked ? onSelectAllVisible() : onSelectNoneVisible())}
                  className="w-4 h-4 accent-blue-700 cursor-pointer"
                />
              </th>
            </tr>
          </thead>

          <tbody>
            {groups.length === 0 ? (
              <tr>
                <td colSpan={9} className="py-12 text-center text-slate-500">
                  موردی برای نمایش یافت نشد.
                </td>
              </tr>
            ) : (
              groups.map((g, idx) => {
                const isExp = expandedKeys.has(g.key)
                const isSel = selectedKeys.has(g.key)

                return (
                  <React.Fragment key={g.key}>
                    <tr
                      onClick={() => toggleExpand(g.key)}
                      className={`cursor-pointer transition-colors ${
                        isExp
                          ? 'bg-blue-50/90'
                          : isSel
                          ? 'bg-emerald-50/40 hover:bg-emerald-50'
                          : idx % 2 === 1
                          ? 'bg-slate-50/60 hover:bg-blue-50/60'
                          : 'bg-white hover:bg-blue-50/60'
                      }`}
                    >
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center">
                        <span
                          className={`inline-flex items-center justify-center w-6 h-6 rounded-md border transition-transform ${
                            isExp
                              ? '-rotate-90 bg-blue-700 border-blue-700 text-white'
                              : 'bg-slate-100 border-slate-200 text-slate-600'
                          }`}
                        >
                          <ChevronLeft className="w-3.5 h-3.5" />
                        </span>
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center font-semibold">
                        {toPersianDigits(idx + 1)}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-right font-bold text-slate-900">
                        {g.displayName}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center font-semibold">
                        {toPersianDigits(g.count)}
                      </td>
                      <td
                        dir="ltr"
                        className={`py-3.5 px-4 border-b border-slate-200 text-left font-bold tabular-nums ${
                          g.debit > 0 ? 'text-red-600' : 'text-slate-400'
                        }`}
                      >
                        {fmtFaNum(g.debit)}
                      </td>
                      <td
                        dir="ltr"
                        className={`py-3.5 px-4 border-b border-slate-200 text-left font-bold tabular-nums ${
                          g.credit > 0 ? 'text-teal-700' : 'text-slate-400'
                        }`}
                      >
                        <div>{fmtFaNum(g.credit)}</div>
                        {(g.creditOffset > 0 || g.creditPayment > 0) && (
                          <div dir="rtl" className="flex flex-wrap gap-1.5 justify-start mt-1.5 text-[11px] font-semibold">
                            {g.creditOffset > 0 && (
                              <span className="px-2 py-0.5 rounded bg-blue-50 text-blue-700 border border-blue-200">
                                تهاتر: {fmtFaNum(g.creditOffset)}
                              </span>
                            )}
                            {g.creditPayment > 0 && (
                              <span className="px-2 py-0.5 rounded bg-teal-50 text-teal-700 border border-teal-200">
                                پرداخت: {fmtFaNum(g.creditPayment)}
                              </span>
                            )}
                          </div>
                        )}
                      </td>
                      <td
                        dir="ltr"
                        className={`py-3.5 px-4 border-b border-slate-200 text-left font-extrabold tabular-nums ${
                          g.net > 0 ? 'text-red-600' : g.net < 0 ? 'text-teal-700' : 'text-slate-800'
                        }`}
                      >
                        {fmtFaNum(g.net)}
                      </td>
                      <td className="py-3.5 px-3 border-b border-slate-200 text-center text-xs font-semibold text-slate-700">
                        {g.lastPaymentDate ? fmtFaDate(g.lastPaymentDate) : <span className="text-slate-400">—</span>}
                      </td>
                      <td
                        className="py-3.5 px-3 border-b border-slate-200 text-center print:hidden"
                        onClick={(e) => e.stopPropagation()}
                      >
                        <input
                          type="checkbox"
                          checked={isSel}
                          onChange={() => onToggleSelect(g.key)}
                          className="w-4 h-4 accent-blue-700 cursor-pointer"
                        />
                      </td>
                    </tr>

                    {isExp && (
                      <tr className="bg-slate-100/80">
                        <td colSpan={9} className="p-4 border-b-2 border-slate-300">
                          <div className="rounded-xl overflow-hidden border border-slate-300 shadow-sm bg-white">
                            <table className="w-full text-xs border-collapse">
                              <thead>
                                <tr className="bg-[#dce5f0] text-slate-800 font-bold">
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">ردیف</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">سال</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">نوع تراکنش</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">ماهیت</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">دسته</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">مبلغ (ریال)</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">تاریخ ارزش</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">تاریخ اعمال</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300">تاریخ تسویه</th>
                                  <th className="py-2.5 px-2.5 border-b border-slate-300 text-right">شرح پرداخت</th>
                                </tr>
                              </thead>
                              <tbody>
                                {g.items.map((it, i) => {
                                  const isCredit = it.credit > 0
                                  const cat = isCredit ? classifyCredit(it) : null
                                  return (
                                    <tr key={`${g.key}-${i}`} className="even:bg-slate-50/70 hover:bg-blue-50/70">
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {toPersianDigits(i + 1)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {toPersianDigits(it.year)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">{it.txnType}</td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {isCredit ? (
                                          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-emerald-50 text-emerald-700 border border-emerald-200">
                                            بستانکاری
                                          </span>
                                        ) : (
                                          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-bold bg-red-50 text-red-700 border border-red-200">
                                            بدهکاری
                                          </span>
                                        )}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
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
                                      <td dir="ltr" className="py-2 px-3 border-b border-slate-200 text-left font-bold tabular-nums">
                                        {fmtFaNum(it.amount)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {fmtFaDate(it.valueDate)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {fmtFaDate(it.applyDate)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-center">
                                        {fmtFaDate(it.settleDate)}
                                      </td>
                                      <td className="py-2 px-2.5 border-b border-slate-200 text-right max-w-xs text-slate-600 leading-relaxed">
                                        {it.desc}
                                      </td>
                                    </tr>
                                  )
                                })}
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

          {groups.length > 0 && (
            <tfoot>
              <tr className="bg-[#e8eef6] font-extrabold text-slate-900">
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400" />
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">—</td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-right">
                  جمع کل ({toPersianDigits(groups.length)} گروه)
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center">
                  {toPersianDigits(totalCount)}
                </td>
                <td dir="ltr" className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-4 border-t-2 border-slate-400 text-left text-red-600 tabular-nums">
                  {fmtFaNum(totalDebit)}
                </td>
                <td dir="ltr" className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-4 border-t-2 border-slate-400 text-left text-teal-700 tabular-nums">
                  <div>{fmtFaNum(totalCredit)}</div>
                  <div dir="rtl" className="flex flex-wrap gap-1.5 justify-start mt-1 text-[11px] font-semibold">
                    <span className="px-2 py-0.5 rounded bg-blue-50 text-blue-700 border border-blue-200">
                      تهاتر: {fmtFaNum(totalOffset)}
                    </span>
                    <span className="px-2 py-0.5 rounded bg-teal-50 text-teal-700 border border-teal-200">
                      پرداخت: {fmtFaNum(totalPayment)}
                    </span>
                  </div>
                </td>
                <td
                  dir="ltr"
                  className={`sticky bottom-0 bg-[#e8eef6] py-3.5 px-4 border-t-2 border-slate-400 text-left tabular-nums ${
                    totalNet > 0 ? 'text-red-600' : 'text-teal-700'
                  }`}
                >
                  {fmtFaNum(totalNet)}
                </td>
                <td className="sticky bottom-0 bg-[#e8eef6] py-3.5 px-3 border-t-2 border-slate-400 text-center text-xs">
                  {maxLastPayment ? fmtFaDate(maxLastPayment) : '—'}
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
