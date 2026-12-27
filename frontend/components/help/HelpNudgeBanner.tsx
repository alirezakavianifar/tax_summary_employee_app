'use client'

import React from 'react'
import { Play, X, Sparkles } from 'lucide-react'
import { useHelp } from '@/contexts/HelpContext'

interface HelpNudgeBannerProps {
  moduleKey: string
  tourId: string
  title?: string
  description?: string
  className?: string
}

/**
 * Non-intrusive dismissible banner offering a quick interactive tour
 * on an employee's first visit to a major module.
 */
export default function HelpNudgeBanner({
  moduleKey,
  tourId,
  title = 'نیاز به آشنایی سریع با این بخش دارید؟',
  description = 'با یک تور تعاملی ۲ دقیقه‌ای، مراحل اصلی کار را مستقیماً روی همین صفحه یاد بگیرید.',
  className = '',
}: HelpNudgeBannerProps) {
  const { isNudgeDismissed, dismissNudge, isTourCompleted, startTour } = useHelp()

  if (isNudgeDismissed(moduleKey) || isTourCompleted(tourId)) {
    return null
  }

  return (
    <div
      dir="rtl"
      className={`no-print print:hidden flex flex-col sm:flex-row sm:items-center justify-between gap-3 p-3.5 rounded-2xl border border-primary-200/80 bg-gradient-to-l from-primary-50 via-indigo-50/50 to-white shadow-xs ${className}`}
    >
      <div className="flex items-start sm:items-center gap-3 min-w-0">
        <div className="w-9 h-9 rounded-xl bg-primary-100 text-primary-700 flex items-center justify-center flex-shrink-0">
          <Sparkles className="w-4 h-4" />
        </div>
        <div className="min-w-0">
          <div className="text-xs font-black text-gray-900">{title}</div>
          <p className="text-[11px] text-gray-600 mt-0.5 leading-relaxed">{description}</p>
        </div>
      </div>

      <div className="flex items-center gap-2 flex-shrink-0">
        <button
          type="button"
          onClick={() => startTour(tourId)}
          className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-primary-600 hover:bg-primary-700 text-white text-xs font-bold shadow-xs transition-colors"
        >
          <Play className="w-3.5 h-3.5" />
          شروع تور تعاملی
        </button>
        <button
          type="button"
          onClick={() => dismissNudge(moduleKey)}
          aria-label="بستن پیشنهاد آموزش"
          className="p-1.5 rounded-lg text-gray-400 hover:text-gray-700 hover:bg-white/80 transition-colors"
        >
          <X className="w-4 h-4" />
        </button>
      </div>
    </div>
  )
}
