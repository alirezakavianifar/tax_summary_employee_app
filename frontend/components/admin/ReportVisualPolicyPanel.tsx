'use client'

import React, { useEffect, useState } from 'react'
import {
  Sparkles,
  Save,
  RotateCcw,
  Loader2,
  ShieldCheck,
  Database,
  FileSpreadsheet,
  BookmarkCheck,
  Table2,
  Sliders,
  Check,
  ArrowLeft,
  Calendar,
  Columns,
  Code2,
} from 'lucide-react'
import type {
  ReportVisualPolicy,
  ReportVisualPresetDefaults,
} from '@/types/systemSettings'
import {
  CARD_STYLE_OPTIONS,
  DEFAULT_REPORT_VISUAL_POLICY,
  HOVER_EFFECT_OPTIONS,
  REPORT_THEME_PALETTES,
  ROW_HIGHLIGHT_OPTIONS,
  TABLE_DENSITY_OPTIONS,
  resolveEffectiveReportVisuals,
  type ReportOriginKind,
} from '@/lib/constants/reportVisuals'
import { resolveMenuIcon } from '@/lib/icons/menuIcons'
import { IconTooltipAction } from '@/components/reporting/IconTooltipAction'

interface ReportVisualPolicyPanelProps {
  policy: ReportVisualPolicy
  onSave: (nextPolicy: ReportVisualPolicy) => Promise<void>
  onNotify?: (msg: { type: 'success' | 'error'; text: string }) => void
}

type SourceTabKey = 'systemDefault' | 'excelDefault' | 'sqlServerDefault' | 'presetDefault'

const SOURCE_TABS: {
  key: SourceTabKey
  origin: ReportOriginKind
  label: string
  sampleCode: string
  sampleTitle: string
  icon: React.ReactNode
}[] = [
  {
    key: 'systemDefault',
    origin: 'System',
    label: 'گزارش‌های استاندارد',
    sampleCode: 'REP_PAYROLL_UTIL',
    sampleTitle: 'گزارش بودجه و عملکرد استاندارد',
    icon: <FileSpreadsheet className="w-3.5 h-3.5" />,
  },
  {
    key: 'excelDefault',
    origin: 'Excel',
    label: 'گزارش‌های اکسل کاربران',
    sampleCode: 'REP_CUSTOM_1405',
    sampleTitle: 'گزارش بارگذاری‌شده از اکسل',
    icon: <FileSpreadsheet className="w-3.5 h-3.5" />,
  },
  {
    key: 'sqlServerDefault',
    origin: 'SqlServer',
    label: 'گزارش‌های زنده SQL Server',
    sampleCode: 'REP_SQL_AUDIT',
    sampleTitle: 'گزارش زنده متصل به SQL Server',
    icon: <Database className="w-3.5 h-3.5" />,
  },
  {
    key: 'presetDefault',
    origin: 'Preset',
    label: 'الگوهای ذخیره‌شده (Presets)',
    sampleCode: 'PRESET_OFFICE_01',
    sampleTitle: 'الگوی فیلتر و ستون‌بندی ذخیره‌شده',
    icon: <BookmarkCheck className="w-3.5 h-3.5" />,
  },
]

export function ReportVisualPolicyPanel({
  policy,
  onSave,
  onNotify,
}: ReportVisualPolicyPanelProps) {
  const [draft, setDraft] = useState<ReportVisualPolicy>(policy)
  const [activeSourceTab, setActiveSourceTab] = useState<SourceTabKey>('systemDefault')
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    setDraft(policy)
  }, [policy])

  const activeTabMeta = SOURCE_TABS.find((t) => t.key === activeSourceTab) || SOURCE_TABS[0]
  const activeDefaults = draft[activeSourceTab]

  const updateSourceDefaults = (patch: Partial<ReportVisualPresetDefaults>) => {
    setDraft((prev) => ({
      ...prev,
      [activeSourceTab]: {
        ...prev[activeSourceTab],
        ...patch,
      },
    }))
  }

  const toggleAllowedTheme = (themeKey: string) => {
    setDraft((prev) => {
      const exists = prev.allowedThemes.includes(themeKey)
      if (exists && prev.allowedThemes.length <= 1) return prev
      return {
        ...prev,
        allowedThemes: exists
          ? prev.allowedThemes.filter((t) => t !== themeKey)
          : [...prev.allowedThemes, themeKey],
      }
    })
  }

  const toggleAllowedEffect = (effectKey: string) => {
    setDraft((prev) => {
      const exists = prev.allowedEffects.includes(effectKey)
      if (exists && prev.allowedEffects.length <= 1) return prev
      return {
        ...prev,
        allowedEffects: exists
          ? prev.allowedEffects.filter((e) => e !== effectKey)
          : [...prev.allowedEffects, effectKey],
      }
    })
  }

  const handleSave = async () => {
    try {
      setSaving(true)
      await onSave(draft)
      onNotify?.({
        type: 'success',
        text: 'سیاست جلوه‌های بصری گزارش‌ها و پیش‌فرض‌های سامانه با موفقیت ذخیره شد.',
      })
    } catch (err: any) {
      onNotify?.({
        type: 'error',
        text: err?.message || 'خطا در ذخیره‌سازی سیاست جلوه‌های بصری گزارش‌ها',
      })
    } finally {
      setSaving(false)
    }
  }

  const handleResetDraft = () => {
    setDraft(DEFAULT_REPORT_VISUAL_POLICY)
  }

  const previewVisuals = resolveEffectiveReportVisuals({
    origin: activeTabMeta.origin,
    policy: draft,
  })
  const PreviewIcon = previewVisuals.iconName
    ? resolveMenuIcon(previewVisuals.iconName, FileSpreadsheet)
    : activeTabMeta.origin === 'SqlServer'
    ? Database
    : activeTabMeta.origin === 'Preset'
    ? BookmarkCheck
    : FileSpreadsheet

  return (
    <div className="bg-white rounded-2xl border border-gray-200 shadow-xs p-5 sm:p-6 space-y-6">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-4 border-b border-gray-100">
        <div className="flex items-center gap-3">
          <div className="w-10 h-10 rounded-xl bg-amber-50 text-amber-600 flex items-center justify-center border border-amber-200 shrink-0">
            <Sparkles className="w-5 h-5" />
          </div>
          <div>
            <h2 className="text-sm sm:text-base font-black text-gray-900">
              مدیریت جلوه‌های بصری گزارش‌های استاندارد و کاربران
            </h2>
            <p className="text-xs text-gray-500 mt-0.5">
              تنظیم شدت انیمیشن‌ها، تم پیش‌فرض کارت‌ها، جلوه‌های جدول داده‌ها و اعطای مجوز شخصی‌سازی به کاربران
            </p>
          </div>
        </div>

        <div className="flex items-center gap-2 shrink-0">
          <button
            type="button"
            onClick={handleResetDraft}
            disabled={saving}
            className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl border border-gray-200 bg-gray-50 hover:bg-gray-100 text-xs font-bold text-gray-600 transition-colors cursor-pointer"
          >
            <RotateCcw className="w-3.5 h-3.5" />
            <span>پیش‌فرض پیشنهادی</span>
          </button>

          <button
            type="button"
            onClick={handleSave}
            disabled={saving}
            className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white text-xs font-bold transition-colors shadow-xs disabled:opacity-50 cursor-pointer"
          >
            {saving ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Save className="w-3.5 h-3.5" />}
            <span>ذخیره تنظیمات جلوه‌های گزارش</span>
          </button>
        </div>
      </div>

      {/* Top Grid: Global Intensity & Permissions + Table Effects */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
        {/* Motion Intensity & Permissions */}
        <div className="rounded-xl border border-slate-200 bg-slate-50/50 p-4 space-y-4">
          <div className="flex items-center gap-2 text-xs font-extrabold text-slate-800">
            <Sliders className="w-4 h-4 text-amber-600" />
            <span>سیاست کلان حرکت، انیمیشن و دسترسی کاربران</span>
          </div>

          <div className="space-y-2">
            <label className="block text-[11px] font-bold text-slate-600">
              سطح شدت جلوه‌های بصری در کل سامانه:
            </label>
            <div className="grid grid-cols-3 gap-2">
              {(
                [
                  {
                    value: 'full',
                    title: 'کامل و پویا',
                    desc: 'همه انیمیشن‌ها، درخشش و نبض زنده',
                  },
                  {
                    value: 'subtle',
                    title: 'ملایم سازمانی',
                    desc: 'رنگ‌ها و جابجایی نرم بدون نبض ممتد',
                  },
                  {
                    value: 'minimal',
                    title: 'حداقلی (ایستا)',
                    desc: 'بدون انیمیشن جهت سیستم‌های ضعیف',
                  },
                ] as const
              ).map((opt) => (
                <button
                  key={opt.value}
                  type="button"
                  onClick={() => setDraft((prev) => ({ ...prev, motionMode: opt.value }))}
                  className={`p-2.5 rounded-xl border text-right transition-all cursor-pointer ${
                    draft.motionMode === opt.value
                      ? 'bg-amber-50 border-amber-500 ring-1 ring-amber-400/50 text-amber-950'
                      : 'bg-white border-slate-200 text-slate-600 hover:border-slate-300'
                  }`}
                >
                  <div className="text-xs font-extrabold">{opt.title}</div>
                  <div className="text-[10px] text-slate-500 mt-0.5 leading-snug">{opt.desc}</div>
                </button>
              ))}
            </div>
          </div>

          <div className="space-y-2 pt-1">
            <label className="flex items-center justify-between gap-3 p-2.5 rounded-xl bg-white border border-slate-200 cursor-pointer">
              <div>
                <div className="text-xs font-bold text-slate-800 flex items-center gap-1.5">
                  <ShieldCheck className="w-3.5 h-3.5 text-emerald-600" />
                  <span>مجوز شخصی‌سازی ظاهر توسط سازندگان گزارش (غیرمدیر)</span>
                </div>
                <div className="text-[11px] text-slate-500 mt-0.5">
                  در صورت فعال‌سازی، کاربرانی که مجوز ایجاد/ویرایش گزارش اکسل یا SQL دارند می‌توانند رنگ و افکت کارت را انتخاب کنند.
                </div>
              </div>
              <input
                type="checkbox"
                checked={draft.allowCreatorCustomization}
                onChange={(e) =>
                  setDraft((prev) => ({ ...prev, allowCreatorCustomization: e.target.checked }))
                }
                className="w-4 h-4 rounded text-amber-600 focus:ring-amber-500 shrink-0"
              />
            </label>

            <label className="flex items-center justify-between gap-3 p-2.5 rounded-xl bg-white border border-slate-200 cursor-pointer">
              <div>
                <div className="text-xs font-bold text-slate-800">
                  مجوز شخصی‌سازی ظاهر در الگوهای ذخیره‌شده (Presets)
                </div>
                <div className="text-[11px] text-slate-500 mt-0.5">
                  کاربران هنگام ذخیره پیش‌تنظیم شخصی خود در صفحه «گزارش‌های ذخیره‌شده» بتوانند رنگ و سبک کارت را انتخاب کنند.
                </div>
              </div>
              <input
                type="checkbox"
                checked={draft.allowPresetCustomization}
                onChange={(e) =>
                  setDraft((prev) => ({ ...prev, allowPresetCustomization: e.target.checked }))
                }
                className="w-4 h-4 rounded text-amber-600 focus:ring-amber-500 shrink-0"
              />
            </label>

            <label className="flex items-center justify-between gap-3 p-2.5 rounded-xl bg-white border border-slate-200 cursor-pointer">
              <div>
                <div className="text-xs font-bold text-slate-800">
                  احترام به تنظیمات کاهش حرکت سیستم‌عامل کاربر (Reduced Motion)
                </div>
                <div className="text-[11px] text-slate-500 mt-0.5">
                  اگر مرورگر کاربر کاهش حرکت را فعال کرده باشد، انیمیشن‌ها خودکار غیرفعال می‌شوند.
                </div>
              </div>
              <input
                type="checkbox"
                checked={draft.respectReducedMotion}
                onChange={(e) =>
                  setDraft((prev) => ({ ...prev, respectReducedMotion: e.target.checked }))
                }
                className="w-4 h-4 rounded text-amber-600 focus:ring-amber-500 shrink-0"
              />
            </label>
          </div>
        </div>

        {/* Table Effects & Allowed Palettes */}
        <div className="rounded-xl border border-slate-200 bg-slate-50/50 p-4 space-y-4">
          <div className="flex items-center gap-2 text-xs font-extrabold text-slate-800">
            <Table2 className="w-4 h-4 text-indigo-600" />
            <span>جلوه‌های سراسری جدول داده‌ها و محدوده مجاز کاربران</span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
            {[
              {
                key: 'enableTableDataBars' as const,
                label: 'نمودار میله‌ای درون سلول‌های عددی و ریالی',
              },
              {
                key: 'enableSemanticBadges' as const,
                label: 'رنگ‌بندی هوشمند برچسب وضعیت‌ها',
              },
              {
                key: 'enableSkeletonLoading' as const,
                label: 'نمایش اسکلت درخشان هنگام بارگذاری',
              },
              {
                key: 'enableLiveBeacons' as const,
                label: 'نشانگر زنده (Beacon) در گزارش‌های SQL',
              },
              {
                key: 'enableEntranceAnimation' as const,
                label: 'انیمیشن ورود نرم کارت‌های کاتالوگ',
              },
            ].map((item) => (
              <label
                key={item.key}
                className="flex items-center justify-between gap-2 p-2.5 rounded-xl bg-white border border-slate-200 cursor-pointer text-[11px] font-bold text-slate-700"
              >
                <span>{item.label}</span>
                <input
                  type="checkbox"
                  checked={draft[item.key]}
                  onChange={(e) =>
                    setDraft((prev) => ({ ...prev, [item.key]: e.target.checked }))
                  }
                  className="w-4 h-4 rounded text-indigo-600 focus:ring-indigo-500 shrink-0"
                />
              </label>
            ))}
          </div>

          {/* Allowed Themes & Effects for Non-Admins */}
          <div className="space-y-2.5 pt-1 border-t border-slate-200/80">
            <div>
              <div className="text-[11px] font-bold text-slate-600 mb-1.5">
                رنگ‌های مجاز برای انتخاب توسط کاربران غیرادمین:
              </div>
              <div className="flex flex-wrap gap-1.5">
                {REPORT_THEME_PALETTES.map((pal) => {
                  const isAllowed = draft.allowedThemes.includes(pal.key)
                  return (
                    <button
                      key={pal.key}
                      type="button"
                      onClick={() => toggleAllowedTheme(pal.key)}
                      className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-all cursor-pointer ${
                        isAllowed
                          ? 'bg-white border-slate-800 text-slate-900 shadow-2xs'
                          : 'bg-slate-100 border-slate-200 text-slate-400 opacity-70'
                      }`}
                    >
                      <span
                        className={`w-3 h-3 rounded-full bg-gradient-to-tr ${pal.swatchGradient}`}
                      />
                      <span>{pal.label}</span>
                      {isAllowed && <Check className="w-3 h-3 text-emerald-600" />}
                    </button>
                  )
                })}
              </div>
            </div>

            <div>
              <div className="text-[11px] font-bold text-slate-600 mb-1.5">
                افکت‌های حرکتی مجاز برای کاربران غیرادمین:
              </div>
              <div className="flex flex-wrap gap-1.5">
                {HOVER_EFFECT_OPTIONS.map((eff) => {
                  const isAllowed = draft.allowedEffects.includes(eff.value)
                  return (
                    <button
                      key={eff.value}
                      type="button"
                      onClick={() => toggleAllowedEffect(eff.value)}
                      className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-all cursor-pointer ${
                        isAllowed
                          ? 'bg-indigo-50 border-indigo-300 text-indigo-800'
                          : 'bg-slate-100 border-slate-200 text-slate-400 opacity-70'
                      }`}
                    >
                      <span>{eff.label}</span>
                      {isAllowed && <Check className="w-3 h-3" />}
                    </button>
                  )
                })}
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Per-Source Defaults + Live Card Preview */}
      <div className="rounded-xl border border-slate-200 p-4 space-y-4">
        <div className="flex items-center justify-between flex-wrap gap-2">
          <div className="text-xs font-extrabold text-slate-800">
            پیش‌فرض ظاهر و جلوه‌ها بر اساس نوع گزارش (قابل بازنویسی برای هر گزارش به صورت مجزا)
          </div>
          <div className="flex flex-wrap gap-1.5">
            {SOURCE_TABS.map((tab) => (
              <button
                key={tab.key}
                type="button"
                onClick={() => setActiveSourceTab(tab.key)}
                className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-[11px] font-bold border transition-all cursor-pointer ${
                  activeSourceTab === tab.key
                    ? 'bg-slate-900 text-white border-slate-900 shadow-xs'
                    : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
                }`}
              >
                {tab.icon}
                <span>{tab.label}</span>
              </button>
            ))}
          </div>
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-3 gap-5 items-start">
          <div className="lg:col-span-2 grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-[11px] font-bold text-slate-600 mb-1">تم رنگی پیش‌فرض</label>
              <select
                value={activeDefaults.colorTheme}
                onChange={(e) =>
                  updateSourceDefaults({
                    colorTheme: e.target.value as ReportVisualPresetDefaults['colorTheme'],
                  })
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
              >
                {REPORT_THEME_PALETTES.map((p) => (
                  <option key={p.key} value={p.key}>
                    {p.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-600 mb-1">سبک سطح کارت</label>
              <select
                value={activeDefaults.cardStyle}
                onChange={(e) =>
                  updateSourceDefaults({
                    cardStyle: e.target.value as ReportVisualPresetDefaults['cardStyle'],
                  })
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
              >
                {CARD_STYLE_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-600 mb-1">افکت حرکتی هاور</label>
              <select
                value={activeDefaults.hoverEffect}
                onChange={(e) =>
                  updateSourceDefaults({
                    hoverEffect: e.target.value as ReportVisualPresetDefaults['hoverEffect'],
                  })
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
              >
                {HOVER_EFFECT_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-600 mb-1">تراکم پیش‌فرض جدول</label>
              <select
                value={activeDefaults.tableDensity}
                onChange={(e) =>
                  updateSourceDefaults({
                    tableDensity: e.target.value as ReportVisualPresetDefaults['tableDensity'],
                  })
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
              >
                {TABLE_DENSITY_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-600 mb-1">حالت برجسته‌سازی ردیف جدول</label>
              <select
                value={activeDefaults.rowHighlightMode}
                onChange={(e) =>
                  updateSourceDefaults({
                    rowHighlightMode: e.target.value as ReportVisualPresetDefaults['rowHighlightMode'],
                  })
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
              >
                {ROW_HIGHLIGHT_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </div>

            <div className="flex flex-col justify-end gap-2 pt-1">
              <label className="flex items-center gap-2 text-xs font-bold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={activeDefaults.showDataBars}
                  onChange={(e) => updateSourceDefaults({ showDataBars: e.target.checked })}
                  className="w-4 h-4 rounded text-amber-600"
                />
                <span>میله مقادیر در جدول (Data Bars)</span>
              </label>
              <label className="flex items-center gap-2 text-xs font-bold text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={activeDefaults.semanticBadges}
                  onChange={(e) => updateSourceDefaults({ semanticBadges: e.target.checked })}
                  className="w-4 h-4 rounded text-amber-600"
                />
                <span>رنگ‌بندی هوشمند وضعیت‌ها</span>
              </label>
            </div>
          </div>

          {/* Live Sample Card Preview */}
          <div className="rounded-xl bg-slate-100/80 border border-slate-200 p-3.5 space-y-2">
            <div className="text-[11px] font-bold text-slate-500">پیش‌نمایش زنده کارت (هاور کنید):</div>
            <div
              className={`group relative rounded-2xl border transition-all duration-200 flex flex-col justify-between ${previewVisuals.cardContainerClass}`}
            >
              {previewVisuals.showTopBanner && (
                <div className={`h-1.5 w-full rounded-t-2xl ${previewVisuals.palette.topBannerGradient}`} />
              )}
              <div className="p-4 space-y-2.5">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-1.5 min-w-0">
                    <span className={`p-1.5 rounded-lg border ${previewVisuals.palette.iconBg}`}>
                      <PreviewIcon className="w-3.5 h-3.5" />
                    </span>
                    <IconTooltipAction
                      asStatus
                      size="xs"
                      tooltipPlacement="bottom"
                      label={activeTabMeta.sampleCode}
                      className="bg-slate-100 text-slate-600 border border-slate-200"
                    >
                      <Code2 className="w-3.5 h-3.5" />
                    </IconTooltipAction>
                  </div>

                  {previewVisuals.showLiveBeacon && (
                    <IconTooltipAction
                      asStatus
                      size="xs"
                      tooltipPlacement="bottom"
                      label="SQL Server زنده"
                      className="bg-blue-50 text-blue-700 border border-blue-200"
                    >
                      <span className="relative flex h-2 w-2">
                        <span
                          className={`animate-ping absolute inline-flex h-full w-full rounded-full opacity-75 ${previewVisuals.palette.liveDotPing}`}
                        />
                        <span
                          className={`relative inline-flex rounded-full h-2 w-2 ${previewVisuals.palette.liveDotBg}`}
                        />
                      </span>
                    </IconTooltipAction>
                  )}
                </div>

                <h4 className={`font-extrabold text-xs text-slate-800 ${previewVisuals.palette.titleHover} transition-colors`}>
                  {activeTabMeta.sampleTitle}
                </h4>

                <div className="pt-2 border-t border-slate-100 flex items-center justify-between text-[10px] text-slate-400">
                  <div className="flex items-center gap-2">
                    <span className="inline-flex items-center gap-1 text-slate-600 font-medium">
                      <Calendar className="w-3 h-3 text-amber-600" />
                      ۱۴۰۵/۰۹/۱۱
                    </span>
                    <IconTooltipAction
                      asStatus
                      size="xs"
                      label="۲۲ ستون"
                      className="bg-slate-100 text-slate-600 border border-slate-200"
                    >
                      <Columns className="w-3 h-3" />
                    </IconTooltipAction>
                  </div>
                  <span
                    className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-lg font-bold transition-colors ${previewVisuals.palette.runButton}`}
                  >
                    <span>اجرا</span>
                    <ArrowLeft className="w-3 h-3" />
                  </span>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}
