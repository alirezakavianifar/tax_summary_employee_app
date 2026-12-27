'use client'

import React, { useEffect, useMemo, useState } from 'react'
import Link from 'next/link'
import { usePathname } from 'next/navigation'
import {
  X,
  HelpCircle,
  Play,
  AlertTriangle,
  Lightbulb,
  Search,
  BookOpen,
  CheckCircle2,
  ArrowLeft,
} from 'lucide-react'
import { useHelp } from '@/contexts/HelpContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import {
  HELP_GUIDES,
  HELP_FAQS,
  getGuideForPathname,
  getTourById,
  normalizePersianSearch,
} from '@/lib/help/helpRegistry'

export default function ContextualHelpDrawer() {
  const { isDrawerOpen, activeArticleId, closeDrawer, startTour, isTourCompleted } = useHelp()
  const { isModuleVisible } = useMenuSettings()
  const pathname = usePathname()
  const [searchQuery, setSearchQuery] = useState('')

  useEffect(() => {
    if (!isDrawerOpen) {
      setSearchQuery('')
      return
    }
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        closeDrawer()
      }
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [isDrawerOpen, closeDrawer])

  const activeGuide = useMemo(() => {
    if (activeArticleId) {
      const explicit = HELP_GUIDES.find((g) => g.id === activeArticleId)
      if (explicit) return explicit
    }
    return getGuideForPathname(pathname) ?? HELP_GUIDES[0]
  }, [activeArticleId, pathname])

  const relatedTour = useMemo(
    () => (activeGuide?.relatedTourId ? getTourById(activeGuide.relatedTourId) : undefined),
    [activeGuide]
  )

  const filteredFaqs = useMemo(() => {
    const q = normalizePersianSearch(searchQuery)
    if (!q) return []
    return HELP_FAQS.filter((faq) => {
      const haystack = normalizePersianSearch(
        `${faq.question} ${faq.answer} ${faq.categoryLabel} ${faq.keywords.join(' ')}`
      )
      return haystack.includes(q)
    })
  }, [searchQuery])

  const accessibleGuides = useMemo(
    () =>
      HELP_GUIDES.filter((g) => g.moduleKey === 'nav_home' || isModuleVisible(g.moduleKey)),
    [isModuleVisible]
  )

  const filteredGuides = useMemo(() => {
    const q = normalizePersianSearch(searchQuery)
    if (!q) return []
    return accessibleGuides.filter((g) =>
      normalizePersianSearch(`${g.title} ${g.summary}`).includes(q)
    )
  }, [accessibleGuides, searchQuery])

  if (!isDrawerOpen) return null

  return (
    <div
      className="fixed inset-0 z-[90] no-print print:hidden"
      role="dialog"
      aria-modal="true"
      aria-label="راهنمای تعاملی صفحه"
    >
      {/* Backdrop */}
      <div
        className="fixed inset-0 bg-slate-900/35 backdrop-blur-[1px] transition-opacity"
        onClick={closeDrawer}
      />

      {/* Drawer anchored to end side (left in RTL) */}
      <aside
        dir="rtl"
        className="fixed inset-y-0 left-0 w-full max-w-md bg-white shadow-2xl border-r border-gray-200 flex flex-col z-10 animate-in slide-in-from-left duration-200"
      >
        {/* Header */}
        <div className="px-5 py-4 border-b border-gray-100 flex items-center justify-between gap-3 bg-gradient-to-l from-primary-50/80 to-white">
          <div className="flex items-center gap-2.5 min-w-0">
            <div className="w-9 h-9 rounded-xl bg-primary-600 text-white flex items-center justify-center shadow-sm flex-shrink-0">
              <HelpCircle className="w-5 h-5" />
            </div>
            <div className="min-w-0">
              <h2 className="text-sm font-black text-gray-900 truncate">راهنمای هوشمند سامانه</h2>
              <p className="text-[11px] text-gray-500">
                متناسب با صفحه فعلی • کلید میانبر F1
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={closeDrawer}
            aria-label="بستن راهنما"
            className="p-2 rounded-xl text-gray-500 hover:text-gray-900 hover:bg-gray-100 transition-colors"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Quick Search */}
        <div className="px-5 py-3 border-b border-gray-100 bg-gray-50/60">
          <div className="relative">
            <Search className="w-4 h-4 text-gray-400 absolute right-3 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="جستجو در راهنما و سوالات متداول..."
              className="w-full pr-9 pl-3 py-2 text-xs bg-white border border-gray-200 rounded-xl focus:outline-none focus:ring-2 focus:ring-primary-500/20 focus:border-primary-500"
            />
          </div>
        </div>

        {/* Scrollable Content */}
        <div className="flex-1 overflow-y-auto p-5 space-y-5">
          {searchQuery.trim() ? (
            <div className="space-y-4">
              {filteredGuides.length > 0 && (
                <div>
                  <h3 className="text-xs font-black text-gray-800 mb-2">راهنماهای مرتبط</h3>
                  <div className="space-y-2">
                    {filteredGuides.map((g) => (
                      <div
                        key={g.id}
                        className="p-3 rounded-xl border border-gray-200 bg-white hover:border-primary-300 transition-colors"
                      >
                        <div className="text-xs font-bold text-gray-900">{g.title}</div>
                        <p className="text-[11px] text-gray-500 mt-1">{g.summary}</p>
                        {g.relatedTourId && (
                          <button
                            type="button"
                            onClick={() => startTour(g.relatedTourId!)}
                            className="mt-2 inline-flex items-center gap-1 text-[11px] font-bold text-primary-600 hover:text-primary-700"
                          >
                            <Play className="w-3 h-3" />
                            شروع تور تعاملی
                          </button>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {filteredFaqs.length > 0 && (
                <div>
                  <h3 className="text-xs font-black text-gray-800 mb-2">سوالات متداول</h3>
                  <div className="space-y-2">
                    {filteredFaqs.map((faq) => (
                      <div key={faq.id} className="p-3 rounded-xl bg-gray-50 border border-gray-200/80">
                        <span className="text-[10px] font-bold text-primary-600 block mb-1">
                          {faq.categoryLabel}
                        </span>
                        <div className="text-xs font-bold text-gray-900 mb-1">{faq.question}</div>
                        <p className="text-[11px] text-gray-600 leading-relaxed">{faq.answer}</p>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {filteredGuides.length === 0 && filteredFaqs.length === 0 && (
                <div className="text-center py-8 text-xs text-gray-400">
                  نتیجه‌ای برای «{searchQuery}» یافت نشد.
                </div>
              )}
            </div>
          ) : (
            activeGuide && (
              <>
                {/* Active Guide Header */}
                <div className="p-4 rounded-2xl bg-gradient-to-l from-primary-600 to-indigo-600 text-white shadow-sm">
                  <span className="inline-block text-[10px] font-bold px-2 py-0.5 rounded-full bg-white/20 mb-2">
                    راهنمای صفحه فعال
                  </span>
                  <h3 className="text-sm font-black leading-snug">{activeGuide.title}</h3>
                  <p className="text-xs text-white/90 mt-1.5 leading-relaxed">
                    {activeGuide.summary}
                  </p>

                  {relatedTour && (
                    <button
                      type="button"
                      onClick={() => startTour(relatedTour.id)}
                      className="mt-3.5 w-full inline-flex items-center justify-center gap-2 px-3 py-2 rounded-xl bg-white text-primary-700 hover:bg-primary-50 text-xs font-black shadow-sm transition-colors"
                    >
                      {isTourCompleted(relatedTour.id) ? (
                        <CheckCircle2 className="w-4 h-4 text-emerald-600" />
                      ) : (
                        <Play className="w-4 h-4" />
                      )}
                      <span>
                        {isTourCompleted(relatedTour.id)
                          ? 'مرور دوباره تور تعاملی'
                          : 'شروع تور تعاملی این بخش'}
                      </span>
                    </button>
                  )}
                </div>

                {/* Step-by-step Instructions */}
                <div>
                  <h4 className="text-xs font-black text-gray-800 mb-2.5 flex items-center gap-1.5">
                    <BookOpen className="w-4 h-4 text-primary-600" />
                    مراحل انجام کار
                  </h4>
                  <ol className="space-y-2.5">
                    {activeGuide.steps.map((s, idx) => (
                      <li
                        key={idx}
                        className="flex items-start gap-2.5 p-3 rounded-xl bg-gray-50 border border-gray-100"
                      >
                        <span className="w-6 h-6 rounded-full bg-primary-100 text-primary-700 text-xs font-black flex items-center justify-center flex-shrink-0">
                          {idx + 1}
                        </span>
                        <div className="min-w-0">
                          <div className="text-xs font-bold text-gray-900">{s.title}</div>
                          <p className="text-[11px] text-gray-600 mt-0.5 leading-relaxed">
                            {s.description}
                          </p>
                        </div>
                      </li>
                    ))}
                  </ol>
                </div>

                {/* Tips */}
                {activeGuide.tips.length > 0 && (
                  <div className="p-3.5 rounded-xl bg-amber-50 border border-amber-200/80 space-y-1.5">
                    <div className="flex items-center gap-1.5 text-xs font-black text-amber-900">
                      <Lightbulb className="w-4 h-4 text-amber-600" />
                      نکات کاربردی
                    </div>
                    <ul className="space-y-1 text-[11px] text-amber-900/90 list-disc list-inside leading-relaxed">
                      {activeGuide.tips.map((tip, idx) => (
                        <li key={idx}>{tip}</li>
                      ))}
                    </ul>
                  </div>
                )}

                {/* Common Mistakes */}
                {activeGuide.commonMistakes.length > 0 && (
                  <div className="p-3.5 rounded-xl bg-rose-50 border border-rose-200/80 space-y-1.5">
                    <div className="flex items-center gap-1.5 text-xs font-black text-rose-900">
                      <AlertTriangle className="w-4 h-4 text-rose-600" />
                      خطاهای رایج که باید مراقب باشید
                    </div>
                    <ul className="space-y-1 text-[11px] text-rose-900/90 list-disc list-inside leading-relaxed">
                      {activeGuide.commonMistakes.map((item, idx) => (
                        <li key={idx}>{item}</li>
                      ))}
                    </ul>
                  </div>
                )}
              </>
            )
          )}
        </div>

        {/* Footer */}
        <div className="px-5 py-3.5 border-t border-gray-100 bg-gray-50 flex items-center justify-between gap-2">
          <Link
            href="/help"
            onClick={closeDrawer}
            className="inline-flex items-center gap-1.5 text-xs font-bold text-primary-700 hover:text-primary-800"
          >
            مشاهده مرکز کامل راهنما
            <ArrowLeft className="w-3.5 h-3.5" />
          </Link>
          <span className="text-[10px] text-gray-400">Esc برای بستن</span>
        </div>
      </aside>
    </div>
  )
}
