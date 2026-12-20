'use client'

import React from 'react'
import { Sparkles, AlertCircle, Archive } from 'lucide-react'

interface PayrollFreshnessBadgeProps {
  isNewest?: boolean
  isRecent?: boolean
  isActionRequired?: boolean
  isFinalized?: boolean
  pendingActionCount?: number
  actionLabel?: string
}

export function formatRelativeAgeFa(dateIso?: string | null): string {
  if (!dateIso) return ''
  const date = new Date(dateIso)
  const now = new Date()
  const diffMs = now.getTime() - date.getTime()
  const diffDays = Math.floor(diffMs / (1000 * 60 * 60 * 24))
  if (diffDays <= 0) return 'ثبت‌شده امروز'
  if (diffDays === 1) return 'دیروز'
  if (diffDays < 7) return `${diffDays.toLocaleString('fa-IR')} روز پیش`
  if (diffDays < 30) {
    const weeks = Math.floor(diffDays / 7)
    return `${weeks.toLocaleString('fa-IR')} هفته پیش`
  }
  return date.toLocaleDateString('fa-IR')
}

export function PayrollFreshnessBadges({
  isNewest,
  isRecent,
  isActionRequired,
  isFinalized,
  pendingActionCount,
  actionLabel,
}: PayrollFreshnessBadgeProps) {
  if (isFinalized) {
    return (
      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-medium bg-gray-100 text-gray-500 border border-gray-200">
        <Archive className="w-3 h-3" />
        دوره قبلی / آرشیو
      </span>
    )
  }

  return (
    <div className="inline-flex items-center gap-1.5 flex-wrap">
      {isNewest && (
        <span className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-[11px] font-black bg-blue-600 text-white shadow-xs">
          <span className="relative flex h-2 w-2">
            <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-white opacity-75" />
            <span className="relative inline-flex rounded-full h-2 w-2 bg-white" />
          </span>
          جدیدترین لیست
        </span>
      )}

      {!isNewest && isRecent && (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-sky-100 text-sky-800 border border-sky-300">
          <Sparkles className="w-3 h-3" />
          جدید
        </span>
      )}

      {isActionRequired && (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-amber-100 text-amber-900 border border-amber-300">
          <AlertCircle className="w-3 h-3" />
          {actionLabel || 'نیازمند تکمیل / بررسی'}
        </span>
      )}

      {typeof pendingActionCount === 'number' && pendingActionCount > 0 && !isActionRequired && (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-amber-100 text-amber-900 border border-amber-300">
          <AlertCircle className="w-3 h-3" />
          {pendingActionCount.toLocaleString('fa-IR')} مورد نیازمند اقدام
        </span>
      )}
    </div>
  )
}
