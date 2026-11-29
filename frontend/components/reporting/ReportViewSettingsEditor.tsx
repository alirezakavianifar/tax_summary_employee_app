'use client'

import React from 'react'
import { Award, BarChart3, Columns3, LayoutGrid, TrendingUp, Users } from 'lucide-react'
import type { ReportActorMode, ReportViewSettings } from '@/types/reporting'

interface ReportViewSettingsEditorProps {
  value: ReportViewSettings
  onChange: (next: ReportViewSettings) => void
  sourceKind?: 'System' | 'Excel' | 'SqlServer'
  accentColor?: 'purple' | 'emerald' | 'blue' | 'amber'
}

type TriStateValue = 'auto' | 'show' | 'hide'

function boolToTriState(val: boolean | null | undefined): TriStateValue {
  if (val === true) return 'show'
  if (val === false) return 'hide'
  return 'auto'
}

function triStateToBool(state: TriStateValue): boolean | null {
  if (state === 'show') return true
  if (state === 'hide') return false
  return null
}

const ACTOR_MODE_OPTIONS: { value: ReportActorMode; label: string; hint: string }[] = [
  {
    value: 'auto',
    label: 'تشخیص خودکار بر اساس ستون‌ها',
    hint: 'در صورت وجود ستون حسابرس/مجری در فایل‌های اکسل، تب مربوطه نمایش داده می‌شود.',
  },
  {
    value: 'auditor',
    label: 'ارزیابی عملکرد و کارنامه حسابرسان',
    hint: 'تب کارنامه و رتبه‌بندی بر محور حسابرسان / ممیزان مالیاتی تنظیم می‌شود.',
  },
  {
    value: 'decree',
    label: 'ارزیابی عملکرد و کارنامه مجریان قرار',
    hint: 'تب کارنامه و رتبه‌بندی بر محور مجریان و سرپرستان اجرای قرار تنظیم می‌شود.',
  },
  {
    value: 'office',
    label: 'ارزیابی عملکرد و کارنامه ادارات مالیاتی',
    hint: 'تب کارنامه و رتبه‌بندی بر اساس ادارات امور مالیاتی محاسبه و نمایش داده می‌شود.',
  },
  {
    value: 'none',
    label: 'گزارش عمومی (بدون کارنامه عملکردی)',
    hint: 'این گزارش صرفاً داده جدولی/تحلیلی است و عنوان یا کارنامه ارزیابی نمی‌گیرد.',
  },
]

export const DEFAULT_REPORT_VIEW_SETTINGS: ReportViewSettings = {
  showPivotTab: null,
  showPerformanceTab: null,
  showExecutiveKpiTab: null,
  showSqlSummaryTab: null,
  actorMode: 'auto',
}

export function ReportViewSettingsEditor({
  value,
  onChange,
  sourceKind = 'Excel',
  accentColor = 'purple',
}: ReportViewSettingsEditorProps) {
  const accentRing =
    accentColor === 'emerald'
      ? 'border-emerald-200 bg-emerald-50/40'
      : accentColor === 'blue'
      ? 'border-blue-200 bg-blue-50/40'
      : accentColor === 'amber'
      ? 'border-amber-200 bg-amber-50/40'
      : 'border-purple-200 bg-purple-50/40'

  const accentIcon =
    accentColor === 'emerald'
      ? 'text-emerald-600'
      : accentColor === 'blue'
      ? 'text-blue-600'
      : accentColor === 'amber'
      ? 'text-amber-600'
      : 'text-purple-600'

  const performanceTabPreviewTitle =
    value.actorMode === 'decree'
      ? 'ارزیابی عملکرد و کارنامه مجریان قرار'
      : value.actorMode === 'office'
      ? 'ارزیابی عملکرد و کارنامه ادارات مالیاتی'
      : 'ارزیابی عملکرد و کارنامه حسابرسان'

  const tabRows: {
    key: 'showPerformanceTab' | 'showExecutiveKpiTab' | 'showPivotTab' | 'showSqlSummaryTab'
    title: string
    description: string
    icon: React.ReactNode
    autoHint: string
    visible?: boolean
  }[] = [
    {
      key: 'showPerformanceTab',
      title: performanceTabPreviewTitle,
      description: 'تب هوشمند کارنامه امتیازی (SRS ماتریس ۸×۷ و شاخص‌های سنیم)',
      icon: <Award className="w-4 h-4 text-amber-600 shrink-0" />,
      autoHint: 'خودکار (صرفاً در صورت داشتن ستون ارزیابی)',
      visible: true,
    },
    {
      key: 'showExecutiveKpiTab',
      title: 'داشبورد شاخص‌های کلیدی عملکرد (KPI)',
      description: 'نمای گرافیکی و مدیریتی شاخص‌های مالی، منابع و ادارات',
      icon: <TrendingUp className="w-4 h-4 text-indigo-600 shrink-0" />,
      autoHint: 'خودکار (متناسب با نوع گزارش)',
      visible: true,
    },
    {
      key: 'showPivotTab',
      title: 'جدول محوری (Pivot) اکسل‌وار',
      description: 'ساخت جدول متقاطع چندبعدی، گروه‌بندی و خروجی اکسل',
      icon: <Columns3 className="w-4 h-4 text-amber-700 shrink-0" />,
      autoHint: 'خودکار (پیش‌فرض فعال)',
      visible: true,
    },
    {
      key: 'showSqlSummaryTab',
      title: 'خلاصه آماری و نمودار (SQL Server KPI)',
      description: 'تحلیل و تجمیع مستقیم بر روی جدول یا نمای SQL Server',
      icon: <BarChart3 className="w-4 h-4 text-blue-600 shrink-0" />,
      autoHint: 'خودکار (فعال برای گزارش‌های SQL Server)',
      visible: sourceKind === 'SqlServer',
    },
  ]

  return (
    <div className={`rounded-xl border p-4 space-y-4 ${accentRing}`} dir="rtl">
      <div className="flex items-start justify-between gap-3">
        <div>
          <h4 className="text-xs sm:text-sm font-bold text-slate-800 flex items-center gap-1.5">
            <LayoutGrid className={`w-4 h-4 ${accentIcon}`} />
            <span>پیکربندی تب‌های نمایشی و نوع کارنامه گزارش</span>
          </h4>
          <p className="text-[11px] text-slate-500 mt-0.5 leading-relaxed">
            مشخص کنید کدام زبانه‌ها برای این گزارش نمایش داده شوند و در صورت فعال بودن تب ارزیابی، کارنامه بر محور حسابرسان، مجریان قرار یا ادارات مالیاتی باشد.
          </p>
        </div>
      </div>

      {/* Actor Mode Selector */}
      <div className="rounded-xl border border-slate-200/90 bg-white p-3.5 space-y-2">
        <label className="text-xs font-bold text-slate-700 flex items-center gap-1.5">
          <Users className="w-3.5 h-3.5 text-slate-500" />
          <span>موجودیت محور ارزیابی و عنوان داده‌ها:</span>
        </label>
        <select
          value={value.actorMode || 'auto'}
          onChange={(e) =>
            onChange({
              ...value,
              actorMode: e.target.value as ReportActorMode,
            })
          }
          className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-xs font-bold text-slate-800 focus:border-purple-500 focus:outline-hidden"
        >
          {ACTOR_MODE_OPTIONS.map((opt) => (
            <option key={opt.value} value={opt.value}>
              {opt.label}
            </option>
          ))}
        </select>
        <p className="text-[11px] text-slate-500">
          {ACTOR_MODE_OPTIONS.find((o) => o.value === (value.actorMode || 'auto'))?.hint}
        </p>
      </div>

      {/* Independent Per-Tab Tri-State Controls */}
      <div className="space-y-2">
        {tabRows
          .filter((r) => r.visible !== false)
          .map((row) => {
            const current = boolToTriState(value[row.key])
            return (
              <div
                key={row.key}
                className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5 rounded-xl border border-slate-200/90 bg-white p-3"
              >
                <div className="flex items-start gap-2.5 min-w-0">
                  <div className="mt-0.5 p-1.5 rounded-lg bg-slate-50 border border-slate-100">
                    {row.icon}
                  </div>
                  <div className="min-w-0">
                    <div className="text-xs font-bold text-slate-800">{row.title}</div>
                    <div className="text-[11px] text-slate-500 mt-0.5">{row.description}</div>
                  </div>
                </div>

                <div className="inline-flex items-center rounded-xl bg-slate-100 p-1 border border-slate-200/80 shrink-0 self-end sm:self-center">
                  {(
                    [
                      { id: 'auto', label: 'خودکار' },
                      { id: 'show', label: 'نمایش' },
                      { id: 'hide', label: 'عدم نمایش' },
                    ] as { id: TriStateValue; label: string }[]
                  ).map((opt) => {
                    const isActive = current === opt.id
                    const activeClass =
                      opt.id === 'show'
                        ? 'bg-emerald-600 text-white shadow-2xs'
                        : opt.id === 'hide'
                        ? 'bg-rose-600 text-white shadow-2xs'
                        : 'bg-slate-800 text-white shadow-2xs'

                    return (
                      <button
                        key={opt.id}
                        type="button"
                        onClick={() =>
                          onChange({
                            ...value,
                            [row.key]: triStateToBool(opt.id),
                          })
                        }
                        title={opt.id === 'auto' ? row.autoHint : undefined}
                        className={`px-2.5 py-1 rounded-lg text-[11px] font-bold transition-all cursor-pointer ${
                          isActive ? activeClass : 'text-slate-600 hover:text-slate-900'
                        }`}
                      >
                        {opt.label}
                      </button>
                    )
                  })}
                </div>
              </div>
            )
          })}
      </div>
    </div>
  )
}
