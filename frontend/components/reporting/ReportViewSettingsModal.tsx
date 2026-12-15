'use client'

import React, { useEffect, useState } from 'react'
import { X, LayoutGrid, Save, Loader2, AlertCircle, CheckCircle2, Clock } from 'lucide-react'
import { reportingApi } from '@/lib/api/reporting'
import { useAuth } from '@/contexts/AuthContext'
import { useReportAlerts } from '@/contexts/ReportAlertsContext'
import type { ReportDefinition, ReportViewSettings } from '@/types/reporting'
import {
  DEFAULT_REPORT_VIEW_SETTINGS,
  ReportViewSettingsEditor,
} from '@/components/reporting/ReportViewSettingsEditor'

interface ReportViewSettingsModalProps {
  isOpen: boolean
  report: ReportDefinition | null
  onClose: () => void
  onSaved?: (updated: ReportDefinition) => void
}

export function ReportViewSettingsModal({
  isOpen,
  report,
  onClose,
  onSaved,
}: ReportViewSettingsModalProps) {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const { refreshAlerts } = useReportAlerts()
  const [viewSettings, setViewSettings] = useState<ReportViewSettings>(DEFAULT_REPORT_VIEW_SETTINGS)
  const [freshnessIntervalDraft, setFreshnessIntervalDraft] = useState<string>('')
  const [isSaving, setIsSaving] = useState(false)
  const [isMarkingRefreshed, setIsMarkingRefreshed] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  useEffect(() => {
    if (isOpen && report) {
      setViewSettings({
        ...DEFAULT_REPORT_VIEW_SETTINGS,
        ...(report.viewSettings || {}),
        actorMode: report.viewSettings?.actorMode || 'auto',
      })
      setFreshnessIntervalDraft(
        report.freshness?.refreshIntervalDays != null
          ? String(report.freshness.refreshIntervalDays)
          : ''
      )
      setError(null)
      setSuccess(null)
    }
  }, [isOpen, report])

  if (!isOpen || !report) return null

  const handleSave = async () => {
    try {
      setIsSaving(true)
      setError(null)
      let updated = await reportingApi.updateViewSettings(report.code, viewSettings)
      if (isAdmin) {
        const nextInterval = freshnessIntervalDraft === '' ? null : Number(freshnessIntervalDraft)
        updated = await reportingApi.updateReportFreshnessSettings(report.code, {
          refreshIntervalDays: nextInterval,
          clearRefreshInterval: freshnessIntervalDraft === '',
        })
        await refreshAlerts(true)
      }
      setSuccess('تنظیمات نمایش و پایش تازگی گزارش با موفقیت ذخیره شد.')
      if (onSaved) onSaved(updated)
      setTimeout(() => {
        onClose()
      }, 900)
    } catch (err: any) {
      setError(err?.response?.data?.error || err?.message || 'خطا در ذخیره تنظیمات نمایش گزارش')
    } finally {
      setIsSaving(false)
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 p-4 backdrop-blur-xs animate-in fade-in duration-150">
      <div
        className="w-full max-w-2xl rounded-2xl bg-white shadow-2xl ring-1 ring-slate-200 overflow-hidden"
        dir="rtl"
      >
        <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-amber-50 text-amber-700 border border-amber-200">
              <LayoutGrid className="h-4 w-4" />
            </div>
            <div>
              <h3 className="text-sm font-black text-slate-800">
                تنظیمات نمایش تب‌های گزارش
              </h3>
              <p className="text-[11px] text-slate-500 mt-0.5">
                {report.title} <span className="font-mono text-amber-700">({report.code})</span>
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 cursor-pointer"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

        <div className="p-5 space-y-4 max-h-[75vh] overflow-y-auto">
          {error && (
            <div className="flex items-center gap-2 rounded-xl bg-rose-50 border border-rose-200 p-3 text-xs text-rose-700">
              <AlertCircle className="h-4 w-4 shrink-0" />
              <span>{error}</span>
            </div>
          )}

          {success && (
            <div className="flex items-center gap-2 rounded-xl bg-emerald-50 border border-emerald-200 p-3 text-xs text-emerald-700">
              <CheckCircle2 className="h-4 w-4 shrink-0" />
              <span>{success}</span>
            </div>
          )}

          <ReportViewSettingsEditor
            value={viewSettings}
            onChange={setViewSettings}
            sourceKind={report.sourceKind || 'System'}
            accentColor="amber"
            columns={report.columns || []}
          />

          {isAdmin && (
            <div className="rounded-xl border border-slate-200 bg-slate-50/70 p-4 space-y-3">
              <div className="flex items-center gap-2 text-xs font-bold text-slate-800">
                <Clock className="h-4 w-4 text-amber-600" />
                <span>پایش تازگی و چرخه بروزرسانی گزارش</span>
              </div>
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
                <select
                  value={freshnessIntervalDraft}
                  onChange={(e) => setFreshnessIntervalDraft(e.target.value)}
                  className="flex-1 rounded-xl border border-slate-300 bg-white px-3 py-2 text-xs text-slate-700 focus:border-amber-500 focus:outline-hidden"
                >
                  <option value="">دوره پیش‌فرض سراسری سامانه</option>
                  <option value="7">هر ۷ روز (هفتگی)</option>
                  <option value="14">هر ۱۴ روز (دو هفته‌ای)</option>
                  <option value="30">هر ۳۰ روز (ماهانه)</option>
                  <option value="90">هر ۹۰ روز (فصلی)</option>
                  <option value="0">معاف از هشدار قدیمی‌شدن</option>
                </select>
                <button
                  type="button"
                  disabled={isMarkingRefreshed}
                  onClick={async () => {
                    try {
                      setIsMarkingRefreshed(true)
                      setError(null)
                      const updated = await reportingApi.markReportRefreshed(report.code)
                      await refreshAlerts(true)
                      if (onSaved) onSaved(updated)
                      setSuccess('گزارش به عنوان بروزرسانی‌شده تایید شد.')
                    } catch (err: any) {
                      setError(err?.response?.data?.error || 'خطا در تایید بروزرسانی گزارش')
                    } finally {
                      setIsMarkingRefreshed(false)
                    }
                  }}
                  className="inline-flex items-center justify-center gap-1.5 rounded-xl bg-emerald-50 text-emerald-700 border border-emerald-200 hover:bg-emerald-100 px-3 py-2 text-xs font-bold cursor-pointer disabled:opacity-50"
                >
                  <CheckCircle2 className="h-3.5 w-3.5" />
                  <span>تایید بروزرسانی اکنون</span>
                </button>
              </div>
            </div>
          )}
        </div>

        <div className="flex items-center justify-between border-t border-slate-100 bg-slate-50 px-5 py-3.5">
          <button
            type="button"
            onClick={onClose}
            className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-100 cursor-pointer"
          >
            انصراف
          </button>
          <button
            type="button"
            onClick={handleSave}
            disabled={isSaving}
            className="inline-flex items-center gap-1.5 rounded-xl bg-amber-600 px-5 py-2 text-xs font-bold text-white hover:bg-amber-700 disabled:opacity-50 cursor-pointer shadow-xs"
          >
            {isSaving ? (
              <>
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                <span>در حال ذخیره...</span>
              </>
            ) : (
              <>
                <Save className="h-3.5 w-3.5" />
                <span>ذخیره تنظیمات نمایش</span>
              </>
            )}
          </button>
        </div>
      </div>
    </div>
  )
}
