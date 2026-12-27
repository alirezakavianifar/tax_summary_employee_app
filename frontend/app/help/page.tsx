'use client'

import React, { useMemo, useState } from 'react'
import Link from 'next/link'
import {
  HelpCircle,
  Search,
  Play,
  CheckCircle2,
  Circle,
  RotateCcw,
  Printer,
  Clock,
  ChevronDown,
  BookOpen,
  Compass,
  Keyboard,
  ArrowLeft,
} from 'lucide-react'
import ProtectedRoute from '@/components/ProtectedRoute'
import { useAuth } from '@/contexts/AuthContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { useHelp } from '@/contexts/HelpContext'
import { getRolePersianName } from '@/types/auth'
import {
  HELP_TOURS,
  HELP_FAQS,
  HELP_CHECKLIST_ITEMS,
  HELP_GUIDES,
  normalizePersianSearch,
} from '@/lib/help/helpRegistry'

function toPersianDigits(num: number): string {
  return String(num).replace(/\d/g, (d) => '۰۱۲۳۴۵۶۷۸۹'[Number(d)])
}

export default function HelpCenterPage() {
  const { user } = useAuth()
  const { isModuleVisible } = useMenuSettings()
  const {
    progress,
    startTour,
    isTourCompleted,
    toggleChecklistItem,
    resetProgress,
  } = useHelp()

  const [activeTab, setActiveTab] = useState<'overview' | 'tours' | 'faq'>('overview')
  const [searchQuery, setSearchQuery] = useState('')
  const [openFaqId, setOpenFaqId] = useState<string | null>(HELP_FAQS[0]?.id ?? null)

  const roleName = getRolePersianName(user?.role)

  const visibleTours = useMemo(
    () =>
      HELP_TOURS.filter(
        (tour) => tour.moduleKey === 'nav_home' || isModuleVisible(tour.moduleKey)
      ),
    [isModuleVisible]
  )

  const visibleChecklist = useMemo(
    () =>
      HELP_CHECKLIST_ITEMS.filter(
        (item) => item.moduleKey === 'nav_home' || isModuleVisible(item.moduleKey)
      ),
    [isModuleVisible]
  )

  const visibleGuides = useMemo(
    () =>
      HELP_GUIDES.filter(
        (guide) => guide.moduleKey === 'nav_home' || isModuleVisible(guide.moduleKey)
      ),
    [isModuleVisible]
  )

  const completedChecklistCount = useMemo(() => {
    return visibleChecklist.filter((item) => {
      if (progress.completedChecklistIds.includes(item.id)) return true
      if (item.tourId && isTourCompleted(item.tourId)) return true
      return false
    }).length
  }, [visibleChecklist, progress.completedChecklistIds, isTourCompleted])

  const checklistPercent =
    visibleChecklist.length > 0
      ? Math.round((completedChecklistCount / visibleChecklist.length) * 100)
      : 0

  const normalizedQuery = normalizePersianSearch(searchQuery)

  const filteredTours = useMemo(() => {
    if (!normalizedQuery) return visibleTours
    return visibleTours.filter((t) =>
      normalizePersianSearch(`${t.title} ${t.description} ${t.badgeText}`).includes(normalizedQuery)
    )
  }, [visibleTours, normalizedQuery])

  const filteredFaqs = useMemo(() => {
    if (!normalizedQuery) return HELP_FAQS
    return HELP_FAQS.filter((f) =>
      normalizePersianSearch(
        `${f.question} ${f.answer} ${f.categoryLabel} ${f.keywords.join(' ')}`
      ).includes(normalizedQuery)
    )
  }, [normalizedQuery])

  const handlePrintCheatSheet = () => {
    window.print()
  }

  return (
    <ProtectedRoute>
      <div className="min-h-screen bg-gray-50 py-6 px-4 sm:px-6 lg:px-8 print:bg-white print:p-0" dir="rtl">
        <div className="max-w-6xl mx-auto space-y-6">
          {/* Hero Header */}
          <div className="bg-gradient-to-l from-primary-700 via-primary-600 to-indigo-600 rounded-3xl p-6 sm:p-8 text-white shadow-lg no-print print:hidden">
            <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-6">
              <div className="space-y-2 max-w-2xl">
                <div className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full bg-white/15 text-xs font-bold">
                  <HelpCircle className="w-4 h-4" />
                  مرکز آموزش تعاملی کارکنان
                </div>
                <h1 className="text-2xl sm:text-3xl font-black leading-tight">
                  چگونه می‌توانیم کمکتان کنیم؟
                </h1>
                <p className="text-xs sm:text-sm text-white/90 leading-relaxed">
                  آموزش گام‌به‌گام و تعاملی تمامی بخش‌های مجاز برای نقش{' '}
                  <span className="font-black underline decoration-white/40 underline-offset-4">
                    {roleName || 'کاربر'}
                  </span>
                  . تورهای آموزشی مستقیماً روی صفحات واقعی سامانه اجرا می‌شوند.
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2.5 flex-shrink-0">
                <button
                  type="button"
                  onClick={() => startTour('tour-portal-intro')}
                  className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-white text-primary-700 hover:bg-primary-50 text-xs sm:text-sm font-black shadow-sm transition-colors"
                >
                  <Play className="w-4 h-4" />
                  شروع تور آشنایی با سامانه
                </button>
                <button
                  type="button"
                  onClick={handlePrintCheatSheet}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2.5 rounded-xl bg-white/15 hover:bg-white/25 text-white text-xs font-bold transition-colors"
                >
                  <Printer className="w-4 h-4" />
                  چاپ برگه راهنما (A4)
                </button>
              </div>
            </div>

            {/* Search Input */}
            <div className="mt-6 relative max-w-2xl">
              <Search className="w-5 h-5 text-gray-400 absolute right-4 top-1/2 -translate-y-1/2 pointer-events-none" />
              <input
                type="text"
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                placeholder="جستجو در تورها، ماژول‌ها، ماده ۲۴۲، اضافه کار، چاپ A4..."
                className="w-full pr-12 pl-4 py-3 rounded-2xl bg-white text-gray-900 placeholder:text-gray-400 text-xs sm:text-sm shadow-md focus:outline-none focus:ring-4 focus:ring-white/30"
              />
            </div>
          </div>

          {/* Printable Header (visible only when printing A4 cheat sheet) */}
          <div className="hidden print:block border-b-2 border-gray-800 pb-3 mb-4">
            <h1 className="text-xl font-black text-gray-900">
              برگه راهنمای سریع سامانه یکپارچه امور مالیاتی
            </h1>
            <p className="text-xs text-gray-600 mt-1">
              مختص نقش: {roleName || 'کارمند'} • میانبر باز کردن راهنمای صفحه فعال: کلید F1
            </p>
          </div>

          {/* Navigation Tabs */}
          <div className="flex flex-wrap items-center justify-between gap-3 no-print print:hidden">
            <div className="inline-flex p-1 bg-white rounded-2xl border border-gray-200 shadow-xs">
              {[
                { id: 'overview' as const, label: 'شروع سریع و چک‌لیست من', icon: Compass },
                { id: 'tours' as const, label: `تورهای تعاملی (${toPersianDigits(visibleTours.length)})`, icon: Play },
                { id: 'faq' as const, label: `سوالات متداول (${toPersianDigits(HELP_FAQS.length)})`, icon: BookOpen },
              ].map((tab) => {
                const Icon = tab.icon
                const active = activeTab === tab.id
                return (
                  <button
                    key={tab.id}
                    type="button"
                    onClick={() => setActiveTab(tab.id)}
                    className={`inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold transition-colors ${
                      active
                        ? 'bg-primary-600 text-white shadow-xs'
                        : 'text-gray-600 hover:text-gray-900 hover:bg-gray-50'
                    }`}
                  >
                    <Icon className="w-3.5 h-3.5" />
                    {tab.label}
                  </button>
                )
              })}
            </div>

            <button
              type="button"
              onClick={resetProgress}
              className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-medium text-gray-500 hover:text-gray-800 hover:bg-white border border-transparent hover:border-gray-200 transition-colors"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              بازنشانی پیشرفت آموزش
            </button>
          </div>

          {/* Tab 1: Overview & Role Checklist */}
          {(activeTab === 'overview' || normalizedQuery) && (
            <div className="grid lg:grid-cols-3 gap-6 print:block print:space-y-4">
              {/* Role Onboarding Checklist */}
              <section className="lg:col-span-2 bg-white rounded-2xl border border-gray-200 shadow-xs p-5 sm:p-6">
                <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 mb-4">
                  <div>
                    <h2 className="text-base font-black text-gray-900">
                      چک‌لیست شروع کار شما
                    </h2>
                    <p className="text-xs text-gray-500 mt-0.5">
                      موارد متناسب با دسترسی‌های نقش {roleName || 'شما'}
                    </p>
                  </div>
                  <div className="text-xs font-black text-primary-700 bg-primary-50 px-3 py-1 rounded-full self-start sm:self-auto">
                    {toPersianDigits(completedChecklistCount)} از {toPersianDigits(visibleChecklist.length)} تکمیل شده ({toPersianDigits(checklistPercent)}٪)
                  </div>
                </div>

                {/* Progress Bar */}
                <div className="w-full h-2.5 bg-gray-100 rounded-full overflow-hidden mb-5 no-print print:hidden">
                  <div
                    className="h-full bg-gradient-to-l from-emerald-500 to-primary-600 transition-all duration-500"
                    style={{ width: `${checklistPercent}%` }}
                  />
                </div>

                <div className="space-y-2.5">
                  {visibleChecklist.map((item) => {
                    const done =
                      progress.completedChecklistIds.includes(item.id) ||
                      Boolean(item.tourId && isTourCompleted(item.tourId))

                    return (
                      <div
                        key={item.id}
                        className={`flex flex-col sm:flex-row sm:items-center justify-between gap-3 p-3.5 rounded-xl border transition-colors ${
                          done
                            ? 'bg-emerald-50/50 border-emerald-200/80'
                            : 'bg-gray-50/70 border-gray-200/80 hover:border-primary-200'
                        }`}
                      >
                        <button
                          type="button"
                          onClick={() => toggleChecklistItem(item.id)}
                          className="flex items-start gap-3 text-right min-w-0 flex-1"
                        >
                          {done ? (
                            <CheckCircle2 className="w-5 h-5 text-emerald-600 flex-shrink-0 mt-0.5" />
                          ) : (
                            <Circle className="w-5 h-5 text-gray-300 flex-shrink-0 mt-0.5" />
                          )}
                          <div className="min-w-0">
                            <div
                              className={`text-xs sm:text-sm font-bold ${
                                done ? 'text-emerald-900 line-through decoration-emerald-400' : 'text-gray-900'
                              }`}
                            >
                              {item.title}
                            </div>
                            <p className="text-[11px] text-gray-500 mt-0.5 leading-relaxed">
                              {item.description}
                            </p>
                          </div>
                        </button>

                        <div className="flex items-center gap-2 flex-shrink-0 mr-8 sm:mr-0 no-print print:hidden">
                          {item.tourId ? (
                            <button
                              type="button"
                              onClick={() => startTour(item.tourId!)}
                              className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-primary-600 hover:bg-primary-700 text-white text-[11px] font-bold transition-colors"
                            >
                              <Play className="w-3 h-3" />
                              {done ? 'مرور مجدد' : 'شروع تور'}
                            </button>
                          ) : item.href ? (
                            <Link
                              href={item.href}
                              className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg border border-gray-200 bg-white hover:bg-gray-50 text-gray-700 text-[11px] font-bold transition-colors"
                            >
                              باز کردن
                              <ArrowLeft className="w-3 h-3" />
                            </Link>
                          ) : null}
                        </div>
                      </div>
                    )
                  })}
                </div>
              </section>

              {/* Keyboard Shortcuts Card */}
              <aside className="bg-white rounded-2xl border border-gray-200 shadow-xs p-5 sm:p-6 space-y-4 h-fit">
                <div className="flex items-center gap-2">
                  <div className="w-8 h-8 rounded-xl bg-indigo-50 text-indigo-600 flex items-center justify-center">
                    <Keyboard className="w-4 h-4" />
                  </div>
                  <h2 className="text-sm font-black text-gray-900">میانبرهای سریع صفحه‌کلید</h2>
                </div>

                <ul className="space-y-2.5 text-xs">
                  {[
                    { keys: 'F1', desc: 'باز کردن راهنمای هوشمند صفحه فعلی' },
                    { keys: 'Shift + ?', desc: 'نمایش سریع کشوی راهنما' },
                    { keys: '← (در تور)', desc: 'رفتن به مرحله بعدی تور' },
                    { keys: '→ (در تور)', desc: 'بازگشت به مرحله قبلی تور' },
                    { keys: 'Esc', desc: 'بستن تور، کشو یا پنجره باز' },
                    { keys: 'Ctrl + P', desc: 'چاپ استاندارد A4 بدون منوهای اضافه' },
                  ].map((shortcut) => (
                    <li
                      key={shortcut.keys}
                      className="flex items-center justify-between gap-2 pb-2 border-b border-gray-100 last:border-b-0 last:pb-0"
                    >
                      <span className="text-gray-600">{shortcut.desc}</span>
                      <kbd className="px-2 py-0.5 rounded-md bg-gray-100 border border-gray-200 font-mono text-[10px] font-bold text-gray-700 flex-shrink-0" dir="ltr">
                        {shortcut.keys}
                      </kbd>
                    </li>
                  ))}
                </ul>

                <div className="pt-3 border-t border-gray-100 text-[11px] text-gray-500 flex items-center justify-between no-print print:hidden">
                  <span>اطلاعات نسخه و سامانه</span>
                  <Link href="/about" className="font-bold text-primary-600 hover:underline">
                    درباره سامانه
                  </Link>
                </div>
              </aside>
            </div>
          )}

          {/* Tab 2: Interactive Tours Catalog */}
          {(activeTab === 'tours' || normalizedQuery) && (
            <section className="space-y-4 no-print print:hidden">
              <div className="flex items-center justify-between">
                <h2 className="text-base font-black text-gray-900">تورهای تعاملی ماژول‌ها</h2>
                <span className="text-xs text-gray-500">
                  {toPersianDigits(filteredTours.length)} تور در دسترس
                </span>
              </div>

              {filteredTours.length === 0 ? (
                <div className="bg-white rounded-2xl border border-gray-200 p-8 text-center text-xs text-gray-400">
                  تور آموزشی مطابق «{searchQuery}» یافت نشد.
                </div>
              ) : (
                <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-4">
                  {filteredTours.map((tour) => {
                    const completed = isTourCompleted(tour.id)
                    return (
                      <div
                        key={tour.id}
                        className="bg-white rounded-2xl border border-gray-200 shadow-xs p-5 flex flex-col justify-between hover:border-primary-300 transition-colors"
                      >
                        <div>
                          <div className="flex items-center justify-between gap-2 mb-3">
                            <span className="text-[10px] font-bold px-2.5 py-0.5 rounded-full bg-primary-50 text-primary-700">
                              {tour.badgeText}
                            </span>
                            <span className="inline-flex items-center gap-1 text-[10px] text-gray-400 font-medium">
                              <Clock className="w-3 h-3" />
                              {toPersianDigits(tour.estimatedMinutes)} دقیقه
                            </span>
                          </div>
                          <h3 className="text-sm font-black text-gray-900 leading-snug">
                            {tour.title}
                          </h3>
                          <p className="text-xs text-gray-600 mt-2 leading-relaxed">
                            {tour.description}
                          </p>
                        </div>

                        <div className="mt-4 pt-3 border-t border-gray-100 flex items-center justify-between gap-2">
                          {completed ? (
                            <span className="inline-flex items-center gap-1 text-[11px] font-bold text-emerald-600">
                              <CheckCircle2 className="w-3.5 h-3.5" />
                              تکمیل شده
                            </span>
                          ) : (
                            <span className="text-[11px] text-gray-400">
                              {toPersianDigits(tour.steps.length)} مرحله تعاملی
                            </span>
                          )}
                          <button
                            type="button"
                            onClick={() => startTour(tour.id)}
                            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-primary-600 hover:bg-primary-700 text-white text-xs font-bold transition-colors"
                          >
                            <Play className="w-3 h-3" />
                            {completed ? 'مرور مجدد' : 'شروع تور'}
                          </button>
                        </div>
                      </div>
                    )
                  })}
                </div>
              )}
            </section>
          )}

          {/* Tab 3: FAQ & Glossary */}
          {(activeTab === 'faq' || normalizedQuery) && (
            <section className="bg-white rounded-2xl border border-gray-200 shadow-xs p-5 sm:p-6">
              <h2 className="text-base font-black text-gray-900 mb-4">
                سوالات متداول و واژه‌نامه تخصصی
              </h2>

              {filteredFaqs.length === 0 ? (
                <div className="text-center py-8 text-xs text-gray-400">
                  پاسخی مطابق «{searchQuery}» یافت نشد.
                </div>
              ) : (
                <div className="divide-y divide-gray-100">
                  {filteredFaqs.map((faq) => {
                    const isOpen = openFaqId === faq.id || Boolean(normalizedQuery)
                    return (
                      <div key={faq.id} className="py-3 first:pt-0 last:pb-0">
                        <button
                          type="button"
                          onClick={() => setOpenFaqId(isOpen ? null : faq.id)}
                          className="w-full flex items-center justify-between gap-3 text-right py-1"
                        >
                          <div className="min-w-0">
                            <span className="text-[10px] font-bold text-primary-600 block mb-0.5">
                              {faq.categoryLabel}
                            </span>
                            <span className="text-xs sm:text-sm font-bold text-gray-900">
                              {faq.question}
                            </span>
                          </div>
                          <ChevronDown
                            className={`w-4 h-4 text-gray-400 flex-shrink-0 transition-transform no-print print:hidden ${
                              isOpen ? 'rotate-180' : ''
                            }`}
                          />
                        </button>
                        {isOpen && (
                          <p className="mt-2 text-xs text-gray-600 leading-relaxed bg-gray-50 p-3 rounded-xl">
                            {faq.answer}
                          </p>
                        )}
                      </div>
                    )
                  })}
                </div>
              )}
            </section>
          )}

          {/* Print-only Summary of Accessible Guides */}
          <section className="hidden print:block space-y-3 pt-2">
            <h2 className="text-sm font-black text-gray-900 border-b border-gray-300 pb-1">
              خلاصه راهنمای ماژول‌های مجاز
            </h2>
            {visibleGuides.map((g) => (
              <div key={g.id} className="border border-gray-200 rounded-lg p-3 break-inside-avoid">
                <h3 className="text-xs font-black text-gray-900">{g.title}</h3>
                <p className="text-[11px] text-gray-600 mt-0.5">{g.summary}</p>
                <ol className="list-decimal list-inside text-[11px] text-gray-700 mt-1.5 space-y-0.5">
                  {g.steps.map((s, i) => (
                    <li key={i}>
                      <strong>{s.title}:</strong> {s.description}
                    </li>
                  ))}
                </ol>
              </div>
            ))}
          </section>
        </div>
      </div>
    </ProtectedRoute>
  )
}
