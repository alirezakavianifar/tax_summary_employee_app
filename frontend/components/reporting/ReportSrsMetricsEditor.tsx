'use client'

import React, { useEffect, useMemo, useState } from 'react'
import {
  ChevronDown,
  ChevronUp,
  Layers,
  Loader2,
  RotateCcw,
  SlidersHorizontal,
} from 'lucide-react'
import type { ReportSrsMetricsConfig } from '@/types/reporting'
import {
  SRS_CATEGORIES_META,
  SRS_INDICATORS_META,
  type SrsRuleSetConfig,
} from '@/types/srsAuditorMetrics'
import { auditorMetricsApi } from '@/lib/api/auditorMetrics'

interface ReportSrsMetricsEditorProps {
  value?: ReportSrsMetricsConfig | null
  onChange: (next: ReportSrsMetricsConfig | null) => void
  onEnablePerformanceTab?: () => void
  accentColor?: 'purple' | 'emerald' | 'blue' | 'amber'
}

const ACCENT_STYLES: Record<
  'purple' | 'emerald' | 'blue' | 'amber',
  {
    activeBorder: string
    activeBg: string
    activeText: string
    toggleOn: string
    badge: string
    cellOverride: string
  }
> = {
  purple: {
    activeBorder: 'border-purple-300',
    activeBg: 'bg-purple-50',
    activeText: 'text-purple-700',
    toggleOn: 'bg-purple-600',
    badge: 'bg-purple-100 text-purple-700 border-purple-200',
    cellOverride: 'border-purple-400 bg-purple-50/70 text-purple-900',
  },
  emerald: {
    activeBorder: 'border-emerald-300',
    activeBg: 'bg-emerald-50',
    activeText: 'text-emerald-700',
    toggleOn: 'bg-emerald-600',
    badge: 'bg-emerald-100 text-emerald-700 border-emerald-200',
    cellOverride: 'border-emerald-400 bg-emerald-50/70 text-emerald-900',
  },
  blue: {
    activeBorder: 'border-blue-300',
    activeBg: 'bg-blue-50',
    activeText: 'text-blue-700',
    toggleOn: 'bg-blue-600',
    badge: 'bg-blue-100 text-blue-700 border-blue-200',
    cellOverride: 'border-blue-400 bg-blue-50/70 text-blue-900',
  },
  amber: {
    activeBorder: 'border-amber-300',
    activeBg: 'bg-amber-50',
    activeText: 'text-amber-700',
    toggleOn: 'bg-amber-600',
    badge: 'bg-amber-100 text-amber-700 border-amber-200',
    cellOverride: 'border-amber-400 bg-amber-50/70 text-amber-900',
  },
}

const ALL_INDICATOR_KEYS = SRS_INDICATORS_META.map((i) => i.key)
const ALL_CATEGORY_KEYS = SRS_CATEGORIES_META.map((c) => c.key)

export function ReportSrsMetricsEditor({
  value,
  onChange,
  onEnablePerformanceTab,
  accentColor = 'purple',
}: ReportSrsMetricsEditorProps) {
  const styles = ACCENT_STYLES[accentColor]
  const enabled = Boolean(value?.enabled)

  const [globalRules, setGlobalRules] = useState<SrsRuleSetConfig | null>(null)
  const [loadingRules, setLoadingRules] = useState(false)
  const [showMatrix, setShowMatrix] = useState(false)
  const [showThresholds, setShowThresholds] = useState(false)

  useEffect(() => {
    if (!enabled || globalRules || loadingRules) return
    let active = true
    setLoadingRules(true)
    auditorMetricsApi
      .getSrsRules()
      .then((rules) => {
        if (active && rules) {
          setGlobalRules(rules)
        }
      })
      .catch((err) => {
        console.warn('Failed to load global SRS rules:', err)
      })
      .finally(() => {
        if (active) setLoadingRules(false)
      })
    return () => {
      active = false
    }
  }, [enabled, globalRules, loadingRules])

  const activeIndicators = useMemo(() => {
    if (!value?.enabledIndicators || value.enabledIndicators.length === 0) {
      return ALL_INDICATOR_KEYS
    }
    return value.enabledIndicators
  }, [value?.enabledIndicators])

  const activeCategories = useMemo(() => {
    if (!value?.enabledCategories || value.enabledCategories.length === 0) {
      return ALL_CATEGORY_KEYS
    }
    return value.enabledCategories
  }, [value?.enabledCategories])

  const overrideCount = useMemo(() => {
    const matrix = value?.customWeightsMatrix
    if (!matrix) return 0
    return Object.values(matrix).reduce((acc, row) => acc + Object.keys(row || {}).length, 0)
  }, [value?.customWeightsMatrix])

  const handleToggleEnabled = () => {
    if (enabled) {
      onChange(null)
    } else {
      onChange({
        enabled: true,
        enabledIndicators: [],
        enabledCategories: [],
        customWeightsMatrix: null,
        growthThresholdLegalEntity: null,
        growthThresholdIndividual: null,
        adjustmentThreshold: null,
        dailyDelayPenalty: null,
      })
      onEnablePerformanceTab?.()
    }
  }

  const updateConfig = (patch: Partial<ReportSrsMetricsConfig>) => {
    onChange({
      enabled: true,
      enabledIndicators: value?.enabledIndicators ?? [],
      enabledCategories: value?.enabledCategories ?? [],
      customWeightsMatrix: value?.customWeightsMatrix ?? null,
      growthThresholdLegalEntity: value?.growthThresholdLegalEntity ?? null,
      growthThresholdIndividual: value?.growthThresholdIndividual ?? null,
      adjustmentThreshold: value?.adjustmentThreshold ?? null,
      dailyDelayPenalty: value?.dailyDelayPenalty ?? null,
      ...patch,
    })
  }

  const toggleIndicator = (key: string) => {
    const current = new Set(activeIndicators)
    if (current.has(key)) {
      if (current.size <= 1) return // Keep at least 1 indicator active
      current.delete(key)
    } else {
      current.add(key)
    }
    const nextList = ALL_INDICATOR_KEYS.filter((k) => current.has(k))
    updateConfig({
      enabledIndicators: nextList.length === ALL_INDICATOR_KEYS.length ? [] : nextList,
    })
  }

  const toggleCategory = (key: string) => {
    const current = new Set(activeCategories)
    if (current.has(key)) {
      if (current.size <= 1) return // Keep at least 1 category active
      current.delete(key)
    } else {
      current.add(key)
    }
    const nextList = ALL_CATEGORY_KEYS.filter((k) => current.has(k))
    updateConfig({
      enabledCategories: nextList.length === ALL_CATEGORY_KEYS.length ? [] : nextList,
    })
  }

  const getGlobalWeight = (indKey: string, catKey: string): number => {
    const val = globalRules?.weightsMatrix?.[indKey]?.[catKey]
    return typeof val === 'number' ? val : 0
  }

  const getEffectiveWeight = (indKey: string, catKey: string): number => {
    const override = value?.customWeightsMatrix?.[indKey]?.[catKey]
    if (typeof override === 'number') return override
    return getGlobalWeight(indKey, catKey)
  }

  const isCellOverridden = (indKey: string, catKey: string): boolean => {
    return typeof value?.customWeightsMatrix?.[indKey]?.[catKey] === 'number'
  }

  const handleWeightChange = (indKey: string, catKey: string, rawStr: string) => {
    const parsed = rawStr.trim() === '' ? NaN : Number(rawStr)
    const nextMatrix: Record<string, Record<string, number>> = {}
    if (value?.customWeightsMatrix) {
      for (const [k, row] of Object.entries(value.customWeightsMatrix)) {
        nextMatrix[k] = { ...row }
      }
    }

    const globalVal = getGlobalWeight(indKey, catKey)
    if (Number.isNaN(parsed) || parsed === globalVal) {
      if (nextMatrix[indKey]) {
        delete nextMatrix[indKey][catKey]
        if (Object.keys(nextMatrix[indKey]).length === 0) {
          delete nextMatrix[indKey]
        }
      }
    } else {
      if (!nextMatrix[indKey]) nextMatrix[indKey] = {}
      nextMatrix[indKey][catKey] = Math.max(-1000, Math.min(1000, parsed))
    }

    updateConfig({
      customWeightsMatrix: Object.keys(nextMatrix).length > 0 ? nextMatrix : null,
    })
  }

  const handleResetMatrix = () => {
    updateConfig({ customWeightsMatrix: null })
  }

  return (
    <div className="rounded-xl border border-slate-200 bg-white/90 p-3.5 shadow-2xs">
      <div className="flex items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <div className={`flex h-8 w-8 items-center justify-center rounded-lg border ${styles.activeBorder} ${styles.activeBg}`}>
            <Layers className={`h-4 w-4 ${styles.activeText}`} />
          </div>
          <div>
            <div className="flex items-center gap-2">
              <h5 className="text-xs font-bold text-slate-800">
                تخصیص اختصاصی شاخص‌های ارزیابی (SRS ماتریس ۸×۷)
              </h5>
              {enabled && (
                <span className={`rounded-full border px-2 py-0.5 text-[10px] font-bold ${styles.badge}`}>
                  {activeIndicators.length}/{ALL_INDICATOR_KEYS.length} شاخص
                  {overrideCount > 0 ? ` • ${overrideCount} وزن بازنویسی` : ''}
                </span>
              )}
            </div>
            <p className="text-[11px] text-slate-500">
              {enabled
                ? 'این گزارش از شاخص‌ها و اوزان انتخاب‌شده زیر به جای تنظیمات سراسری استفاده می‌کند.'
                : 'پیش‌فرض: وراثت کامل از ماتریس سراسری صفحه «شاخص‌های ارزیابی عملکرد».'}
            </p>
          </div>
        </div>

        <button
          type="button"
          onClick={handleToggleEnabled}
          aria-pressed={enabled}
          className={`relative inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-full transition-colors ${
            enabled ? styles.toggleOn : 'bg-slate-300'
          }`}
          title={enabled ? 'غیرفعال‌سازی و بازگشت به تنظیمات سراسری' : 'فعال‌سازی تخصیص اختصاصی شاخص‌ها'}
        >
          <span
            className={`inline-block h-4 w-4 transform rounded-full bg-white shadow transition-transform ${
              enabled ? '-translate-x-6' : '-translate-x-1'
            }`}
          />
        </button>
      </div>

      {enabled && (
        <div className="mt-3.5 space-y-3 border-t border-slate-100 pt-3.5">
          {loadingRules ? (
            <div className="flex items-center gap-2 py-2 text-xs text-slate-500">
              <Loader2 className="h-3.5 w-3.5 animate-spin" />
              در حال دریافت ماتریس سراسری SRS...
            </div>
          ) : (
            <>
              {/* Indicators FR-01..FR-08 */}
              <div>
                <div className="mb-2 flex items-center justify-between">
                  <span className="text-[11px] font-bold text-slate-700">
                    شاخص‌های فعال (FR-01 تا FR-08)
                  </span>
                  <div className="flex items-center gap-2 text-[10px]">
                    <button
                      type="button"
                      onClick={() => updateConfig({ enabledIndicators: [] })}
                      className="font-semibold text-slate-600 hover:text-slate-900"
                    >
                      انتخاب همه
                    </button>
                  </div>
                </div>
                <div className="grid grid-cols-1 gap-1.5 sm:grid-cols-2">
                  {SRS_INDICATORS_META.map((ind) => {
                    const isChecked = activeIndicators.includes(ind.key)
                    return (
                      <button
                        key={ind.key}
                        type="button"
                        onClick={() => toggleIndicator(ind.key)}
                        className={`flex items-center gap-2 rounded-lg border px-2.5 py-1.5 text-right text-[11px] transition-all ${
                          isChecked
                            ? `${styles.activeBorder} ${styles.activeBg} ${styles.activeText} font-semibold`
                            : 'border-slate-200 bg-slate-50 text-slate-400 hover:bg-slate-100'
                        }`}
                      >
                        <span
                          className={`rounded px-1.5 py-0.5 text-[9px] font-extrabold ${
                            ind.isNegative
                              ? 'bg-rose-100 text-rose-700'
                              : isChecked
                                ? 'bg-white/80 text-slate-700'
                                : 'bg-slate-200 text-slate-500'
                          }`}
                        >
                          {ind.frCode}
                        </span>
                        <span className="truncate">{ind.titleFa}</span>
                      </button>
                    )
                  })}
                </div>
              </div>

              {/* Tax Categories */}
              <div>
                <div className="mb-2 flex items-center justify-between">
                  <span className="text-[11px] font-bold text-slate-700">
                    دسته‌بندی‌های مالیاتی فعال (۷ گروه)
                  </span>
                  <button
                    type="button"
                    onClick={() => updateConfig({ enabledCategories: [] })}
                    className="text-[10px] font-semibold text-slate-600 hover:text-slate-900"
                  >
                    انتخاب همه
                  </button>
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {SRS_CATEGORIES_META.map((cat) => {
                    const isChecked = activeCategories.includes(cat.key)
                    return (
                      <button
                        key={cat.key}
                        type="button"
                        onClick={() => toggleCategory(cat.key)}
                        className={`rounded-lg border px-2.5 py-1 text-[10px] font-bold transition-all ${
                          isChecked
                            ? `${styles.activeBorder} ${styles.activeBg} ${styles.activeText}`
                            : 'border-slate-200 bg-slate-50 text-slate-400 hover:bg-slate-100'
                        }`}
                      >
                        {cat.shortTitle}
                      </button>
                    )
                  })}
                </div>
              </div>

              {/* Collapsible 8x7 Weights Matrix */}
              <div className="rounded-lg border border-slate-200 bg-slate-50/50">
                <div className="flex items-center justify-between px-3 py-2">
                  <button
                    type="button"
                    onClick={() => setShowMatrix((prev) => !prev)}
                    className="flex items-center gap-1.5 text-[11px] font-bold text-slate-700 hover:text-slate-900"
                  >
                    {showMatrix ? (
                      <ChevronUp className="h-3.5 w-3.5" />
                    ) : (
                      <ChevronDown className="h-3.5 w-3.5" />
                    )}
                    <span>بازنویسی اوزان ماتریس ۸×۷ (اختیاری)</span>
                    {overrideCount > 0 && (
                      <span className={`rounded-full border px-1.5 py-0.2 text-[10px] ${styles.badge}`}>
                        {overrideCount} تغییر
                      </span>
                    )}
                  </button>
                  {overrideCount > 0 && (
                    <button
                      type="button"
                      onClick={handleResetMatrix}
                      className="flex items-center gap-1 text-[10px] font-semibold text-rose-600 hover:text-rose-700"
                    >
                      <RotateCcw className="h-3 w-3" />
                      بازنشانی به اوزان سراسری
                    </button>
                  )}
                </div>

                {showMatrix && (
                  <div className="overflow-x-auto border-t border-slate-200 bg-white p-2">
                    <table className="w-full min-w-[680px] border-collapse text-[10px]">
                      <thead>
                        <tr className="border-b border-slate-200 bg-slate-50 text-slate-600">
                          <th className="p-1.5 text-right font-bold">شاخص</th>
                          {SRS_CATEGORIES_META.filter((c) => activeCategories.includes(c.key)).map(
                            (cat) => (
                              <th key={cat.key} className="p-1.5 text-center font-bold">
                                {cat.shortTitle}
                              </th>
                            )
                          )}
                        </tr>
                      </thead>
                      <tbody>
                        {SRS_INDICATORS_META.filter((i) => activeIndicators.includes(i.key)).map(
                          (ind) => (
                            <tr key={ind.key} className="border-b border-slate-100 last:border-b-0">
                              <td className="p-1.5 text-right font-semibold text-slate-700">
                                <span className="ml-1 inline-block rounded bg-slate-100 px-1 py-0.5 text-[9px] font-bold text-slate-600">
                                  {ind.frCode}
                                </span>
                                {ind.titleFa}
                              </td>
                              {SRS_CATEGORIES_META.filter((c) =>
                                activeCategories.includes(c.key)
                              ).map((cat) => {
                                const overridden = isCellOverridden(ind.key, cat.key)
                                const val = getEffectiveWeight(ind.key, cat.key)
                                return (
                                  <td key={cat.key} className="p-1 text-center">
                                    <input
                                      type="number"
                                      step="0.25"
                                      value={val}
                                      onChange={(e) =>
                                        handleWeightChange(ind.key, cat.key, e.target.value)
                                      }
                                      className={`w-16 rounded border px-1.5 py-1 text-center text-[11px] font-semibold outline-none transition-colors ${
                                        overridden
                                          ? styles.cellOverride
                                          : 'border-slate-200 bg-white text-slate-700 focus:border-slate-400'
                                      }`}
                                      title={
                                        overridden
                                          ? `مقدار سراسری: ${getGlobalWeight(ind.key, cat.key)}`
                                          : 'مقدار سراسری'
                                      }
                                    />
                                  </td>
                                )
                              })}
                            </tr>
                          )
                        )}
                      </tbody>
                    </table>
                  </div>
                )}
              </div>

              {/* Collapsible Threshold Overrides */}
              <div className="rounded-lg border border-slate-200 bg-slate-50/50">
                <button
                  type="button"
                  onClick={() => setShowThresholds((prev) => !prev)}
                  className="flex w-full items-center justify-between px-3 py-2 text-[11px] font-bold text-slate-700 hover:text-slate-900"
                >
                  <span className="flex items-center gap-1.5">
                    <SlidersHorizontal className="h-3.5 w-3.5" />
                    بازنویسی آستانه‌های محاسبه (اختیاری)
                  </span>
                  {showThresholds ? (
                    <ChevronUp className="h-3.5 w-3.5" />
                  ) : (
                    <ChevronDown className="h-3.5 w-3.5" />
                  )}
                </button>

                {showThresholds && (
                  <div className="grid grid-cols-2 gap-2.5 border-t border-slate-200 bg-white p-3 sm:grid-cols-4">
                    <label className="space-y-1 text-[10px]">
                      <span className="font-semibold text-slate-600">آستانه رشد حقوقی (%)</span>
                      <input
                        type="number"
                        step="1"
                        placeholder={String(globalRules?.growthThresholdLegalEntity ?? 700)}
                        value={value?.growthThresholdLegalEntity ?? ''}
                        onChange={(e) =>
                          updateConfig({
                            growthThresholdLegalEntity:
                              e.target.value === '' ? null : Number(e.target.value),
                          })
                        }
                        className="w-full rounded border border-slate-200 px-2 py-1 text-[11px] outline-none focus:border-slate-400"
                      />
                    </label>
                    <label className="space-y-1 text-[10px]">
                      <span className="font-semibold text-slate-600">آستانه رشد حقیقی (%)</span>
                      <input
                        type="number"
                        step="1"
                        placeholder={String(globalRules?.growthThresholdIndividual ?? 500)}
                        value={value?.growthThresholdIndividual ?? ''}
                        onChange={(e) =>
                          updateConfig({
                            growthThresholdIndividual:
                              e.target.value === '' ? null : Number(e.target.value),
                          })
                        }
                        className="w-full rounded border border-slate-200 px-2 py-1 text-[11px] outline-none focus:border-slate-400"
                      />
                    </label>
                    <label className="space-y-1 text-[10px]">
                      <span className="font-semibold text-slate-600">آستانه تعدیل منفی (%)</span>
                      <input
                        type="number"
                        step="0.5"
                        placeholder={String(globalRules?.adjustmentThreshold ?? 15)}
                        value={value?.adjustmentThreshold ?? ''}
                        onChange={(e) =>
                          updateConfig({
                            adjustmentThreshold:
                              e.target.value === '' ? null : Number(e.target.value),
                          })
                        }
                        className="w-full rounded border border-slate-200 px-2 py-1 text-[11px] outline-none focus:border-slate-400"
                      />
                    </label>
                    <label className="space-y-1 text-[10px]">
                      <span className="font-semibold text-slate-600">جریمه تاخیر روزانه</span>
                      <input
                        type="number"
                        step="0.05"
                        placeholder={String(globalRules?.dailyDelayPenalty ?? 0.25)}
                        value={value?.dailyDelayPenalty ?? ''}
                        onChange={(e) =>
                          updateConfig({
                            dailyDelayPenalty:
                              e.target.value === '' ? null : Number(e.target.value),
                          })
                        }
                        className="w-full rounded border border-slate-200 px-2 py-1 text-[11px] outline-none focus:border-slate-400"
                      />
                    </label>
                  </div>
                )}
              </div>
            </>
          )}
        </div>
      )}
    </div>
  )
}
