'use client'

import React, { useState, useEffect } from 'react'
import Link from 'next/link'
import ProtectedRoute from '@/components/ProtectedRoute'
import { payrollRulesApi } from '@/lib/api/payrollRules'
import type { PayrollValidationRulesDto } from '@/types/payrollRules'
import {
  SlidersHorizontal,
  Save,
  RotateCcw,
  Loader2,
  CheckCircle2,
  AlertCircle,
  ChevronLeft,
  Clock,
  Percent,
  Info,
} from 'lucide-react'

function toFa(n: number | undefined): string {
  if (n == null || Number.isNaN(n)) return '—'
  return n.toLocaleString('fa-IR')
}

export default function PayrollValidationRulesPage() {
  const [rules, setRules] = useState<PayrollValidationRulesDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [resetting, setResetting] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [dirty, setDirty] = useState(false)

  const loadRules = async () => {
    try {
      setLoading(true)
      setError(null)
      const data = await payrollRulesApi.getRules()
      setRules(data)
      setDirty(false)
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در بارگذاری قوانین حقوق و اضافه کار')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadRules()
  }, [])

  useEffect(() => {
    if (success) {
      const t = setTimeout(() => setSuccess(null), 4000)
      return () => clearTimeout(t)
    }
  }, [success])

  const updateField = <K extends keyof PayrollValidationRulesDto>(
    key: K,
    value: PayrollValidationRulesDto[K]
  ) => {
    setRules((prev) => (prev ? { ...prev, [key]: value } : prev))
    setDirty(true)
  }

  const handleSave = async () => {
    if (!rules) return
    try {
      setSaving(true)
      setError(null)
      const updated = await payrollRulesApi.updateRules({
        maxOvertimeHoursStandard: Number(rules.maxOvertimeHoursStandard),
        maxOvertimeHoursLabor: Number(rules.maxOvertimeHoursLabor),
        enableMinOvertimeThreshold: rules.enableMinOvertimeThreshold,
        minOvertimeHoursThreshold: Number(rules.minOvertimeHoursThreshold),
        requireIntegerOvertime: rules.requireIntegerOvertime,
        maxWelfarePercentage: Number(rules.maxWelfarePercentage),
        enableMinWelfareThreshold: rules.enableMinWelfareThreshold,
        minWelfarePercentageThreshold: Number(rules.minWelfarePercentageThreshold),
      })
      setRules(updated)
      setDirty(false)
      setSuccess('قوانین و محدودیت‌های اعتبارسنجی با موفقیت ذخیره و فعال شد.')
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در ذخیره‌سازی قوانین')
    } finally {
      setSaving(false)
    }
  }

  const handleReset = async () => {
    if (!confirm('آیا از بازنشانی قوانین به حالت پیش‌فرض اطمینان دارید؟')) return
    try {
      setResetting(true)
      setError(null)
      const updated = await payrollRulesApi.resetToDefaults()
      setRules(updated)
      setDirty(false)
      setSuccess('قوانین به حالت پیش‌فرض بازنشانی شد.')
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در بازنشانی قوانین')
    } finally {
      setResetting(false)
    }
  }

  const overtimePreview = rules
    ? rules.enableMinOvertimeThreshold
      ? `(۰ یا ${toFa(rules.minOvertimeHoursThreshold)} به بالا)`
      : '(۰ تا سقف مجاز)'
    : ''

  const welfarePreview = rules
    ? rules.enableMinWelfareThreshold
      ? `(۰ یا ${toFa(rules.minWelfarePercentageThreshold)}٪ تا ${toFa(rules.maxWelfarePercentage)}٪)`
      : `(۰ تا ${toFa(rules.maxWelfarePercentage)}٪)`
    : ''

  return (
    <ProtectedRoute requiredRoles={['Admin']}>
      <div className="max-w-4xl mx-auto px-4 sm:px-6 lg:px-8 py-8" dir="rtl">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 mb-6">
          <div>
            <div className="flex items-center gap-2 text-xs text-gray-500 mb-2">
              <Link href="/payroll/cycles" className="hover:text-primary-600 transition-colors">
                حقوق و اضافه کار
              </Link>
              <ChevronLeft className="w-3.5 h-3.5" />
              <span className="text-gray-800 font-medium">قوانین و محدودیت‌های اعتبارسنجی</span>
            </div>
            <h1 className="text-2xl font-black text-gray-900 flex items-center gap-2.5">
              <SlidersHorizontal className="w-7 h-7 text-primary-600" />
              تنظیمات پویای قوانین اضافه کار و رفاهی
            </h1>
            <p className="text-sm text-gray-600 mt-1">
              سقف‌ها و حداقل‌های مجاز ورود اطلاعات (مانند قانون ۰ یا حداقل X) را هر زمان بدون تغییر کد فعال، غیرفعال یا ویرایش کنید.
            </p>
          </div>

          <div className="flex items-center gap-2.5">
            <button
              type="button"
              onClick={handleReset}
              disabled={loading || resetting || saving}
              className="px-3.5 py-2 rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-50 text-xs font-bold flex items-center gap-1.5 transition-colors disabled:opacity-50"
            >
              {resetting ? <Loader2 className="w-4 h-4 animate-spin" /> : <RotateCcw className="w-4 h-4" />}
              بازنشانی پیش‌فرض
            </button>
            <button
              type="button"
              onClick={handleSave}
              disabled={loading || saving || !dirty}
              className="px-5 py-2 rounded-xl bg-primary-600 hover:bg-primary-700 text-white text-xs font-bold flex items-center gap-1.5 shadow-sm transition-colors disabled:opacity-50"
            >
              {saving ? <Loader2 className="w-4 h-4 animate-spin" /> : <Save className="w-4 h-4" />}
              ذخیره قوانین
            </button>
          </div>
        </div>

        {error && (
          <div className="mb-5 p-4 rounded-xl bg-red-50 border border-red-200 text-red-800 text-sm flex items-center gap-2">
            <AlertCircle className="w-5 h-5 shrink-0" />
            <span>{error}</span>
          </div>
        )}
        {success && (
          <div className="mb-5 p-4 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm flex items-center gap-2">
            <CheckCircle2 className="w-5 h-5 shrink-0" />
            <span>{success}</span>
          </div>
        )}

        {loading || !rules ? (
          <div className="flex items-center justify-center py-20 text-gray-500 gap-2">
            <Loader2 className="w-6 h-6 animate-spin text-primary-600" />
            <span>در حال بارگذاری قوانین...</span>
          </div>
        ) : (
          <div className="space-y-6">
            {/* Live Preview Banner */}
            <div className="bg-gradient-to-l from-primary-50 to-sky-50 border border-primary-200 rounded-2xl p-4 shadow-2xs">
              <div className="flex items-center gap-2 text-xs font-bold text-primary-900 mb-2">
                <Info className="w-4 h-4 text-primary-600" />
                پیش‌نمایش زنده راهنمای ستون‌ها در کاربرگ ادارات:
              </div>
              <div className="flex flex-wrap gap-3 text-xs">
                <span className="px-3 py-1.5 bg-white rounded-lg border border-primary-200 font-bold text-gray-800">
                  اضافه کار: <span className="text-primary-700">{overtimePreview}</span>
                  {' — '}سقف عادی: {toFa(rules.maxOvertimeHoursStandard)} | کارگری: {toFa(rules.maxOvertimeHoursLabor)}
                </span>
                <span className="px-3 py-1.5 bg-white rounded-lg border border-primary-200 font-bold text-gray-800">
                  رفاهی: <span className="text-emerald-700">{welfarePreview}</span>
                </span>
              </div>
            </div>

            {/* Overtime Rules Card */}
            <section className="bg-white rounded-2xl border border-gray-200 shadow-sm p-6 space-y-5">
              <h2 className="text-base font-black text-gray-900 flex items-center gap-2 pb-3 border-b border-gray-100">
                <Clock className="w-5 h-5 text-primary-600" />
                قوانین ساعت اضافه کار
              </h2>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-bold text-gray-700 mb-1.5">
                    حداکثر ساعت اضافه کار سایر کارکنان
                  </label>
                  <input
                    type="number"
                    min="1"
                    value={rules.maxOvertimeHoursStandard}
                    onChange={(e) => updateField('maxOvertimeHoursStandard', parseFloat(e.target.value) || 0)}
                    className="w-full px-3 py-2 text-sm border border-gray-300 rounded-xl focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                </div>
                <div>
                  <label className="block text-xs font-bold text-gray-700 mb-1.5">
                    حداکثر ساعت اضافه کار مشاغل کارگری
                  </label>
                  <input
                    type="number"
                    min="1"
                    value={rules.maxOvertimeHoursLabor}
                    onChange={(e) => updateField('maxOvertimeHoursLabor', parseFloat(e.target.value) || 0)}
                    className="w-full px-3 py-2 text-sm border border-gray-300 rounded-xl focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                </div>
              </div>

              <div className="p-4 rounded-xl bg-gray-50 border border-gray-200 flex flex-col sm:flex-row sm:items-center justify-between gap-4">
                <div>
                  <div className="text-sm font-bold text-gray-900">
                    قانون حداقل غیرصفر اضافه کار (۰ یا حداقل X ساعت)
                  </div>
                  <p className="text-xs text-gray-500 mt-0.5">
                    در صورت فعال بودن، وارد کردن اعداد بین ۱ تا کمتر از حد نصاب مجاز نخواهد بود.
                  </p>
                </div>
                <div className="flex items-center gap-3 shrink-0">
                  {rules.enableMinOvertimeThreshold && (
                    <input
                      type="number"
                      min="1"
                      max={Math.min(rules.maxOvertimeHoursStandard, rules.maxOvertimeHoursLabor)}
                      value={rules.minOvertimeHoursThreshold}
                      onChange={(e) => updateField('minOvertimeHoursThreshold', parseFloat(e.target.value) || 0)}
                      className="w-20 px-2.5 py-1.5 text-center text-sm font-bold bg-white border border-primary-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:outline-none"
                    />
                  )}
                  <button
                    type="button"
                    onClick={() => updateField('enableMinOvertimeThreshold', !rules.enableMinOvertimeThreshold)}
                    className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors ${
                      rules.enableMinOvertimeThreshold ? 'bg-primary-600' : 'bg-gray-300'
                    }`}
                    aria-label="فعال‌سازی قانون حداقل غیرصفر اضافه کار"
                  >
                    <span
                      className={`inline-block h-5 w-5 transform rounded-full bg-white shadow transition-transform ${
                        rules.enableMinOvertimeThreshold ? '-translate-x-1' : '-translate-x-8'
                      }`}
                    />
                  </button>
                </div>
              </div>

              <div className="p-4 rounded-xl bg-gray-50 border border-gray-200 flex items-center justify-between gap-4">
                <div>
                  <div className="text-sm font-bold text-gray-900">الزام به ورود عدد صحیح (بدون اعشار)</div>
                  <p className="text-xs text-gray-500 mt-0.5">
                    در صورت فعال بودن، مقادیر اعشاری مانند ۴۰.۵ ساعت پذیرفته نمی‌شوند.
                  </p>
                </div>
                <button
                  type="button"
                  onClick={() => updateField('requireIntegerOvertime', !rules.requireIntegerOvertime)}
                  className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors shrink-0 ${
                    rules.requireIntegerOvertime ? 'bg-primary-600' : 'bg-gray-300'
                  }`}
                  aria-label="الزام به عدد صحیح"
                >
                  <span
                    className={`inline-block h-5 w-5 transform rounded-full bg-white shadow transition-transform ${
                      rules.requireIntegerOvertime ? '-translate-x-1' : '-translate-x-8'
                    }`}
                  />
                </button>
              </div>
            </section>

            {/* Welfare Rules Card */}
            <section className="bg-white rounded-2xl border border-gray-200 shadow-sm p-6 space-y-5">
              <h2 className="text-base font-black text-gray-900 flex items-center gap-2 pb-3 border-b border-gray-100">
                <Percent className="w-5 h-5 text-emerald-600" />
                قوانین درصد رفاهی
              </h2>

              <div className="max-w-xs">
                <label className="block text-xs font-bold text-gray-700 mb-1.5">
                  حداکثر درصد رفاهی مجاز
                </label>
                <input
                  type="number"
                  min="1"
                  max="100"
                  value={rules.maxWelfarePercentage}
                  onChange={(e) => updateField('maxWelfarePercentage', parseFloat(e.target.value) || 0)}
                  className="w-full px-3 py-2 text-sm border border-gray-300 rounded-xl focus:ring-2 focus:ring-emerald-500 focus:outline-none"
                />
              </div>

              <div className="p-4 rounded-xl bg-gray-50 border border-gray-200 flex flex-col sm:flex-row sm:items-center justify-between gap-4">
                <div>
                  <div className="text-sm font-bold text-gray-900">
                    قانون حداقل غیرصفر درصد رفاهی (۰ یا حداقل X٪)
                  </div>
                  <p className="text-xs text-gray-500 mt-0.5">
                    در صورت فعال بودن، وارد کردن درصد بین ۱٪ تا کمتر از حد نصاب مجاز نخواهد بود.
                  </p>
                </div>
                <div className="flex items-center gap-3 shrink-0">
                  {rules.enableMinWelfareThreshold && (
                    <input
                      type="number"
                      min="1"
                      max={rules.maxWelfarePercentage}
                      value={rules.minWelfarePercentageThreshold}
                      onChange={(e) => updateField('minWelfarePercentageThreshold', parseFloat(e.target.value) || 0)}
                      className="w-20 px-2.5 py-1.5 text-center text-sm font-bold bg-white border border-emerald-300 rounded-lg focus:ring-2 focus:ring-emerald-500 focus:outline-none"
                    />
                  )}
                  <button
                    type="button"
                    onClick={() => updateField('enableMinWelfareThreshold', !rules.enableMinWelfareThreshold)}
                    className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors ${
                      rules.enableMinWelfareThreshold ? 'bg-emerald-600' : 'bg-gray-300'
                    }`}
                    aria-label="فعال‌سازی قانون حداقل غیرصفر رفاهی"
                  >
                    <span
                      className={`inline-block h-5 w-5 transform rounded-full bg-white shadow transition-transform ${
                        rules.enableMinWelfareThreshold ? '-translate-x-1' : '-translate-x-8'
                      }`}
                    />
                  </button>
                </div>
              </div>
            </section>
          </div>
        )}
      </div>
    </ProtectedRoute>
  )
}
