'use client'

import React, { useEffect, useState } from 'react'
import Link from 'next/link'
import { reportingApi } from '@/lib/api/reporting'
import {
  SavedReportPreset,
  SavedPivotPresetEnvelope,
  SavedTablePresetEnvelope,
  ReportVisualSettings,
} from '@/types/reporting'
import { useBranding } from '@/contexts/BrandingContext'
import { resolveEffectiveReportVisuals } from '@/lib/constants/reportVisuals'
import { resolveMenuIcon } from '@/lib/icons/menuIcons'
import { IconTooltipAction } from '@/components/reporting/IconTooltipAction'
import {
  BookmarkCheck,
  Play,
  Trash2,
  Share2,
  Calendar,
  FileSpreadsheet,
  AlertCircle,
  PlusCircle,
  Columns3,
  Code2,
} from 'lucide-react'

export default function SavedReportsPage() {
  const { reportVisualPolicy, prefersReducedMotion } = useBranding()
  const [presets, setPresets] = useState<SavedReportPreset[]>([])
  const [isLoading, setIsLoading] = useState<boolean>(true)
  const [error, setError] = useState<string | null>(null)

  const loadPresets = async () => {
    try {
      setIsLoading(true)
      setError(null)
      const data = await reportingApi.getSavedPresets()
      setPresets(data)
    } catch (err: any) {
      console.error('Failed to load presets:', err)
      setError(err?.response?.data?.error || 'خطا در بارگذاری الگوهای ذخیره‌شده')
    } finally {
      setIsLoading(false)
    }
  }

  useEffect(() => {
    loadPresets()
  }, [])

  const handleDelete = async (id: string, name: string) => {
    if (!window.confirm(`آیا از حذف الگوی «${name}» اطمینان دارید؟`)) return

    try {
      await reportingApi.deletePreset(id)
      setPresets((prev) => prev.filter((p) => p.id !== id))
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در حذف الگو')
    }
  }

  return (
    <div className="space-y-6">
      {/* Page Header */}
      <div className="bg-white p-5 rounded-2xl border border-slate-200/90 shadow-xs flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-xl sm:text-2xl font-black text-slate-800 tracking-tight flex items-center gap-2">
            <BookmarkCheck className="w-6 h-6 text-amber-600" />
            الگوها و گزارش‌های از پیش ذخیره‌شده (Presets)
          </h1>
          <p className="text-xs text-slate-500 mt-1">
            پیش‌تنظیم‌های فیلتر و ستون‌بندی‌های پرکاربرد جهت اجرای سریع و اشتراک در اداره
          </p>
        </div>

        <Link
          href="/reporting/standard"
          className="inline-flex items-center gap-2 px-4 py-2 text-xs font-bold text-amber-700 bg-amber-50 hover:bg-amber-100 rounded-xl border border-amber-200 transition-colors cursor-pointer"
        >
          <PlusCircle className="w-4 h-4" />
          <span>ایجاد الگوی جدید از گزارش‌ها</span>
        </Link>
      </div>

      {error && (
        <div className="p-4 bg-rose-50 border border-rose-200 text-rose-700 rounded-2xl text-xs flex items-center gap-2">
          <AlertCircle className="w-4 h-4" />
          <span>{error}</span>
        </div>
      )}

      {/* Presets Grid */}
      {isLoading ? (
        <div className="flex items-center justify-center py-20 text-xs font-bold text-slate-400">
          <span className="w-2.5 h-2.5 rounded-full bg-amber-500 animate-ping mr-2" />
          در حال بارگذاری الگوها...
        </div>
      ) : presets.length === 0 ? (
        <div className="bg-white rounded-2xl border border-slate-200 p-12 text-center text-slate-500 text-xs space-y-3">
          <BookmarkCheck className="w-10 h-10 text-slate-300 mx-auto" />
          <div className="font-bold text-slate-700 text-sm">هیچ الگوی ذخیره‌شده‌ای یافت نشد</div>
          <p className="text-slate-400 max-w-md mx-auto">
            هنگام مشاهده گزارش‌های استاندارد، با کلیک بر روی دکمه «ذخیره الگو» می‌توانید فیلترها و تنظیمات جاری خود را جهت دسترسی‌های بعدی در این صفحه ذخیره نمایید.
          </p>
          <Link
            href="/reporting/standard"
            className="inline-flex items-center gap-2 px-4 py-2 text-xs font-bold text-white bg-amber-600 hover:bg-amber-700 rounded-xl shadow-xs"
          >
            مشاهده کاتالوگ گزارش‌ها
          </Link>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
          {presets.map((preset, cardIndex) => {
            let isPivotPreset = false
            let presetVisualSettings: ReportVisualSettings | null | undefined = null
            if (preset.visibleColumnsJson) {
              try {
                const parsed = JSON.parse(preset.visibleColumnsJson) as
                  | SavedPivotPresetEnvelope
                  | SavedTablePresetEnvelope
                if (parsed?.viewMode === 'pivot') isPivotPreset = true
                if (parsed?.visualSettings) presetVisualSettings = parsed.visualSettings
              } catch {
                // ignore non-JSON
              }
            }
            const visuals = resolveEffectiveReportVisuals({
              origin: 'Preset',
              visualSettings: presetVisualSettings,
              policy: reportVisualPolicy,
              prefersReducedMotion,
            })
            const PresetIcon = visuals.iconName
              ? resolveMenuIcon(visuals.iconName, BookmarkCheck)
              : isPivotPreset
              ? Columns3
              : BookmarkCheck
            const targetHref = `/reporting/standard/${preset.reportCode}?presetId=${preset.id}${
              isPivotPreset ? '&view=pivot' : ''
            }`
            return (
            <div
              key={preset.id}
              style={
                visuals.entranceAnimation
                  ? { animationDelay: `${Math.min(cardIndex, 8) * 35}ms` }
                  : undefined
              }
              className={`group rounded-2xl p-5 border shadow-xs transition-all duration-200 flex flex-col justify-between ${
                visuals.cardContainerClass
              } ${visuals.entranceAnimation ? 'animate-report-fade-up' : ''}`}
            >
              {visuals.showTopBanner && (
                <div className={`h-1.5 -mx-5 -mt-5 mb-4 rounded-t-2xl ${visuals.palette.topBannerGradient}`} />
              )}
              <div>
                <div className="flex items-center justify-between gap-2 mb-2">
                  <div className="flex items-center gap-1.5 min-w-0">
                    <span className={`p-1 rounded-lg border shrink-0 ${visuals.palette.iconBg}`}>
                      <PresetIcon className="w-3.5 h-3.5" />
                    </span>
                    <IconTooltipAction
                      asStatus
                      size="xs"
                      tooltipPlacement="bottom"
                      label={preset.reportCode}
                      className="bg-slate-100 text-slate-600 border border-slate-200"
                    >
                      <Code2 className="w-3.5 h-3.5" />
                    </IconTooltipAction>
                  </div>

                  <div className="flex items-center gap-1 shrink-0">
                    {isPivotPreset && (
                      <IconTooltipAction
                        asStatus
                        size="xs"
                        tooltipPlacement="bottom"
                        label="جدول محوری (Pivot)"
                        className="bg-amber-50 text-amber-800 border border-amber-200"
                      >
                        <Columns3 className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    )}

                    {preset.isSharedWithOffice && (
                      <IconTooltipAction
                        asStatus
                        size="xs"
                        tooltipPlacement="bottom"
                        label="اشتراک با همکاران اداره"
                        className="bg-teal-50 text-teal-700 border border-teal-200"
                      >
                        <Share2 className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    )}
                  </div>
                </div>

                <h3 className={`font-extrabold text-sm text-slate-800 mb-2 leading-snug ${visuals.palette.titleHover} transition-colors`}>
                  {preset.presetName}
                </h3>

                <div className="text-[11px] text-slate-500 flex items-center gap-1 mb-4">
                  <Calendar className="w-3.5 h-3.5 text-amber-600 shrink-0" />
                  <span>{new Date(preset.createdAt).toLocaleDateString('fa-IR')}</span>
                </div>
              </div>

              <div className="pt-3 border-t border-slate-100 flex items-center justify-between mt-auto">
                <IconTooltipAction
                  label="حذف الگو"
                  ariaLabel={`حذف الگوی ${preset.presetName}`}
                  onClick={() => handleDelete(preset.id, preset.presetName)}
                  className="text-slate-500 bg-slate-50 hover:text-rose-600 hover:bg-rose-50"
                >
                  <Trash2 className="w-4 h-4" />
                </IconTooltipAction>

                <Link
                  href={targetHref}
                  className={`inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-xl text-xs font-bold transition-all shadow-xs ${visuals.palette.runButton}`}
                >
                  <Play className="w-3 h-3 fill-current" />
                  <span>اجرای الگو</span>
                </Link>
              </div>
            </div>
            )
          })}
        </div>
      )}
    </div>
  )
}
