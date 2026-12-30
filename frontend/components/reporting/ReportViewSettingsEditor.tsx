'use client'

import React, { useState } from 'react'
import {
  Award,
  BarChart3,
  ChevronDown,
  ChevronUp,
  Columns3,
  Database,
  FileSpreadsheet,
  LayoutGrid,
  Lock,
  RotateCcw,
  Sparkles,
  TrendingUp,
  Users,
  GitBranch,
} from 'lucide-react'
import type {
  ReportActorMode,
  ReportCardStyle,
  ReportHoverEffect,
  ReportRowHighlightMode,
  ReportTableDensity,
  ReportViewSettings,
  ReportVisualSettings,
  ReportVisualTheme,
} from '@/types/reporting'
import { TaxpayerDrilldownConfigEditor } from '@/components/reporting/TaxpayerDrilldownConfigEditor'
import { ReportSrsMetricsEditor } from '@/components/reporting/ReportSrsMetricsEditor'
import {
  detectTaxpayerDrilldownConfig,
  type DrilldownColumnCandidate,
} from '@/lib/reporting/taxpayerDrilldownPresets'
import { useAuth } from '@/contexts/AuthContext'
import { useBranding } from '@/contexts/BrandingContext'
import {
  CARD_STYLE_OPTIONS,
  HOVER_EFFECT_OPTIONS,
  REPORT_THEME_PALETTES,
  ROW_HIGHLIGHT_OPTIONS,
  TABLE_DENSITY_OPTIONS,
  TABLE_HEADER_COLOR_PRESETS,
  resolveTableHeaderColors,
  resolveEffectiveReportVisuals,
} from '@/lib/constants/reportVisuals'
import { MENU_ICON_OPTIONS, resolveMenuIcon } from '@/lib/icons/menuIcons'

interface ReportViewSettingsEditorProps {
  value: ReportViewSettings
  onChange: (next: ReportViewSettings) => void
  sourceKind?: 'System' | 'Excel' | 'SqlServer'
  accentColor?: 'purple' | 'emerald' | 'blue' | 'amber'
  columns?: DrilldownColumnCandidate[]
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
  showTaxpayerDrilldownTab: false,
  taxpayerDrilldownConfig: null,
  actorMode: 'auto',
  visualSettings: null,
  srsMetricsConfig: null,
}

const REPORT_ICON_CHOICES = MENU_ICON_OPTIONS.filter((opt) =>
  [
    'FileSpreadsheet',
    'BarChart3',
    'TrendingUp',
    'LayoutDashboard',
    'Coins',
    'Scale',
    'Building2',
    'Users',
    'Award',
    'FileCheck',
    'BookmarkCheck',
    'ClipboardList',
    'Calculator',
    'ShieldCheck',
  ].includes(opt.name)
)

export function ReportViewSettingsEditor({
  value,
  onChange,
  sourceKind = 'Excel',
  accentColor = 'purple',
  columns = [],
}: ReportViewSettingsEditorProps) {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const { reportVisualPolicy, prefersReducedMotion } = useBranding()
  const [showVisualSection, setShowVisualSection] = useState(false)

  const canCustomizeVisuals = isAdmin || reportVisualPolicy.allowCreatorCustomization
  const visualDraft: ReportVisualSettings = value.visualSettings || {}

  const updateVisual = (patch: Partial<ReportVisualSettings>) => {
    const nextVisual: ReportVisualSettings = {
      ...visualDraft,
      ...patch,
    }
    onChange({
      ...value,
      visualSettings: nextVisual,
    })
  }

  const resetVisualsToSystemDefault = () => {
    onChange({
      ...value,
      visualSettings: null,
    })
  }

  const availableThemes = isAdmin
    ? REPORT_THEME_PALETTES
    : REPORT_THEME_PALETTES.filter((p) => reportVisualPolicy.allowedThemes.includes(p.key))

  const availableEffects = isAdmin
    ? HOVER_EFFECT_OPTIONS
    : HOVER_EFFECT_OPTIONS.filter((e) => reportVisualPolicy.allowedEffects.includes(e.value))

  const effectivePreview = resolveEffectiveReportVisuals({
    origin: sourceKind,
    visualSettings: value.visualSettings,
    policy: reportVisualPolicy,
    prefersReducedMotion,
  })
  const PreviewIcon = effectivePreview.iconName
    ? resolveMenuIcon(effectivePreview.iconName, FileSpreadsheet)
    : sourceKind === 'SqlServer'
    ? Database
    : FileSpreadsheet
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

      {/* Optional Update Date Column Override */}
      <div className="rounded-xl border border-slate-200 bg-slate-50/70 p-3 space-y-1.5">
        <label className="block text-xs font-bold text-slate-800">
          ستون تاریخ بروزرسانی داده (برای نشانگر تازگی کارت گزارش)
        </label>
        <select
          value={value.updateDateField ?? ''}
          onChange={(e) =>
            onChange({
              ...value,
              updateDateField: e.target.value === '' ? null : e.target.value,
            })
          }
          className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-xs font-bold text-slate-800 focus:border-purple-500 focus:outline-hidden"
        >
          <option value="">تشخیص خودکار (مثال: تاریخ بروزرسانی / LastUpdated)</option>
          <option value="none">غیرفعال — فقط از تاریخ ثبت/ویرایش گزارش استفاده شود</option>
          {columns.map((col) => (
            <option key={col.fieldName} value={col.fieldName}>
              {col.persianLabel} ({col.fieldName})
            </option>
          ))}
        </select>
        <p className="text-[10px] text-slate-500">
          اگر گزارش دارای ستونی مانند «تاریخ بروزرسانی» باشد، جدیدترین تاریخ آن ستون برای نشانگر تازگی کارت استفاده می‌شود.
        </p>
      </div>

      {/* Optional Per-Report SRS 8x7 Evaluation Metrics Assignment */}
      {value.actorMode !== 'none' && (
        <ReportSrsMetricsEditor
          value={value.srsMetricsConfig}
          onChange={(nextSrs) =>
            onChange({
              ...value,
              srsMetricsConfig: nextSrs,
            })
          }
          onEnablePerformanceTab={() => {
            if (value.showPerformanceTab !== true) {
              onChange({
                ...value,
                showPerformanceTab: true,
                srsMetricsConfig: value.srsMetricsConfig ?? {
                  enabled: true,
                  enabledIndicators: [],
                  enabledCategories: [],
                  customWeightsMatrix: null,
                  growthThresholdLegalEntity: null,
                  growthThresholdIndividual: null,
                  adjustmentThreshold: null,
                  dailyDelayPenalty: null,
                },
              })
            }
          }}
          accentColor={accentColor}
        />
      )}

      {/* Independent Per-Tab Tri-State Controls */}
      <div className="space-y-2">
        {/* 3-Stage Taxpayer Drill-Down Toggle (main5.html style) */}
        <div className="rounded-xl border border-indigo-200/90 bg-white p-3">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
            <div className="flex items-start gap-2.5 min-w-0">
              <div className="mt-0.5 p-1.5 rounded-lg bg-indigo-50 border border-indigo-100">
                <GitBranch className="w-4 h-4 text-indigo-600 shrink-0" />
              </div>
              <div className="min-w-0">
                <div className="text-xs font-bold text-slate-800 flex items-center gap-1.5 flex-wrap">
                  <span>نمای سلسله‌مراتبی تفکیک مودیان (سه‌مرحله‌ای سنیم)</span>
                  <span className="text-[10px] font-extrabold px-1.5 py-0.5 rounded-full bg-indigo-100 text-indigo-800">
                    مشابه main5
                  </span>
                </div>
                <div className="text-[11px] text-slate-500 mt-0.5">
                  فهرست مودیان ← گزارش خلاصه پرونده‌ها ← تفکیک جزئیات ردیف انتخاب‌شده (قطعی / دادرسی)
                </div>
              </div>
            </div>

            <div className="inline-flex items-center rounded-xl bg-slate-100 p-1 border border-slate-200/80 shrink-0 self-end sm:self-center">
              {[
                { enabled: true, label: 'فعال (ساخت نما)', activeClass: 'bg-indigo-600 text-white shadow-2xs' },
                { enabled: false, label: 'غیرفعال', activeClass: 'bg-slate-700 text-white shadow-2xs' },
              ].map((opt) => {
                const isActive = Boolean(value.showTaxpayerDrilldownTab) === opt.enabled
                return (
                  <button
                    key={String(opt.enabled)}
                    type="button"
                    onClick={() => {
                      if (opt.enabled) {
                        onChange({
                          ...value,
                          showTaxpayerDrilldownTab: true,
                          taxpayerDrilldownConfig:
                            value.taxpayerDrilldownConfig || detectTaxpayerDrilldownConfig(columns),
                        })
                      } else {
                        onChange({
                          ...value,
                          showTaxpayerDrilldownTab: false,
                        })
                      }
                    }}
                    className={`px-2.5 py-1 rounded-lg text-[11px] font-bold transition-all cursor-pointer ${
                      isActive ? opt.activeClass : 'text-slate-600 hover:text-slate-900'
                    }`}
                  >
                    {opt.label}
                  </button>
                )
              })}
            </div>
          </div>

          {value.showTaxpayerDrilldownTab && (
            <TaxpayerDrilldownConfigEditor
              value={value.taxpayerDrilldownConfig || detectTaxpayerDrilldownConfig(columns)}
              onChange={(nextCfg) =>
                onChange({
                  ...value,
                  showTaxpayerDrilldownTab: true,
                  taxpayerDrilldownConfig: nextCfg,
                })
              }
              columns={columns}
              accentColor={accentColor}
            />
          )}
        </div>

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

      {/* Collapsible Visual Effects & Card/Table Styling Section */}
      <div className="rounded-xl border border-slate-200/90 bg-white overflow-hidden">
        <button
          type="button"
          onClick={() => setShowVisualSection((prev) => !prev)}
          className="w-full flex items-center justify-between gap-2 px-3.5 py-2.5 text-right hover:bg-slate-50 transition-colors cursor-pointer"
        >
          <div className="flex items-center gap-2 min-w-0">
            <Sparkles className={`w-4 h-4 shrink-0 ${accentIcon}`} />
            <span className="text-xs font-bold text-slate-800">
              ظاهر، رنگ‌بندی و جلوه‌های بصری کارت و جدول گزارش
            </span>
            {value.visualSettings && (
              <span className="text-[10px] font-bold px-2 py-0.5 rounded-full bg-amber-50 text-amber-800 border border-amber-200">
                سفارشی
              </span>
            )}
          </div>
          {showVisualSection ? (
            <ChevronUp className="w-4 h-4 text-slate-400 shrink-0" />
          ) : (
            <ChevronDown className="w-4 h-4 text-slate-400 shrink-0" />
          )}
        </button>

        {showVisualSection && (
          <div className="px-3.5 pb-3.5 pt-2 border-t border-slate-100 space-y-3.5">
            {!canCustomizeVisuals ? (
              <div className="flex items-center gap-2 p-3 rounded-xl bg-slate-50 border border-slate-200 text-[11px] text-slate-600">
                <Lock className="w-4 h-4 text-slate-400 shrink-0" />
                <span>
                  سفارشی‌سازی جلوه‌های بصری گزارش‌ها در حال حاضر توسط مدیر ارشد سامانه محدود شده است و این گزارش از ظاهر استاندارد سامانه استفاده می‌کند.
                </span>
              </div>
            ) : (
              <>
                <div className="flex items-center justify-between gap-2 flex-wrap">
                  <span className="text-[11px] text-slate-500">
                    پیش‌نمایش کارت: <strong className="text-slate-700">{effectivePreview.palette.label}</strong>
                  </span>
                  {value.visualSettings && (
                    <button
                      type="button"
                      onClick={resetVisualsToSystemDefault}
                      className="inline-flex items-center gap-1 text-[11px] font-bold text-slate-500 hover:text-amber-700 cursor-pointer"
                    >
                      <RotateCcw className="w-3 h-3" />
                      <span>بازگردانی به پیش‌فرض سامانه</span>
                    </button>
                  )}
                </div>

                {/* Color Theme Swatches */}
                <div className="space-y-1.5">
                  <div className="text-[11px] font-bold text-slate-700">تم رنگی گزارش:</div>
                  <div className="flex flex-wrap gap-1.5">
                    <button
                      type="button"
                      onClick={() => updateVisual({ colorTheme: 'auto' })}
                      className={`px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-all cursor-pointer ${
                        !visualDraft.colorTheme || visualDraft.colorTheme === 'auto'
                          ? 'bg-slate-800 text-white border-slate-800'
                          : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
                      }`}
                    >
                      خودکار سامانه
                    </button>
                    {availableThemes.map((pal) => {
                      const active = visualDraft.colorTheme === pal.key
                      return (
                        <button
                          key={pal.key}
                          type="button"
                          onClick={() => updateVisual({ colorTheme: pal.key as ReportVisualTheme })}
                          className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-all cursor-pointer ${
                            active
                              ? 'bg-white border-slate-900 text-slate-900 ring-1 ring-slate-900/20'
                              : 'bg-white border-slate-200 text-slate-600 hover:bg-slate-50'
                          }`}
                        >
                          <span className={`w-2.5 h-2.5 rounded-full bg-gradient-to-tr ${pal.swatchGradient}`} />
                          <span>{pal.label}</span>
                        </button>
                      )
                    })}
                  </div>
                </div>

                {/* Card Style & Hover Effect */}
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                  <div>
                    <label className="block text-[11px] font-bold text-slate-700 mb-1">سبک کارت در کاتالوگ</label>
                    <select
                      value={visualDraft.cardStyle || ''}
                      onChange={(e) =>
                        updateVisual({
                          cardStyle: (e.target.value || null) as ReportCardStyle | null,
                        })
                      }
                      className="w-full rounded-xl border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-bold text-slate-800"
                    >
                      <option value="">پیش‌فرض سامانه</option>
                      {CARD_STYLE_OPTIONS.map((opt) => (
                        <option key={opt.value} value={opt.value}>
                          {opt.label}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label className="block text-[11px] font-bold text-slate-700 mb-1">افکت حرکتی کارت</label>
                    <select
                      value={visualDraft.hoverEffect || ''}
                      onChange={(e) =>
                        updateVisual({
                          hoverEffect: (e.target.value || null) as ReportHoverEffect | null,
                        })
                      }
                      className="w-full rounded-xl border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-bold text-slate-800"
                    >
                      <option value="">پیش‌فرض سامانه</option>
                      {availableEffects.map((opt) => (
                        <option key={opt.value} value={opt.value}>
                          {opt.label}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label className="block text-[11px] font-bold text-slate-700 mb-1">تراکم نمایش جدول داده‌ها</label>
                    <select
                      value={visualDraft.tableDensity || ''}
                      onChange={(e) =>
                        updateVisual({
                          tableDensity: (e.target.value || null) as ReportTableDensity | null,
                        })
                      }
                      className="w-full rounded-xl border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-bold text-slate-800"
                    >
                      <option value="">پیش‌فرض سامانه</option>
                      {TABLE_DENSITY_OPTIONS.map((opt) => (
                        <option key={opt.value} value={opt.value}>
                          {opt.label}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label className="block text-[11px] font-bold text-slate-700 mb-1">حالت ردیف‌های جدول</label>
                    <select
                      value={visualDraft.rowHighlightMode || ''}
                      onChange={(e) =>
                        updateVisual({
                          rowHighlightMode: (e.target.value || null) as ReportRowHighlightMode | null,
                        })
                      }
                      className="w-full rounded-xl border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-bold text-slate-800"
                    >
                      <option value="">پیش‌فرض سامانه</option>
                      {ROW_HIGHLIGHT_OPTIONS.map((opt) => (
                        <option key={opt.value} value={opt.value}>
                          {opt.label}
                        </option>
                      ))}
                    </select>
                  </div>
                </div>

                {/* Table Header Color Picker */}
                <div className="space-y-2 rounded-xl border border-slate-200 bg-slate-50/60 p-3">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-[11px] font-bold text-slate-700">رنگ نوار سرستون جدول:</span>
                    {(visualDraft.tableHeaderBg || visualDraft.tableHeaderText) && (
                      <button
                        type="button"
                        onClick={() => updateVisual({ tableHeaderBg: null, tableHeaderText: null })}
                        className="text-[10px] font-bold text-rose-600 hover:underline cursor-pointer"
                      >
                        بازگشت به پیش‌فرض
                      </button>
                    )}
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    {TABLE_HEADER_COLOR_PRESETS.map((preset) => {
                      const active = (visualDraft.tableHeaderBg || '#0f172a').toLowerCase() === preset.bg.toLowerCase()
                      return (
                        <button
                          key={preset.bg}
                          type="button"
                          onClick={() => updateVisual({ tableHeaderBg: preset.bg, tableHeaderText: null })}
                          title={preset.label}
                          style={{ backgroundColor: preset.bg }}
                          className={`w-6 h-6 rounded-lg border transition cursor-pointer ${
                            active
                              ? 'ring-2 ring-amber-500 ring-offset-1 border-white'
                              : 'border-slate-300/80 hover:scale-105'
                          }`}
                        />
                      )
                    })}
                    <label
                      className="inline-flex items-center gap-1.5 px-2 py-1 rounded-lg border border-slate-300 bg-white text-[10px] font-bold text-slate-700 cursor-pointer hover:bg-slate-50"
                      title="انتخاب رنگ دلخواه"
                    >
                      <input
                        type="color"
                        value={visualDraft.tableHeaderBg || '#0f172a'}
                        onChange={(e) => updateVisual({ tableHeaderBg: e.target.value, tableHeaderText: null })}
                        className="w-4 h-4 rounded border-0 p-0 cursor-pointer bg-transparent"
                      />
                      <span>دلخواه</span>
                    </label>
                  </div>
                  {(() => {
                    const preview = resolveTableHeaderColors(visualDraft.tableHeaderBg, visualDraft.tableHeaderText)
                    return (
                      <div
                        style={{ backgroundColor: preview.bg, color: preview.text, borderColor: preview.border }}
                        className="rounded-lg border px-3 py-1.5 text-[11px] font-bold flex items-center justify-between"
                      >
                        <span>پیش‌نمایش سرستون: نام مودی</span>
                        <span className="font-mono text-[10px] opacity-80" dir="ltr">{preview.bg}</span>
                      </div>
                    )
                  })()}
                </div>

                {/* Icon Picker */}
                <div className="space-y-1.5">
                  <div className="text-[11px] font-bold text-slate-700">آیکون کارت گزارش:</div>
                  <div className="flex flex-wrap gap-1.5">
                    <button
                      type="button"
                      onClick={() => updateVisual({ iconName: null })}
                      className={`px-2 py-1 rounded-lg text-[11px] font-bold border cursor-pointer ${
                        !visualDraft.iconName
                          ? 'bg-slate-800 text-white border-slate-800'
                          : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
                      }`}
                    >
                      پیش‌فرض
                    </button>
                    {REPORT_ICON_CHOICES.map((opt) => {
                      const IconComp = opt.icon
                      const active = visualDraft.iconName === opt.name
                      return (
                        <button
                          key={opt.name}
                          type="button"
                          title={opt.label}
                          onClick={() => updateVisual({ iconName: opt.name })}
                          className={`p-1.5 rounded-lg border transition-colors cursor-pointer ${
                            active
                              ? 'bg-amber-50 border-amber-500 text-amber-800'
                              : 'bg-white border-slate-200 text-slate-500 hover:text-slate-800 hover:bg-slate-50'
                          }`}
                        >
                          <IconComp className="w-3.5 h-3.5" />
                        </button>
                      )
                    })}
                  </div>
                </div>

                {/* Table & Beacon Checkboxes */}
                <div className="grid grid-cols-1 sm:grid-cols-3 gap-2 pt-1">
                  <label className="flex items-center gap-2 text-[11px] font-bold text-slate-700 cursor-pointer p-2 rounded-lg bg-slate-50 border border-slate-200/80">
                    <input
                      type="checkbox"
                      checked={visualDraft.showDataBars ?? reportVisualPolicy.enableTableDataBars}
                      onChange={(e) => updateVisual({ showDataBars: e.target.checked })}
                      className="w-3.5 h-3.5 rounded text-amber-600"
                    />
                    <span>میله مقادیر در جدول</span>
                  </label>

                  <label className="flex items-center gap-2 text-[11px] font-bold text-slate-700 cursor-pointer p-2 rounded-lg bg-slate-50 border border-slate-200/80">
                    <input
                      type="checkbox"
                      checked={visualDraft.semanticBadges ?? reportVisualPolicy.enableSemanticBadges}
                      onChange={(e) => updateVisual({ semanticBadges: e.target.checked })}
                      className="w-3.5 h-3.5 rounded text-amber-600"
                    />
                    <span>برچسب وضعیت رنگی</span>
                  </label>

                  <label className="flex items-center gap-2 text-[11px] font-bold text-slate-700 cursor-pointer p-2 rounded-lg bg-slate-50 border border-slate-200/80">
                    <input
                      type="checkbox"
                      checked={visualDraft.showLiveBeacon ?? (sourceKind === 'SqlServer')}
                      onChange={(e) => updateVisual({ showLiveBeacon: e.target.checked })}
                      className="w-3.5 h-3.5 rounded text-amber-600"
                    />
                    <span>نشانگر نبض زنده</span>
                  </label>
                </div>

                {/* Compact Live Mini Preview */}
                <div className={`group rounded-xl border transition-all duration-200 ${effectivePreview.cardContainerClass}`}>
                  {effectivePreview.showTopBanner && (
                    <div className={`h-1 w-full ${effectivePreview.palette.topBannerGradient}`} />
                  )}
                  <div className="p-2.5 flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2 min-w-0">
                      <span className={`p-1.5 rounded-lg border shrink-0 ${effectivePreview.palette.iconBg}`}>
                        <PreviewIcon className="w-3.5 h-3.5" />
                      </span>
                      <span className={`text-xs font-extrabold text-slate-800 truncate ${effectivePreview.palette.titleHover}`}>
                        پیش‌نمایش کارت گزارش در کاتالوگ
                      </span>
                    </div>
                    <span className={`px-2 py-0.5 rounded-lg text-[10px] font-bold shrink-0 ${effectivePreview.palette.runButton}`}>
                      اجرا
                    </span>
                  </div>
                </div>
              </>
            )}
          </div>
        )}
      </div>
    </div>
  )
}
