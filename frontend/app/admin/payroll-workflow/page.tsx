'use client'

import React, { useState, useEffect, useMemo } from 'react'
import Link from 'next/link'
import ProtectedRoute from '@/components/ProtectedRoute'
import { payrollWorkflowApi } from '@/lib/api/payrollWorkflow'
import type {
  PayrollWorkflowStepItem,
  UpdatePayrollWorkflowStepsRequest,
} from '@/types/payrollWorkflow'
import {
  GitFork,
  CheckCircle2,
  AlertCircle,
  Loader2,
  RotateCcw,
  Save,
  ChevronLeft,
  ArrowDown,
  ArrowUp,
  SkipForward,
  Check,
  Users,
  ShieldCheck,
  Info,
} from 'lucide-react'

const AVAILABLE_ROLES = [
  { key: 'Employee', label: 'کارمند' },
  { key: 'Expert', label: 'کارشناس (ممیز مالیاتی)' },
  { key: 'Auditor', label: 'ممیز' },
  { key: 'ITSpecialist', label: 'کارشناس فناوری اطلاعات' },
  { key: 'GroupHead', label: 'رئیس گروه مالیاتی' },
  { key: 'OfficeHead', label: 'رئیس اداره امور مالیاتی' },
  { key: 'Manager', label: 'معاونت / مدیر' },
  { key: 'DirectorGeneral', label: 'مدیر کل امور مالیاتی' },
  { key: 'Treasury', label: 'ذیحساب' },
  { key: 'Admin', label: 'مدیر ارشد سامانه' },
]

export default function PayrollWorkflowSettingsPage() {
  const [steps, setSteps] = useState<PayrollWorkflowStepItem[]>([])
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [resetting, setResetting] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)
  const [hasUnsavedChanges, setHasUnsavedChanges] = useState(false)

  const loadSteps = async () => {
    try {
      setLoading(true)
      setError(null)
      const data = await payrollWorkflowApi.getAllSteps()
      setSteps([...data].sort((a, b) => a.stepOrder - b.stepOrder))
      setHasUnsavedChanges(false)
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در بارگذاری تنظیمات گردش کار حقوق و اضافه کار')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadSteps()
  }, [])

  useEffect(() => {
    if (successMessage) {
      const t = setTimeout(() => setSuccessMessage(null), 4000)
      return () => clearTimeout(t)
    }
  }, [successMessage])

  const activeSteps = useMemo(() => steps.filter((s) => s.isEnabled), [steps])

  const handleToggleStep = (stepKey: string) => {
    setSteps((prev) =>
      prev.map((step) => {
        if (step.stepKey !== stepKey) return step
        if (step.isMandatory) return step
        return { ...step, isEnabled: !step.isEnabled }
      })
    )
    setHasUnsavedChanges(true)
  }

  const handleMove = (index: number, direction: -1 | 1) => {
    const targetIndex = index + direction
    if (targetIndex < 0 || targetIndex >= steps.length) return
    setSteps((prev) => {
      const next = [...prev]
      const temp = next[index]
      next[index] = next[targetIndex]
      next[targetIndex] = temp
      return next.map((s, idx) => ({ ...s, stepOrder: (idx + 1) * 10 }))
    })
    setHasUnsavedChanges(true)
  }

  const handleToggleRole = (stepKey: string, roleKey: string) => {
    setSteps((prev) =>
      prev.map((step) => {
        if (step.stepKey !== stepKey) return step
        const current = step.allowedRoles
          .split(',')
          .map((r) => r.trim())
          .filter(Boolean)
        const exists = current.some((r) => r.toLowerCase() === roleKey.toLowerCase())
        let updated: string[]
        if (exists) {
          if (current.length <= 1) return step // keep at least 1 role
          updated = current.filter((r) => r.toLowerCase() !== roleKey.toLowerCase())
        } else {
          updated = [...current, roleKey]
        }
        return {
          ...step,
          allowedRoles: updated.join(','),
          allowedRolesList: updated,
        }
      })
    )
    setHasUnsavedChanges(true)
  }

  const handleTextChange = (stepKey: string, field: 'title' | 'description', value: string) => {
    setSteps((prev) =>
      prev.map((step) => (step.stepKey === stepKey ? { ...step, [field]: value } : step))
    )
    setHasUnsavedChanges(true)
  }

  const handleSave = async () => {
    if (activeSteps.length === 0) {
      setError('حداقل یک نقش در درخت گردش کار باید فعال باشد.')
      return
    }
    try {
      setSaving(true)
      setError(null)
      const payload: UpdatePayrollWorkflowStepsRequest = {
        steps: steps.map((s, idx) => ({
          stepKey: s.stepKey,
          title: s.title,
          description: s.description,
          stepOrder: (idx + 1) * 10,
          isEnabled: s.isEnabled,
          allowedRoles: s.allowedRoles,
        })),
      }
      const updated = await payrollWorkflowApi.updateWorkflowSteps(payload)
      setSteps([...updated].sort((a, b) => a.stepOrder - b.stepOrder))
      setHasUnsavedChanges(false)
      setSuccessMessage('پیکربندی درخت نقش‌ها و گردش کار حقوق و اضافه کار با موفقیت ذخیره شد.')
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در ذخیره‌سازی تنظیمات')
    } finally {
      setSaving(false)
    }
  }

  const handleReset = async () => {
    if (!confirm('آیا از بازنشانی درخت نقش‌ها به حالت پیش‌فرض سامانه اطمینان دارید؟')) return
    try {
      setResetting(true)
      setError(null)
      const updated = await payrollWorkflowApi.resetToDefaults()
      setSteps([...updated].sort((a, b) => a.stepOrder - b.stepOrder))
      setHasUnsavedChanges(false)
      setSuccessMessage('تنظیمات گردش کار به حالت پیش‌فرض بازنشانی شد.')
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در بازنشانی تنظیمات')
    } finally {
      setResetting(false)
    }
  }

  return (
    <ProtectedRoute requiredRoles={['Admin']}>
      <div className="max-w-5xl mx-auto px-4 sm:px-6 lg:px-8 py-8 dir-rtl" dir="rtl">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 mb-6">
          <div>
            <div className="flex items-center gap-2 text-xs text-gray-500 mb-2">
              <Link href="/payroll/cycles" className="hover:text-primary-600 transition-colors">
                حقوق و اضافه کار
              </Link>
              <ChevronLeft className="w-3.5 h-3.5" />
              <span className="text-gray-800 font-medium">تنظیمات گردش کار و درخت نقش‌ها</span>
            </div>
            <h1 className="text-2xl font-black text-gray-900 flex items-center gap-2.5">
              <GitFork className="w-7 h-7 text-primary-600" />
              پیکربندی درخت نقش‌ها و ارسال لیست
            </h1>
            <p className="text-sm text-gray-600 mt-1">
              سلسله‌مراتب نقش‌ها را از پایین‌ترین سطح تا بالاترین سطح تنظیم کنید و مشخص نمایید کدام نقش‌ها لیست را دریافت کرده و کدام نقش‌ها رد (Skip) شوند.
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
              disabled={loading || saving || !hasUnsavedChanges}
              className="px-5 py-2 rounded-xl bg-primary-600 hover:bg-primary-700 text-white text-xs font-bold flex items-center gap-1.5 shadow-sm transition-colors disabled:opacity-50"
            >
              {saving ? <Loader2 className="w-4 h-4 animate-spin" /> : <Save className="w-4 h-4" />}
              ذخیره تغییرات
            </button>
          </div>
        </div>

        {/* Alerts */}
        {error && (
          <div className="mb-5 p-4 rounded-xl bg-red-50 border border-red-200 text-red-800 text-sm flex items-center gap-2">
            <AlertCircle className="w-5 h-5 shrink-0" />
            <span>{error}</span>
          </div>
        )}
        {successMessage && (
          <div className="mb-5 p-4 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm flex items-center gap-2">
            <CheckCircle2 className="w-5 h-5 shrink-0" />
            <span>{successMessage}</span>
          </div>
        )}

        {/* Live Routing Preview Banner */}
        {!loading && steps.length > 0 && (
          <div className="mb-6 bg-gradient-to-l from-primary-50 to-sky-50 border border-primary-200 rounded-2xl p-5 shadow-xs">
            <div className="flex items-center gap-2 text-xs font-bold text-primary-900 mb-3">
              <Info className="w-4 h-4 text-primary-600" />
              پیش‌نمایش زنده مسیر ارسال لیست (از پایین‌ترین نقش تا تایید نهایی):
            </div>
            <div className="flex flex-wrap items-center gap-2">
              {steps.map((step, idx) => (
                <React.Fragment key={step.stepKey}>
                  <span
                    className={`px-3 py-1.5 rounded-lg text-xs font-bold border transition-all ${
                      step.isEnabled
                        ? 'bg-white text-primary-800 border-primary-300 shadow-2xs'
                        : 'bg-gray-100/80 text-gray-400 border-dashed border-gray-300 line-through'
                    }`}
                  >
                    {step.title}
                    {!step.isEnabled && (
                      <span className="mr-1.5 text-[10px] font-normal no-underline inline-block">
                        (رد می‌شود)
                      </span>
                    )}
                  </span>
                  {idx < steps.length - 1 && (
                    <ChevronLeft className={`w-4 h-4 ${step.isEnabled ? 'text-primary-500' : 'text-gray-300'}`} />
                  )}
                </React.Fragment>
              ))}
              <ChevronLeft className="w-4 h-4 text-emerald-600" />
              <span className="px-3 py-1.5 rounded-lg text-xs font-bold bg-emerald-600 text-white shadow-2xs">
                تایید نهایی
              </span>
            </div>
          </div>
        )}

        {/* Role Tree Cards */}
        {loading ? (
          <div className="flex items-center justify-center py-20 text-gray-500 gap-2">
            <Loader2 className="w-6 h-6 animate-spin text-primary-600" />
            <span>در حال بارگذاری درخت نقش‌ها...</span>
          </div>
        ) : (
          <div className="space-y-0">
            {steps.map((step, idx) => {
              const roleList = step.allowedRoles
                .split(',')
                .map((r) => r.trim())
                .filter(Boolean)

              return (
                <div key={step.stepKey} className="flex flex-col items-center">
                  <div
                    className={`w-full rounded-2xl border-2 transition-all p-5 ${
                      step.isEnabled
                        ? 'bg-white border-primary-200 shadow-sm'
                        : 'bg-gray-50/70 border-dashed border-gray-300 opacity-85'
                    }`}
                  >
                    <div className="flex flex-col md:flex-row md:items-start justify-between gap-4">
                      {/* Left / Order & Main Info */}
                      <div className="flex items-start gap-3 flex-1">
                        <div className="flex flex-col items-center gap-1 pt-0.5">
                          <button
                            type="button"
                            onClick={() => handleMove(idx, -1)}
                            disabled={idx === 0}
                            className="p-1 rounded hover:bg-gray-100 text-gray-500 disabled:opacity-25"
                            title="انتقال به سطح پایین‌تر"
                          >
                            <ArrowUp className="w-3.5 h-3.5" />
                          </button>
                          <span
                            className={`w-8 h-8 rounded-full flex items-center justify-center text-xs font-black ${
                              step.isEnabled
                                ? 'bg-primary-600 text-white'
                                : 'bg-gray-200 text-gray-500'
                            }`}
                          >
                            {idx + 1}
                          </span>
                          <button
                            type="button"
                            onClick={() => handleMove(idx, 1)}
                            disabled={idx === steps.length - 1}
                            className="p-1 rounded hover:bg-gray-100 text-gray-500 disabled:opacity-25"
                            title="انتقال به سطح بالاتر"
                          >
                            <ArrowDown className="w-3.5 h-3.5" />
                          </button>
                        </div>

                        <div className="flex-1 space-y-2.5">
                          <div className="flex flex-wrap items-center gap-2">
                            <input
                              type="text"
                              value={step.title}
                              onChange={(e) => handleTextChange(step.stepKey, 'title', e.target.value)}
                              className="text-sm font-black text-gray-900 bg-transparent border border-transparent hover:border-gray-300 focus:border-primary-500 focus:bg-white rounded-lg px-2 py-1 focus:outline-none w-full sm:w-72"
                            />
                            <span className="text-[11px] font-mono px-2 py-0.5 rounded bg-gray-100 text-gray-600">
                              {step.stepKey}
                            </span>
                            {step.isEnabled ? (
                              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-emerald-100 text-emerald-800">
                                <ShieldCheck className="w-3 h-3" />
                                دریافت‌کننده لیست
                              </span>
                            ) : (
                              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-amber-100 text-amber-800">
                                <SkipForward className="w-3 h-3" />
                                رد می‌شود (Skip)
                              </span>
                            )}
                          </div>

                          <input
                            type="text"
                            value={step.description}
                            onChange={(e) => handleTextChange(step.stepKey, 'description', e.target.value)}
                            placeholder="شرح مسئولیت این نقش در گردش کار..."
                            className="w-full text-xs text-gray-600 bg-transparent border border-transparent hover:border-gray-300 focus:border-primary-500 focus:bg-white rounded-lg px-2 py-1 focus:outline-none"
                          />

                          {/* Role Chips */}
                          <div className="pt-1">
                            <div className="text-[11px] text-gray-500 mb-1.5 flex items-center gap-1">
                              <Users className="w-3 h-3" />
                              نقش‌های مجاز به دریافت / اقدام در این سطح:
                            </div>
                            <div className="flex flex-wrap gap-1.5">
                              {AVAILABLE_ROLES.map((role) => {
                                const selected = roleList.some(
                                  (r) => r.toLowerCase() === role.key.toLowerCase()
                                )
                                return (
                                  <button
                                    key={role.key}
                                    type="button"
                                    onClick={() => handleToggleRole(step.stepKey, role.key)}
                                    className={`px-2.5 py-1 rounded-lg text-[11px] font-medium border flex items-center gap-1 transition-colors ${
                                      selected
                                        ? 'bg-primary-50 border-primary-300 text-primary-800 font-bold'
                                        : 'bg-white border-gray-200 text-gray-500 hover:bg-gray-50'
                                    }`}
                                  >
                                    {selected && <Check className="w-3 h-3 text-primary-600" />}
                                    {role.label}
                                  </button>
                                )
                              })}
                            </div>
                          </div>
                        </div>
                      </div>

                      {/* Toggle Switch */}
                      <div className="flex items-center gap-3 md:flex-col md:items-end justify-between shrink-0 pt-1">
                        <button
                          type="button"
                          onClick={() => handleToggleStep(step.stepKey)}
                          className={`relative inline-flex h-7 w-14 items-center rounded-full transition-colors focus:outline-none focus:ring-2 focus:ring-primary-500 ${
                            step.isEnabled ? 'bg-primary-600' : 'bg-gray-300'
                          }`}
                          aria-label={step.isEnabled ? 'غیرفعال‌سازی نقش' : 'فعال‌سازی نقش'}
                        >
                          <span
                            className={`inline-block h-5 w-5 transform rounded-full bg-white shadow transition-transform ${
                              step.isEnabled ? '-translate-x-1' : '-translate-x-8'
                            }`}
                          />
                        </button>
                        <span className="text-[11px] font-bold text-gray-600">
                          {step.isEnabled ? 'لیست را دریافت می‌کند' : 'از این نقش رد می‌شود'}
                        </span>
                      </div>
                    </div>
                  </div>

                  {/* Connector arrow */}
                  {idx < steps.length - 1 && (
                    <div className="flex flex-col items-center py-1.5">
                      <div
                        className={`w-0.5 h-5 ${
                          step.isEnabled && steps[idx + 1].isEnabled
                            ? 'bg-primary-400'
                            : 'border-r-2 border-dashed border-gray-300'
                        }`}
                      />
                      <ArrowDown
                        className={`w-4 h-4 -mt-1 ${
                          step.isEnabled && steps[idx + 1].isEnabled
                            ? 'text-primary-500'
                            : 'text-gray-300'
                        }`}
                      />
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        )}
      </div>
    </ProtectedRoute>
  )
}
