'use client'

import React, { useState } from 'react'
import {
  ChevronDown,
  ChevronUp,
  CheckCircle2,
  Sparkles,
  AlertTriangle,
  Columns3,
  Tag,
} from 'lucide-react'
import type { TaxpayerDrilldownConfig } from '@/types/reporting'
import {
  countMatchedRoleFields,
  detectTaxpayerDrilldownConfig,
  type DrilldownColumnCandidate,
} from '@/lib/reporting/taxpayerDrilldownPresets'
import { toPersianDigits } from '@/lib/jalali'

interface TaxpayerDrilldownConfigEditorProps {
  value: TaxpayerDrilldownConfig
  onChange: (next: TaxpayerDrilldownConfig) => void
  columns: DrilldownColumnCandidate[]
  accentColor?: 'purple' | 'emerald' | 'blue' | 'amber'
}

type RoleFieldKey =
  | 'tinField'
  | 'taxpayerNameField'
  | 'officeField'
  | 'statusField'
  | 'taxSourceField'
  | 'fiscalYearField'
  | 'periodField'
  | 'principalBalanceField'
  | 'totalBalanceField'

const ROLE_FIELDS: { key: RoleFieldKey; label: string; required?: boolean }[] = [
  { key: 'tinField', label: 'تین / شناسه مودی', required: true },
  { key: 'taxpayerNameField', label: 'نام مودی' },
  { key: 'officeField', label: 'نام اداره سنیم' },
  { key: 'statusField', label: 'وضعیت فعلی پرونده' },
  { key: 'taxSourceField', label: 'منبع مالیاتی' },
  { key: 'fiscalYearField', label: 'سال عملکرد' },
  { key: 'periodField', label: 'دوره' },
  { key: 'principalBalanceField', label: 'مانده از اصل' },
  { key: 'totalBalanceField', label: 'کل مانده با ترتیب پرداخت' },
]

export function TaxpayerDrilldownConfigEditor({
  value,
  onChange,
  columns,
  accentColor = 'purple',
}: TaxpayerDrilldownConfigEditorProps) {
  const [showAdvanced, setShowAdvanced] = useState(false)
  const [activeColTab, setActiveColTab] = useState<'summary' | 'groupA' | 'groupB'>('summary')

  const matchedCount = countMatchedRoleFields(value)
  const accentBtn =
    accentColor === 'emerald'
      ? 'bg-emerald-600 hover:bg-emerald-700 text-white'
      : accentColor === 'blue'
      ? 'bg-blue-600 hover:bg-blue-700 text-white'
      : accentColor === 'amber'
      ? 'bg-amber-600 hover:bg-amber-700 text-white'
      : 'bg-purple-600 hover:bg-purple-700 text-white'

  const handleAutoDetect = () => {
    onChange(detectTaxpayerDrilldownConfig(columns))
  }

  const updateField = (key: RoleFieldKey, fieldName: string) => {
    onChange({
      ...value,
      [key]: fieldName || null,
    })
  }

  const toggleListColumn = (listKey: 'summaryColumns' | 'groupAColumns' | 'groupBColumns', fieldName: string) => {
    const current = value[listKey] || []
    const exists = current.includes(fieldName)
    onChange({
      ...value,
      [listKey]: exists ? current.filter((f) => f !== fieldName) : [...current, fieldName],
    })
  }

  const currentColListKey: 'summaryColumns' | 'groupAColumns' | 'groupBColumns' =
    activeColTab === 'summary'
      ? 'summaryColumns'
      : activeColTab === 'groupA'
      ? 'groupAColumns'
      : 'groupBColumns'

  const selectedColsForActiveTab = value[currentColListKey] || []

  return (
    <div className="mt-2 rounded-xl border border-indigo-200/90 bg-indigo-50/40 p-3.5 space-y-3" dir="rtl">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          {value.tinField ? (
            <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2.5 py-0.5 text-[11px] font-bold text-emerald-800 border border-emerald-200">
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>{toPersianDigits(matchedCount)} از ۹ ستون کلیدی شناسایی شد</span>
            </span>
          ) : (
            <span className="inline-flex items-center gap-1 rounded-full bg-amber-100 px-2.5 py-0.5 text-[11px] font-bold text-amber-800 border border-amber-200">
              <AlertTriangle className="w-3.5 h-3.5" />
              <span>لطفاً ستون «تین / شناسه مودی» را مشخص کنید</span>
            </span>
          )}
        </div>

        <button
          type="button"
          onClick={handleAutoDetect}
          disabled={columns.length === 0}
          className={`inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-[11px] font-bold shadow-2xs transition-colors cursor-pointer disabled:opacity-50 ${accentBtn}`}
        >
          <Sparkles className="w-3.5 h-3.5" />
          <span>تشخیص خودکار ستون‌های سنیم</span>
        </button>
      </div>

      {/* Core 9 Role Mappings */}
      {columns.length > 0 ? (
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5">
          {ROLE_FIELDS.map((rf) => (
            <div key={rf.key} className="space-y-1">
              <label className="block text-[11px] font-bold text-slate-700">
                {rf.label}
                {rf.required && <span className="text-rose-500 mr-0.5">*</span>}
              </label>
              <select
                value={value[rf.key] || ''}
                onChange={(e) => updateField(rf.key, e.target.value)}
                className={`w-full rounded-lg border px-2.5 py-1.5 text-[11px] font-semibold text-slate-800 bg-white focus:outline-hidden ${
                  rf.required && !value[rf.key]
                    ? 'border-amber-400 bg-amber-50/40'
                    : 'border-slate-300 focus:border-indigo-500'
                }`}
              >
                <option value="">-- انتخاب نشده --</option>
                {columns.map((col) => (
                  <option key={col.fieldName} value={col.fieldName}>
                    {col.persianLabel || col.originalHeader || col.fieldName}
                  </option>
                ))}
              </select>
            </div>
          ))}
        </div>
      ) : (
        <div className="text-[11px] text-slate-500 bg-white rounded-lg border border-slate-200 p-2.5">
          فهرست ستون‌های این گزارش در دسترس نیست؛ نگاشت ستون‌های سنیم به‌صورت خودکار در سرور انجام می‌شود.
        </div>
      )}

      {/* Advanced: Split Rule & Per-View Columns */}
      <div className="rounded-lg border border-slate-200 bg-white overflow-hidden">
        <button
          type="button"
          onClick={() => setShowAdvanced((prev) => !prev)}
          className="w-full flex items-center justify-between gap-2 px-3 py-2 text-[11px] font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
        >
          <span className="flex items-center gap-1.5">
            <Columns3 className="w-3.5 h-3.5 text-indigo-600" />
            <span>قانون تفکیک دو برگه جزئیات و ستون‌های نمایشی هر مرحله</span>
          </span>
          {showAdvanced ? (
            <ChevronUp className="w-3.5 h-3.5 text-slate-400" />
          ) : (
            <ChevronDown className="w-3.5 h-3.5 text-slate-400" />
          )}
        </button>

        {showAdvanced && (
          <div className="p-3 border-t border-slate-100 space-y-3">
            {/* Group A & Group B Labels + Keywords */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
              <div>
                <label className="block text-[11px] font-bold text-teal-800 mb-1">
                  عنوان برگه اول جزئیات (گروه قطعی)
                </label>
                <input
                  type="text"
                  value={value.groupALabel || ''}
                  onChange={(e) => onChange({ ...value, groupALabel: e.target.value })}
                  placeholder="قطعی صادر / ابلاغ شده"
                  className="w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-xs text-slate-800"
                />
              </div>
              <div>
                <label className="block text-[11px] font-bold text-amber-800 mb-1">
                  عنوان برگه دوم جزئیات (سایر وضعیت‌ها)
                </label>
                <input
                  type="text"
                  value={value.groupBLabel || ''}
                  onChange={(e) => onChange({ ...value, groupBLabel: e.target.value })}
                  placeholder="سایر وضعیت‌ها (دادرسی)"
                  className="w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-xs text-slate-800"
                />
              </div>
              <div className="sm:col-span-2">
                <label className="flex items-center gap-1 text-[11px] font-bold text-slate-700 mb-1">
                  <Tag className="w-3.5 h-3.5 text-teal-600" />
                  <span>کلیدواژه‌های وضعیت برای انتقال به برگه اول (با کاما یا خط جدید جدا کنید):</span>
                </label>
                <input
                  type="text"
                  value={(value.groupAStatusKeywords || []).join('، ')}
                  onChange={(e) => {
                    const parts = e.target.value
                      .split(/[,،\n]+/)
                      .map((s) => s.trim())
                      .filter(Boolean)
                    onChange({ ...value, groupAStatusKeywords: parts })
                  }}
                  placeholder="قطعی صادر شده، قطعی ابلاغ شده"
                  className="w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-xs text-slate-800"
                />
              </div>
            </div>

            {/* Per-view Column Subsets */}
            {columns.length > 0 && (
              <div className="space-y-2 pt-1">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-1.5">
                    {(
                      [
                        { id: 'summary', label: `جدول خلاصه (${toPersianDigits((value.summaryColumns || []).length)})` },
                        { id: 'groupA', label: `جزئیات برگه اول (${toPersianDigits((value.groupAColumns || []).length)})` },
                        { id: 'groupB', label: `جزئیات برگه دوم (${toPersianDigits((value.groupBColumns || []).length)})` },
                      ] as const
                    ).map((tab) => (
                      <button
                        key={tab.id}
                        type="button"
                        onClick={() => setActiveColTab(tab.id)}
                        className={`px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-colors cursor-pointer ${
                          activeColTab === tab.id
                            ? 'bg-indigo-600 text-white border-indigo-600'
                            : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100'
                        }`}
                      >
                        {tab.label}
                      </button>
                    ))}
                  </div>
                  <div className="flex items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() =>
                        onChange({
                          ...value,
                          [currentColListKey]: columns.map((c) => c.fieldName),
                        })
                      }
                      className="text-[10px] font-bold text-indigo-600 hover:underline cursor-pointer"
                    >
                      انتخاب همه
                    </button>
                    <span className="text-slate-300">|</span>
                    <button
                      type="button"
                      onClick={() =>
                        onChange({
                          ...value,
                          [currentColListKey]: [],
                        })
                      }
                      className="text-[10px] font-bold text-slate-500 hover:underline cursor-pointer"
                    >
                      پاک کردن
                    </button>
                  </div>
                </div>

                <div className="max-h-40 overflow-y-auto rounded-lg border border-slate-200 bg-slate-50/50 p-2 grid grid-cols-2 sm:grid-cols-3 gap-1.5">
                  {columns.map((col) => {
                    const checked = selectedColsForActiveTab.includes(col.fieldName)
                    return (
                      <label
                        key={col.fieldName}
                        className={`flex items-center gap-1.5 rounded-md px-2 py-1 text-[11px] cursor-pointer border transition-colors ${
                          checked
                            ? 'bg-white border-indigo-300 text-indigo-900 font-bold'
                            : 'bg-transparent border-transparent text-slate-600 hover:bg-white'
                        }`}
                      >
                        <input
                          type="checkbox"
                          checked={checked}
                          onChange={() => toggleListColumn(currentColListKey, col.fieldName)}
                          className="w-3.5 h-3.5 rounded text-indigo-600"
                        />
                        <span className="truncate" title={col.persianLabel || col.originalHeader}>
                          {col.persianLabel || col.originalHeader || col.fieldName}
                        </span>
                      </label>
                    )
                  })}
                </div>
              </div>
            )}
          </div>
        )}
      </div>
    </div>
  )
}
