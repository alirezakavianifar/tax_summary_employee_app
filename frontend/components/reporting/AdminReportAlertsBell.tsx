'use client'

import React, { useState, useRef, useEffect } from 'react'
import Link from 'next/link'
import {
  Bell,
  CheckCircle2,
  Clock,
  RefreshCw,
  UploadCloud,
  Settings,
  Database,
  FileSpreadsheet,
  Layers,
  AlarmClockOff,
  EyeOff,
  ExternalLink,
  AlertTriangle,
  Loader2,
} from 'lucide-react'
import { useAuth } from '@/contexts/AuthContext'
import { useReportAlerts } from '@/contexts/ReportAlertsContext'
import { formatIsoToJalali, toPersianDigits } from '@/lib/jalali'
import { ExcelDatasetUpdateModal } from './ExcelDatasetUpdateModal'
import { ReportFreshnessPolicyModal } from './ReportFreshnessPolicyModal'
import type { AdminReportFreshnessAlertItem, ReportFreshnessLevel } from '@/types/reporting'

function getLevelBadge(level: ReportFreshnessLevel) {
  switch (level) {
    case 'critical':
      return {
        label: 'فوری',
        className: 'bg-rose-100 text-rose-800 border-rose-300',
      }
    case 'stale':
      return {
        label: 'نیازمند بروزرسانی',
        className: 'bg-amber-100 text-amber-800 border-amber-300',
      }
    case 'expiring_soon':
      return {
        label: 'در آستانه انقضا',
        className: 'bg-orange-100 text-orange-800 border-orange-300',
      }
    default:
      return {
        label: 'نزدیک موعد',
        className: 'bg-sky-100 text-sky-800 border-sky-300',
      }
  }
}

export function AdminReportAlertsBell() {
  const { user, isAuthenticated } = useAuth()
  const isAdmin = isAuthenticated && user?.role === 'Admin'

  const {
    summary,
    isLoading,
    busyCode,
    refreshAlerts,
    markRefreshed,
    snoozeReport,
    exemptReport,
    syncSqlSchema,
  } = useReportAlerts()

  const [isOpen, setIsOpen] = useState(false)
  const [actionFeedback, setActionFeedback] = useState<string | null>(null)
  const [excelUpdateTarget, setExcelUpdateTarget] = useState<AdminReportFreshnessAlertItem | null>(null)
  const [isPolicyModalOpen, setIsPolicyModalOpen] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!isOpen) return
    const handleClickOutside = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setIsOpen(false)
      }
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setIsOpen(false)
      }
    }
    document.addEventListener('mousedown', handleClickOutside)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handleClickOutside)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [isOpen])

  if (!isAdmin) return null

  const count = summary?.actionRequiredCount ?? 0
  const hasUrgent = (summary?.criticalCount ?? 0) > 0 || (summary?.staleCount ?? 0) > 0

  const handleQuickAction = async (fn: () => Promise<void>, message: string) => {
    try {
      setActionFeedback(null)
      await fn()
      setActionFeedback(message)
      setTimeout(() => setActionFeedback(null), 2500)
    } catch {
      setActionFeedback('خطا در انجام عملیات؛ لطفاً مجدداً تلاش کنید.')
    }
  }

  return (
    <>
      <div className="relative" ref={containerRef} dir="rtl">
        <button
          type="button"
          onClick={() => {
            const next = !isOpen
            setIsOpen(next)
            if (next) {
              refreshAlerts(true)
            }
          }}
          title="هشدارهای بروزرسانی و اعتبار گزارش‌ها"
          aria-label="هشدارهای بروزرسانی و اعتبار گزارش‌ها"
          aria-expanded={isOpen}
          className={`relative p-2 rounded-xl border transition-colors cursor-pointer ${
            count > 0
              ? hasUrgent
                ? 'border-rose-200 bg-rose-50/80 text-rose-700 hover:bg-rose-100'
                : 'border-amber-200 bg-amber-50/80 text-amber-700 hover:bg-amber-100'
              : 'border-gray-200 bg-white text-gray-600 hover:bg-gray-50 hover:text-gray-900'
          }`}
        >
          <Bell className="w-4 h-4" />
          {count > 0 && (
            <span
              className={`absolute -top-1.5 -right-1.5 min-w-[18px] h-[18px] px-1 rounded-full text-[10px] font-black text-white flex items-center justify-center shadow-xs ${
                hasUrgent ? 'bg-rose-600' : 'bg-amber-600'
              }`}
            >
              {toPersianDigits(count > 99 ? '99+' : count)}
            </span>
          )}
        </button>

        {isOpen && (
          <div className="absolute left-0 mt-2 w-[390px] max-w-[92vw] bg-white rounded-2xl shadow-2xl border border-slate-200 z-50 overflow-hidden animate-in fade-in slide-in-from-top-2 duration-150">
            {/* Header */}
            <div className="px-4 py-3 border-b border-slate-100 bg-slate-50/80 flex items-center justify-between gap-2">
              <div className="flex items-center gap-2 min-w-0">
                <AlertTriangle className={`w-4 h-4 shrink-0 ${count > 0 ? 'text-amber-600' : 'text-emerald-600'}`} />
                <div className="min-w-0">
                  <h4 className="text-xs font-black text-slate-800 truncate">
                    پایش سلامت و تازگی گزارش‌ها
                  </h4>
                  <p className="text-[10px] text-slate-500">
                    {count > 0
                      ? `${toPersianDigits(count)} گزارش نیازمند بررسی یا بروزرسانی`
                      : 'تمامی گزارش‌های فعال بروز و معتبر هستند'}
                  </p>
                </div>
              </div>

              <div className="flex items-center gap-1 shrink-0">
                <button
                  type="button"
                  onClick={() => refreshAlerts(true)}
                  disabled={isLoading}
                  title="بررسی مجدد"
                  className="p-1.5 rounded-lg text-slate-500 hover:text-slate-800 hover:bg-slate-200/70 transition-colors cursor-pointer"
                >
                  <RefreshCw className={`w-3.5 h-3.5 ${isLoading ? 'animate-spin' : ''}`} />
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setIsOpen(false)
                    setIsPolicyModalOpen(true)
                  }}
                  title="تنظیمات آستانه هشدار"
                  className="p-1.5 rounded-lg text-slate-500 hover:text-amber-700 hover:bg-amber-100/70 transition-colors cursor-pointer"
                >
                  <Settings className="w-3.5 h-3.5" />
                </button>
              </div>
            </div>

            {actionFeedback && (
              <div className="px-4 py-2 bg-emerald-50 border-b border-emerald-100 text-[11px] font-bold text-emerald-700">
                {actionFeedback}
              </div>
            )}

            {/* Alerts List */}
            <div className="max-h-96 overflow-y-auto divide-y divide-slate-100">
              {isLoading && !summary ? (
                <div className="py-10 flex items-center justify-center gap-2 text-xs text-slate-400">
                  <Loader2 className="w-4 h-4 animate-spin text-amber-600" />
                  <span>در حال پایش گزارش‌ها...</span>
                </div>
              ) : count === 0 ? (
                <div className="py-10 px-4 text-center space-y-2">
                  <CheckCircle2 className="w-8 h-8 text-emerald-500 mx-auto" />
                  <p className="text-xs font-bold text-slate-700">
                    هیچ گزارش قدیمی یا در آستانه انقضایی یافت نشد.
                  </p>
                  <p className="text-[11px] text-slate-400">
                    از بخش تنظیمات می‌توانید آستانه هشدار روزانه هر نوع گزارش را تغییر دهید.
                  </p>
                </div>
              ) : (
                summary?.alerts.map((item) => {
                  const badge = getLevelBadge(item.freshness.level)
                  const isBusy = busyCode === item.code
                  const SourceIcon =
                    item.sourceKind === 'SqlServer'
                      ? Database
                      : item.sourceKind === 'Excel'
                        ? FileSpreadsheet
                        : Layers

                  return (
                    <div key={item.code} className="p-3.5 hover:bg-slate-50/70 transition-colors space-y-2">
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center gap-1.5 mb-1">
                            <SourceIcon className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                            <span className="text-xs font-extrabold text-slate-800 truncate">
                              {item.title}
                            </span>
                          </div>
                          <div className="flex flex-wrap items-center gap-1.5 text-[10px] text-slate-500">
                            <span className={`px-1.5 py-0.5 rounded-md border font-bold ${badge.className}`}>
                              {badge.label}
                            </span>
                            <span className="flex items-center gap-1">
                              <Clock className="w-3 h-3 text-slate-400" />
                              آخرین بروزرسانی: {formatIsoToJalali(item.freshness.effectiveReferenceDate, true)}
                            </span>
                          </div>
                          {item.freshness.reasons[0] && (
                            <p className="text-[11px] text-slate-600 mt-1.5 leading-snug">
                              {toPersianDigits(item.freshness.reasons[0])}
                            </p>
                          )}
                        </div>
                      </div>

                      {/* Quick Action Buttons */}
                      <div className="flex flex-wrap items-center gap-1.5 pt-1">
                        {item.sourceKind === 'Excel' && (
                          <button
                            type="button"
                            disabled={isBusy}
                            onClick={() => {
                              setIsOpen(false)
                              setExcelUpdateTarget(item)
                            }}
                            className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[10px] font-bold bg-emerald-50 text-emerald-700 border border-emerald-200 hover:bg-emerald-100 disabled:opacity-50 cursor-pointer"
                          >
                            <UploadCloud className="w-3 h-3" />
                            <span>جایگزینی/افزودن اکسل</span>
                          </button>
                        )}

                        {item.sourceKind === 'SqlServer' && (
                          <button
                            type="button"
                            disabled={isBusy}
                            onClick={() =>
                              handleQuickAction(
                                () => syncSqlSchema(item.code),
                                `ستون‌های «${item.title}» با SQL Server همگام‌سازی شد.`
                              )
                            }
                            className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[10px] font-bold bg-blue-50 text-blue-700 border border-blue-200 hover:bg-blue-100 disabled:opacity-50 cursor-pointer"
                          >
                            <RefreshCw className={`w-3 h-3 ${isBusy ? 'animate-spin' : ''}`} />
                            <span>همگام‌سازی</span>
                          </button>
                        )}

                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() =>
                            handleQuickAction(
                              () => markRefreshed(item.code),
                              `گزارش «${item.title}» به عنوان بروزرسانی‌شده تایید شد.`
                            )
                          }
                          className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[10px] font-bold bg-slate-100 text-slate-700 border border-slate-200 hover:bg-emerald-50 hover:text-emerald-700 hover:border-emerald-200 disabled:opacity-50 cursor-pointer"
                        >
                          <CheckCircle2 className="w-3 h-3" />
                          <span>تایید بروزرسانی</span>
                        </button>

                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() =>
                            handleQuickAction(
                              () => snoozeReport(item.code, 7),
                              `یادآوری گزارش «${item.title}» به ۷ روز بعد موکول شد.`
                            )
                          }
                          className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[10px] font-bold bg-slate-50 text-slate-600 border border-slate-200 hover:bg-amber-50 hover:text-amber-700 disabled:opacity-50 cursor-pointer"
                        >
                          <AlarmClockOff className="w-3 h-3" />
                          <span>۷ روز تعویق</span>
                        </button>

                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() =>
                            handleQuickAction(
                              () => exemptReport(item.code),
                              `گزارش «${item.title}» از هشدار قدیمی‌شدن معاف شد.`
                            )
                          }
                          className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[10px] font-bold bg-slate-50 text-slate-500 border border-slate-200 hover:bg-slate-100 disabled:opacity-50 cursor-pointer"
                        >
                          <EyeOff className="w-3 h-3" />
                          <span>معاف</span>
                        </button>
                      </div>
                    </div>
                  )
                })
              )}
            </div>

            {/* Footer */}
            <div className="px-4 py-2.5 border-t border-slate-100 bg-slate-50 flex items-center justify-between gap-2">
              <Link
                href="/reporting/standard?filter=needs-update"
                onClick={() => setIsOpen(false)}
                className="inline-flex items-center gap-1.5 text-[11px] font-bold text-amber-700 hover:text-amber-800"
              >
                <span>مدیریت کامل در کاتالوگ گزارش‌ها</span>
                <ExternalLink className="w-3 h-3" />
              </Link>
              {summary && summary.snoozedCount > 0 && (
                <span className="text-[10px] text-slate-400">
                  {toPersianDigits(summary.snoozedCount)} مورد در تعویق
                </span>
              )}
            </div>
          </div>
        )}
      </div>

      <ExcelDatasetUpdateModal
        isOpen={!!excelUpdateTarget}
        reportCode={excelUpdateTarget?.code || null}
        reportTitle={excelUpdateTarget?.title}
        onClose={() => setExcelUpdateTarget(null)}
        onUpdated={() => {
          refreshAlerts(true)
        }}
      />

      <ReportFreshnessPolicyModal
        isOpen={isPolicyModalOpen}
        onClose={() => setIsPolicyModalOpen(false)}
      />
    </>
  )
}
