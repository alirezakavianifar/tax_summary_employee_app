'use client'

import React, { useEffect, useState } from 'react'
import { X, BellRing, Save, Loader2, AlertCircle, CheckCircle2 } from 'lucide-react'
import { useBranding } from '@/contexts/BrandingContext'
import { useReportAlerts } from '@/contexts/ReportAlertsContext'
import type { ReportFreshnessPolicy } from '@/types/systemSettings'

interface ReportFreshnessPolicyModalProps {
  isOpen: boolean
  onClose: () => void
  onSaved?: () => void
}

export function ReportFreshnessPolicyModal({
  isOpen,
  onClose,
  onSaved,
}: ReportFreshnessPolicyModalProps) {
  const { reportFreshnessPolicy, updateReportFreshnessPolicy } = useBranding()
  const { refreshAlerts } = useReportAlerts()

  const [draft, setDraft] = useState<ReportFreshnessPolicy>(reportFreshnessPolicy)
  const [isSaving, setIsSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  useEffect(() => {
    if (isOpen) {
      setDraft({ ...reportFreshnessPolicy })
      setError(null)
      setSuccess(null)
    }
  }, [isOpen, reportFreshnessPolicy])

  if (!isOpen) return null

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault()
    try {
      setIsSaving(true)
      setError(null)
      setSuccess(null)
      await updateReportFreshnessPolicy(draft)
      await refreshAlerts(true)
      setSuccess('تنظیمات آستانه هشدار و پایش تازگی گزارش‌ها با موفقیت ذخیره شد.')
      if (onSaved) onSaved()
      setTimeout(() => {
        onClose()
      }, 900)
    } catch (err: any) {
      setError(err?.message || 'خطا در ذخیره تنظیمات پایش تازگی گزارش‌ها')
    } finally {
      setIsSaving(false)
    }
  }

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 p-4 backdrop-blur-xs animate-in fade-in duration-150"
      dir="rtl"
    >
      <div className="w-full max-w-lg rounded-2xl bg-white shadow-2xl ring-1 ring-slate-200 overflow-hidden">
        <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-amber-50 text-amber-700 border border-amber-200">
              <BellRing className="h-4 w-4" />
            </div>
            <div>
              <h3 className="text-sm font-black text-slate-800">
                تنظیمات پایش تازگی و هشدارهای بروزرسانی گزارش‌ها
              </h3>
              <p className="text-[11px] text-slate-500 mt-0.5">
                مقادیر پیش‌فرض برای هشدار قدیمی‌شدن و انقضای گزارش‌ها (۰ = غیرفعال برای آن نوع)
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

        <form onSubmit={handleSave} className="p-5 space-y-4">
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

          <label className="flex items-center justify-between rounded-xl border border-slate-200 bg-slate-50/70 p-3.5 cursor-pointer">
            <div>
              <span className="block text-xs font-bold text-slate-800">
                فعال‌سازی پایش دوره‌ای قدیمی‌شدن گزارش‌ها
              </span>
              <span className="block text-[11px] text-slate-500 mt-0.5">
                در صورت غیرفعال بودن، تنها هشدار انقضای مهلت اعتبار (TTL) نمایش داده می‌شود.
              </span>
            </div>
            <input
              type="checkbox"
              checked={draft.enabled}
              onChange={(e) => setDraft((prev) => ({ ...prev, enabled: e.target.checked }))}
              className="h-4 w-4 rounded border-slate-300 text-amber-600 focus:ring-amber-500"
            />
          </label>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 text-xs">
            <div>
              <label className="block font-bold text-slate-700 mb-1">
                گزارش‌های اکسل (روز)
              </label>
              <input
                type="number"
                min={0}
                max={3650}
                value={draft.excelDefaultIntervalDays}
                onChange={(e) =>
                  setDraft((prev) => ({
                    ...prev,
                    excelDefaultIntervalDays: Math.max(0, Number(e.target.value) || 0),
                  }))
                }
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs font-mono text-slate-800 focus:border-amber-500 focus:outline-hidden"
              />
            </div>

            <div>
              <label className="block font-bold text-slate-700 mb-1">
                گزارش‌های SQL Server (روز)
              </label>
              <input
                type="number"
                min={0}
                max={3650}
                value={draft.sqlServerDefaultIntervalDays}
                onChange={(e) =>
                  setDraft((prev) => ({
                    ...prev,
                    sqlServerDefaultIntervalDays: Math.max(0, Number(e.target.value) || 0),
                  }))
                }
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs font-mono text-slate-800 focus:border-amber-500 focus:outline-hidden"
              />
            </div>

            <div>
              <label className="block font-bold text-slate-700 mb-1">
                گزارش‌های سیستمی (روز)
              </label>
              <input
                type="number"
                min={0}
                max={3650}
                value={draft.systemDefaultIntervalDays}
                onChange={(e) =>
                  setDraft((prev) => ({
                    ...prev,
                    systemDefaultIntervalDays: Math.max(0, Number(e.target.value) || 0),
                  }))
                }
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs font-mono text-slate-800 focus:border-amber-500 focus:outline-hidden"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
            <div>
              <label className="block font-bold text-slate-700 mb-1">
                هشدار پیش‌هنگام موعد بروزرسانی (روز قبل)
              </label>
              <input
                type="number"
                min={0}
                max={90}
                value={draft.warningLeadDays}
                onChange={(e) =>
                  setDraft((prev) => ({
                    ...prev,
                    warningLeadDays: Math.max(0, Number(e.target.value) || 0),
                  }))
                }
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs font-mono text-slate-800 focus:border-amber-500 focus:outline-hidden"
              />
            </div>

            <div>
              <label className="block font-bold text-slate-700 mb-1">
                هشدار پیش‌هنگام انقضای اعتبار TTL (روز قبل)
              </label>
              <input
                type="number"
                min={0}
                max={90}
                value={draft.ttlWarningLeadDays}
                onChange={(e) =>
                  setDraft((prev) => ({
                    ...prev,
                    ttlWarningLeadDays: Math.max(0, Number(e.target.value) || 0),
                  }))
                }
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs font-mono text-slate-800 focus:border-amber-500 focus:outline-hidden"
              />
            </div>
          </div>

          <div className="flex items-center justify-between pt-2 border-t border-slate-100">
            <button
              type="button"
              onClick={onClose}
              disabled={isSaving}
              className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-50 cursor-pointer"
            >
              انصراف
            </button>
            <button
              type="submit"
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
                  <span>ذخیره تنظیمات</span>
                </>
              )}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
