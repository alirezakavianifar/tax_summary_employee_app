'use client'

import { useState, useEffect, useMemo, useRef } from 'react'
import Link from 'next/link'
import { useParams, useRouter } from 'next/navigation'
import ProtectedRoute from '@/components/ProtectedRoute'
import { useAuth } from '@/contexts/AuthContext'
import {
  payrollCyclesApi,
  DEPT_STATUS_LABELS,
  type PayrollDepartmentEntryDto,
  type PayrollEmployeeItemDto,
  type UpdateEmployeeItemAdjustmentDto,
} from '@/lib/api/payrollCycles'
import {
  Building2,
  Calendar,
  Save,
  Send,
  Download,
  Upload,
  ArrowRight,
  Loader2,
  AlertTriangle,
  AlertCircle,
  AlertOctagon,
  CheckCircle2,
  XCircle,
  Search,
  Check,
  FileSpreadsheet,
  ArrowUp,
  Filter,
} from 'lucide-react'

function formatNumber(v: number | null | undefined): string {
  if (v == null) return '—'
  return v.toLocaleString('fa-IR')
}

export default function DepartmentWorkspacePage() {
  const { user } = useAuth()
  const params = useParams()
  const router = useRouter()
  const deptId = params.id as string

  const [dept, setDept] = useState<PayrollDepartmentEntryDto | null>(null)
  const [items, setItems] = useState<PayrollEmployeeItemDto[]>([])
  const [notes, setNotes] = useState('')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [importing, setImporting] = useState(false)
  const [searchTerm, setSearchTerm] = useState('')
  const [showOnlyErrors, setShowOnlyErrors] = useState(false)
  const [isDirty, setIsDirty] = useState(false)
  const [successMsg, setSuccessMsg] = useState<string | null>(null)
  const [errorMsg, setErrorMsg] = useState<string | null>(null)
  const fileInputRef = useRef<HTMLInputElement>(null)
  const [rejectModalOpen, setRejectModalOpen] = useState(false)
  const [rejectionReason, setRejectionReason] = useState('')
  const [reviewing, setReviewing] = useState(false)

  const loadData = async () => {
    setLoading(true)
    try {
      const data = await payrollCyclesApi.getDepartmentEntryById(deptId)
      setDept(data)
      setItems(data.items)
      setNotes(data.notes || '')
      setIsDirty(false)
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در بارگذاری اطلاعات اداره')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    if (deptId) {
      loadData()
    }
  }, [deptId])

  const isReadOnly = useMemo(() => {
    if (!dept) return true
    if (dept.cycleStatus === 'Finalized') return true
    if (dept.status === 'Approved') return true
    // If submitted or deputy-approved, officer cannot edit unless rejected or user is Admin
    if ((dept.status === 'Submitted' || dept.status === 'DeputyApproved') && user?.role !== 'Admin') return true
    return false
  }, [dept, user])

  // Real-time calculation helpers
  const handleRateChange = (
    itemId: string,
    field: 'adjustedOvertimeRate' | 'adjustedWelfareRate' | 'adjustedBonusAmount' | 'officerNotes' | 'isExcluded',
    val: any
  ) => {
    setIsDirty(true)
    setItems((prev) =>
      prev.map((item) => {
        if (item.id !== itemId) return item

        const updated = { ...item, [field]: val }

        if (field === 'isExcluded') {
          if (val === true) {
            updated.isExcluded = true
            updated.adjustedOvertimeRate = 0
            updated.adjustedWelfareRate = 0
            if (updated.adjustedBonusAmount !== undefined) {
              updated.adjustedBonusAmount = 0
            }
            updated.calculatedOvertimeAmount = 0
            updated.calculatedWelfareAmount = 0
          } else {
            updated.isExcluded = false
            updated.adjustedOvertimeRate = null
            updated.adjustedWelfareRate = null
            updated.calculatedOvertimeAmount = 0
            updated.calculatedWelfareAmount = 0
          }
          return updated
        }

        if (updated.isExcluded) {
          updated.adjustedOvertimeRate = 0
          updated.adjustedWelfareRate = 0
          updated.calculatedOvertimeAmount = 0
          updated.calculatedWelfareAmount = 0
        } else if (dept?.processType === 'OvertimeWelfareRated') {
          const hourlyRate =
            updated.baseOvertimeAmount != null && updated.baseOvertimeAmount > 1000
              ? updated.baseOvertimeAmount
              : updated.initialOvertimeRate != null && updated.initialOvertimeRate > 1000
              ? updated.initialOvertimeRate
              : updated.baseOvertimeAmount ?? updated.initialOvertimeRate ?? 0

          if (hourlyRate && updated.adjustedOvertimeRate != null && updated.adjustedOvertimeRate > 0) {
            updated.calculatedOvertimeAmount = Math.ceil(
              hourlyRate * updated.adjustedOvertimeRate
            )
          } else {
            updated.calculatedOvertimeAmount = 0
          }

          const baseWelfareSalary =
            updated.baseWelfareAmount != null && updated.baseWelfareAmount > 1000
              ? updated.baseWelfareAmount
              : updated.initialWelfareRate != null && updated.initialWelfareRate > 1000
              ? updated.initialWelfareRate
              : updated.baseWelfareAmount ?? updated.initialWelfareRate ?? 0

          if (baseWelfareSalary && updated.adjustedWelfareRate != null && updated.adjustedWelfareRate > 0) {
            updated.calculatedWelfareAmount = Math.ceil(
              (baseWelfareSalary * updated.adjustedWelfareRate) / 100
            )
          } else {
            updated.calculatedWelfareAmount = 0
          }
        }
        return updated
      })
    )
  }

  // Live aggregated totals
  const totalOvertimeLive = useMemo(() => {
    return items.filter((i) => !i.isExcluded).reduce((sum, i) => sum + (i.calculatedOvertimeAmount || 0), 0)
  }, [items])

  const totalWelfareLive = useMemo(() => {
    return items.filter((i) => !i.isExcluded).reduce((sum, i) => sum + (i.calculatedWelfareAmount || 0), 0)
  }, [items])

  const totalBonusLive = useMemo(() => {
    return items.filter((i) => !i.isExcluded).reduce((sum, i) => sum + (i.adjustedBonusAmount ?? 0), 0)
  }, [items])

  // Overtime and Welfare Rate sums for Rated process
  const totalOvertimeHoursLive = useMemo(() => {
    return items.filter((i) => !i.isExcluded).reduce((sum, i) => sum + (i.adjustedOvertimeRate || 0), 0)
  }, [items])

  const totalWelfarePercentLive = useMemo(() => {
    return items.filter((i) => !i.isExcluded).reduce((sum, i) => sum + (i.adjustedWelfareRate || 0), 0)
  }, [items])

  // Effective department price caps in Rials
  const effectiveOvertimePriceCap = useMemo(() => {
    if (!dept || dept.processType === 'HalfPercentBonus') return null
    if (!dept.baseOvertimeCap || dept.baseOvertimeCap <= 0) return null
    if (dept.baseOvertimeCap > 50000) return dept.baseOvertimeCap

    const nonExcluded = items.filter((i) => !i.isExcluded)
    if (nonExcluded.length === 0) return dept.baseOvertimeCap

    return nonExcluded.reduce((sum, i) => {
      const hourlyRate =
        i.baseOvertimeAmount != null && i.baseOvertimeAmount > 1000
          ? i.baseOvertimeAmount
          : i.initialOvertimeRate != null && i.initialOvertimeRate > 1000
          ? i.initialOvertimeRate
          : (i.baseOvertimeAmount ?? i.initialOvertimeRate ?? 0)
      const baseHours =
        i.baseOvertimeAmount != null && i.baseOvertimeAmount <= 1000
          ? i.baseOvertimeAmount
          : (dept.baseOvertimeCap! / nonExcluded.length)
      return sum + (hourlyRate * baseHours)
    }, 0)
  }, [dept, items])

  const effectiveWelfarePriceCap = useMemo(() => {
    if (!dept || dept.processType === 'HalfPercentBonus') return null
    if (!dept.baseWelfareCap || dept.baseWelfareCap <= 0) return null
    if (dept.baseWelfareCap > 10000) return dept.baseWelfareCap

    const nonExcluded = items.filter((i) => !i.isExcluded)
    if (nonExcluded.length === 0) return dept.baseWelfareCap

    return nonExcluded.reduce((sum, i) => {
      const baseWelfareSalary =
        i.baseWelfareAmount != null && i.baseWelfareAmount > 1000
          ? i.baseWelfareAmount
          : i.initialWelfareRate != null && i.initialWelfareRate > 1000
          ? i.initialWelfareRate
          : (i.baseWelfareAmount ?? i.initialWelfareRate ?? 0)
      const baseRate =
        i.baseWelfareAmount != null && i.baseWelfareAmount <= 1000
          ? i.baseWelfareAmount
          : (dept.baseWelfareCap! / nonExcluded.length)
      return sum + ((baseWelfareSalary * baseRate) / 100.0)
    }, 0)
  }, [dept, items])

  // Budget violations check - strictly based on Price (Rials)
  const isOvertimeOverBudget = useMemo(() => {
    if (!dept || dept.processType === 'HalfPercentBonus') return false
    if (!effectiveOvertimePriceCap) return false
    return totalOvertimeLive > effectiveOvertimePriceCap
  }, [dept, effectiveOvertimePriceCap, totalOvertimeLive])

  const isWelfareOverBudget = useMemo(() => {
    if (!dept || dept.processType === 'HalfPercentBonus') return false
    if (!effectiveWelfarePriceCap) return false
    return totalWelfareLive > effectiveWelfarePriceCap
  }, [dept, effectiveWelfarePriceCap, totalWelfareLive])

  const isBonusOverBudget = useMemo(() => {
    if (!dept || dept.processType !== 'HalfPercentBonus') return false
    return dept.baseBonusCap ? totalBonusLive > dept.baseBonusCap : false
  }, [dept, totalBonusLive])

  // Dynamic validation rules from Admin settings (with safe defaults)
  const rules = useMemo(
    () =>
      dept?.validationRules ?? {
        maxOvertimeHoursStandard: 175,
        maxOvertimeHoursLabor: 120,
        enableMinOvertimeThreshold: false,
        minOvertimeHoursThreshold: 30,
        requireIntegerOvertime: false,
        maxWelfarePercentage: 100,
        enableMinWelfareThreshold: false,
        minWelfarePercentageThreshold: 30,
      },
    [dept?.validationRules]
  )

  // Individual item rule validation
  const individualValidationErrors = useMemo(() => {
    const errs: string[] = []
    for (const item of items) {
      if (item.isExcluded) continue
      if (item.adjustedWelfareRate != null) {
        if (item.adjustedWelfareRate < 0 || item.adjustedWelfareRate > rules.maxWelfarePercentage) {
          errs.push(`درصد رفاهی برای «${item.employeeName}» (${item.adjustedWelfareRate}٪) فراتر از سقف مجاز ${formatNumber(rules.maxWelfarePercentage)}٪ است.`)
        } else if (
          rules.enableMinWelfareThreshold &&
          item.adjustedWelfareRate > 0 &&
          item.adjustedWelfareRate < rules.minWelfarePercentageThreshold
        ) {
          errs.push(`درصد رفاهی «${item.employeeName}» (${item.adjustedWelfareRate}٪) باید ۰ یا حداقل ${formatNumber(rules.minWelfarePercentageThreshold)}٪ باشد.`)
        }
      }
      const maxOt = item.isLaborPosition ? rules.maxOvertimeHoursLabor : rules.maxOvertimeHoursStandard
      if (item.adjustedOvertimeRate != null) {
        const posLabel = item.isLaborPosition ? 'مشاغل کارگری' : 'سایر کارکنان'
        if (item.adjustedOvertimeRate < 0 || item.adjustedOvertimeRate > maxOt) {
          errs.push(`ساعت اضافه کار «${item.employeeName}» (${item.adjustedOvertimeRate} ساعت) فراتر از سقف ${posLabel} (${formatNumber(maxOt)} ساعت) است.`)
        } else if (rules.requireIntegerOvertime && !Number.isInteger(item.adjustedOvertimeRate)) {
          errs.push(`ساعت اضافه کار «${item.employeeName}» (${item.adjustedOvertimeRate}) باید عدد صحیح باشد.`)
        } else if (
          rules.enableMinOvertimeThreshold &&
          item.adjustedOvertimeRate > 0 &&
          item.adjustedOvertimeRate < rules.minOvertimeHoursThreshold
        ) {
          errs.push(`ساعت اضافه کار «${item.employeeName}» (${item.adjustedOvertimeRate} ساعت) باید ۰ یا حداقل ${formatNumber(rules.minOvertimeHoursThreshold)} ساعت باشد.`)
        }
      }
      if (item.adjustedBonusAmount != null && item.maxBonusLimit != null && item.adjustedBonusAmount > item.maxBonusLimit) {
        errs.push(`مبلغ پاداش «${item.employeeName}» (${item.positionTierDisplayName || 'پرسنل'}) فراتر از سقف مجاز سمت (${item.maxBonusLimit.toLocaleString('fa-IR')} ریال) است.`)
      }
    }
    return errs
  }, [items, rules])

  const hasBudgetViolation = isOvertimeOverBudget || isWelfareOverBudget || isBonusOverBudget
  const canSubmit = !hasBudgetViolation && individualValidationErrors.length === 0

  const handleSaveDraft = async () => {
    if (individualValidationErrors.length > 0) {
      alert(`امکان ذخیره به دلیل خطای مقادیر نامعتبر وجود ندارد:\n\n${individualValidationErrors.slice(0, 3).join('\n')}`)
      return
    }

    const payloadItems: UpdateEmployeeItemAdjustmentDto[] = items.map((i) => ({
      id: i.id,
      adjustedOvertimeRate: i.adjustedOvertimeRate,
      adjustedWelfareRate: i.adjustedWelfareRate,
      adjustedBonusAmount: i.adjustedBonusAmount ?? 0,
      officerNotes: i.officerNotes,
      isExcluded: i.isExcluded,
    }))

    setSaving(true)
    try {
      const updated = await payrollCyclesApi.saveDraft(deptId, {
        notes,
        items: payloadItems,
      })
      setDept(updated)
      setItems(updated.items)
      setIsDirty(false)
      setSuccessMsg('پیش‌نویس با موفقیت ذخیره گردید.')
      setTimeout(() => setSuccessMsg(null), 4000)
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ذخیره پیش‌نویس')
    } finally {
      setSaving(false)
    }
  }

  const handleSubmitFinal = async () => {
    if (!canSubmit) {
      alert('امکان ارسال نهایی وجود ندارد. لطفاً ابتدا مبالغ مازاد بر سقف بودجه اداره یا سقف‌های فردی را اصلاح فرمایید.')
      return
    }

    const targetLabel = dept?.nextWorkflowStepTitle || 'تایید نهایی'
    if (
      !confirm(
        dept?.nextWorkflowStepTitle
          ? `آیا از ارسال نهایی اطلاعات کاربرگ به ${targetLabel} اطمینان دارید؟ پس از ارسال، کاربرگ شما جهت بررسی قفل خواهد شد.`
          : 'آیا از ثبت و تایید نهایی این کاربرگ اطمینان دارید؟'
      )
    )
      return

    const payloadItems: UpdateEmployeeItemAdjustmentDto[] = items.map((i) => ({
      id: i.id,
      adjustedOvertimeRate: i.adjustedOvertimeRate,
      adjustedWelfareRate: i.adjustedWelfareRate,
      adjustedBonusAmount: i.adjustedBonusAmount ?? 0,
      officerNotes: i.officerNotes,
      isExcluded: i.isExcluded,
    }))

    setSubmitting(true)
    try {
      const updated = await payrollCyclesApi.submitDepartment(deptId, {
        notes,
        items: payloadItems,
      })
      setDept(updated)
      setItems(updated.items)
      setIsDirty(false)
      alert(
        updated.currentWorkflowStepTitle
          ? `کاربرگ اداره با موفقیت ارسال شد و در انتظار بررسی و تایید ${updated.currentWorkflowStepTitle} قرار گرفت.`
          : 'کاربرگ اداره با موفقیت ثبت و تایید نهایی شد.'
      )
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ارسال نهایی')
    } finally {
      setSubmitting(false)
    }
  }

  const handleExportDeptExcel = async () => {
    try {
      // Auto-save unsaved edits so the downloaded Excel always reflects what is shown on screen
      if (!isReadOnly && isDirty) {
        if (individualValidationErrors.length > 0) {
          alert(`قبل از دریافت فایل اکسل، لطفاً خطاهای زیر را اصلاح نمایید:\n\n${individualValidationErrors.slice(0, 3).join('\n')}`)
          return
        }
        const payloadItems: UpdateEmployeeItemAdjustmentDto[] = items.map((i) => ({
          id: i.id,
          adjustedOvertimeRate: i.adjustedOvertimeRate,
          adjustedWelfareRate: i.adjustedWelfareRate,
          adjustedBonusAmount: i.adjustedBonusAmount ?? 0,
          officerNotes: i.officerNotes,
          isExcluded: i.isExcluded,
        }))
        const saved = await payrollCyclesApi.saveDraft(deptId, {
          notes,
          items: payloadItems,
        })
        setDept(saved)
        setItems(saved.items)
        setIsDirty(false)
      }

      const blob = await payrollCyclesApi.exportDepartmentExcel(deptId)
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = `کاربرگ_${dept?.departmentName || 'اداره'}_${new Date().toISOString().slice(0, 10)}.xlsx`
      document.body.appendChild(a)
      a.click()
      window.URL.revokeObjectURL(url)
      document.body.removeChild(a)
    } catch (err: any) {
      alert('خطا در دریافت اکسل اداره: ' + (err.message || ''))
    }
  }

  const handleImportExcel = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    if (!file) return

    setImporting(true)
    try {
      const updated = await payrollCyclesApi.importDepartmentExcel(deptId, file)
      setDept(updated)
      setItems(updated.items)
      setIsDirty(false)
      alert('اطلاعات فایل اکسل با موفقیت بارگذاری و اعمال شد.')
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در بارگذاری فایل اکسل')
    } finally {
      setImporting(false)
      if (fileInputRef.current) fileInputRef.current.value = ''
    }
  }

  const canReview =
    dept?.canCurrentUserReview !== undefined
      ? dept.canCurrentUserReview
      : user?.role === 'Admin' ||
        user?.role === 'Manager' ||
        user?.role === 'OfficeHead' ||
        user?.role === 'GroupHead' ||
        user?.role === 'Expert'

  const handleReview = async (approve: boolean, stage: 'Deputy' | 'Manager' = 'Deputy') => {
    if (approve) {
      const confirmMsg =
        stage === 'Deputy'
          ? 'آیا از تایید این کاربرگ در مرحله معاونت اداره و ارجاع به دفتر مدیریت اطمینان دارید؟'
          : 'آیا از تایید نهایی این کاربرگ توسط دفتر مدیریت اطمینان دارید؟'
      if (!confirm(confirmMsg)) return
    }

    setReviewing(true)
    try {
      const updated = await payrollCyclesApi.reviewDepartment(deptId, {
        approve,
        reviewStage: stage,
        rejectionReason: !approve ? rejectionReason.trim() : undefined,
      })
      setDept(updated)
      setItems(updated.items)
      setRejectModalOpen(false)
      setRejectionReason('')
      setSuccessMsg(
        approve
          ? stage === 'Deputy'
            ? 'کاربرگ با موفقیت توسط معاونت تایید شد و به دفتر مدیریت ارسال گردید.'
            : 'کاربرگ با موفقیت توسط دفتر مدیریت تایید نهایی گردید.'
          : 'کاربرگ جهت اصلاح به رییس اداره عودت داده شد.'
      )
      setTimeout(() => setSuccessMsg(null), 5000)
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ثبت بررسی')
    } finally {
      setReviewing(false)
    }
  }

  const isBonus = dept?.processType === 'HalfPercentBonus'

  const itemsWithError = useMemo(() => {
    return items.filter((item) => {
      if (item.isExcluded) return false
      const maxOt = item.isLaborPosition ? rules.maxOvertimeHoursLabor : rules.maxOvertimeHoursStandard
      const isOtInvalid =
        item.adjustedOvertimeRate != null &&
        (item.adjustedOvertimeRate > maxOt ||
          (rules.requireIntegerOvertime && !Number.isInteger(item.adjustedOvertimeRate)) ||
          (rules.enableMinOvertimeThreshold &&
            item.adjustedOvertimeRate > 0 &&
            item.adjustedOvertimeRate < rules.minOvertimeHoursThreshold))
      const isWelfareInvalid =
        item.adjustedWelfareRate != null &&
        (item.adjustedWelfareRate > rules.maxWelfarePercentage ||
          (rules.enableMinWelfareThreshold &&
            item.adjustedWelfareRate > 0 &&
            item.adjustedWelfareRate < rules.minWelfarePercentageThreshold))
      const isBonusExceeded = isBonus && item.maxBonusLimit != null && ((item.adjustedBonusAmount ?? 0) > item.maxBonusLimit)
      return isOtInvalid || isWelfareInvalid || isBonusExceeded
    })
  }, [items, isBonus, rules])

  const filteredItems = useMemo(() => {
    let list = items
    if (showOnlyErrors) {
      list = itemsWithError
    }
    if (!searchTerm.trim()) return list
    const term = searchTerm.trim().toLowerCase()
    return list.filter(
      (i) =>
        i.personnelNumber.toLowerCase().includes(term) ||
        i.employeeName.toLowerCase().includes(term) ||
        (i.positionTitle && i.positionTitle.toLowerCase().includes(term)) ||
        (i.employmentType && i.employmentType.toLowerCase().includes(term))
    )
  }, [items, showOnlyErrors, itemsWithError, searchTerm])

  if (loading) {
    return (
      <ProtectedRoute>
        <div className="flex justify-center items-center min-h-[60vh]">
          <Loader2 className="w-8 h-8 text-primary-600 animate-spin" />
        </div>
      </ProtectedRoute>
    )
  }

  if (!dept) return null

  const statusInfo = DEPT_STATUS_LABELS[dept.status] || {
    label: dept.status,
    color: 'bg-gray-100 text-gray-700 border-gray-200',
    dot: 'bg-gray-400',
  }

  return (
    <ProtectedRoute>
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        {/* Breadcrumb */}
        <div className="flex items-center gap-2 text-sm text-gray-500 mb-6">
          <Link href="/payroll/cycles" className="hover:text-primary-600 flex items-center gap-1">
            <ArrowRight className="w-4 h-4" />
            دوره‌های محاسبه
          </Link>
          <span>/</span>
          <Link href={`/payroll/cycles/${dept.payrollCycleId}`} className="hover:text-primary-600">
            {dept.cycleTitle}
          </Link>
          <span>/</span>
          <span className="text-gray-900 font-medium">{dept.departmentName}</span>
        </div>

        {/* Status Alerts */}
        {dept.status === 'Rejected' && (
          <div className="mb-6 p-4 bg-red-50 border border-red-200 text-red-800 rounded-xl flex items-start gap-3">
            <XCircle className="w-6 h-6 text-red-600 flex-shrink-0 mt-0.5" />
            <div>
              <h4 className="font-bold text-sm">کاربرگ نیازمند اصلاح و بازنگری است</h4>
              <p className="text-xs mt-1 text-red-700">
                <strong>علت عودت:</strong> {dept.rejectionReason}
              </p>
              <p className="text-xs mt-1 text-red-600">
                لطفاً پس از اعمال اصلاحات لازم، مجدداً دکمه «ارسال نهایی به معاونت اداره» را بزنید.
              </p>
            </div>
          </div>
        )}

        {dept.status === 'Submitted' && (
          <div className="mb-6 p-4 bg-blue-50 border border-blue-200 text-blue-800 rounded-xl flex items-center gap-3">
            <AlertTriangle className="w-5 h-5 text-blue-600 flex-shrink-0" />
            <div>
              <h4 className="font-bold text-sm">کاربرگ در انتظار بررسی و تایید معاونت اداره می‌باشد</h4>
              <p className="text-xs mt-0.5 text-blue-700">
                اطلاعات توسط رییس اداره نهایی شده و جهت تایید اولیه به معاونت مربوطه ارسال گردیده است.
              </p>
            </div>
          </div>
        )}

        {dept.status === 'DeputyApproved' && (
          <div className="mb-6 p-4 bg-purple-50 border border-purple-200 text-purple-800 rounded-xl flex items-center gap-3">
            <CheckCircle2 className="w-5 h-5 text-purple-600 flex-shrink-0" />
            <div>
              <h4 className="font-bold text-sm">کاربرگ توسط معاونت اداره تایید شده و در انتظار تایید نهایی دفتر مدیریت است</h4>
              <p className="text-xs mt-0.5 text-purple-700">
                تایید شده توسط {dept.deputyApprovedByUsername || 'معاونت اداره'}
                {dept.deputyApprovedAt && ` در تاریخ ${new Date(dept.deputyApprovedAt).toLocaleDateString('fa-IR')}`}
              </p>
            </div>
          </div>
        )}

        {dept.status === 'Approved' && (
          <div className="mb-6 p-4 bg-green-50 border border-green-200 text-green-800 rounded-xl flex items-center gap-3">
            <CheckCircle2 className="w-5 h-5 text-green-600 flex-shrink-0" />
            <span className="text-sm font-medium">
              کاربرگ این اداره توسط دفتر مدیریت تایید نهایی گردیده و قفل شده است.
            </span>
          </div>
        )}

        {/* Budget & Rule Violations Warning Banner */}
        {(!isReadOnly && (hasBudgetViolation || individualValidationErrors.length > 0)) && (
          <div id="department-violations-banner" className="mb-8 p-5 sm:p-6 bg-gradient-to-br from-rose-50 via-red-50/70 to-amber-50/50 border-2 border-rose-300 text-rose-950 rounded-2xl shadow-sm animate-in fade-in slide-in-from-top-2">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-4 border-b border-rose-200/80 mb-5">
              <div className="flex items-start sm:items-center gap-3">
                <div className="w-10 h-10 rounded-xl bg-rose-600 text-white flex items-center justify-center flex-shrink-0 shadow-md animate-pulse">
                  <AlertOctagon className="w-6 h-6" />
                </div>
                <div>
                  <h2 className="text-base sm:text-lg font-black text-rose-900 flex items-center gap-2">
                    <span>هشدار مهم: کاربرگ قابل ارسال نیست (عدم رعایت سقف‌های مصوب)</span>
                  </h2>
                  <p className="text-xs text-rose-700 mt-0.5 font-medium">
                    تا زمان اصلاح موارد زیر و رساندن مقادیر به سقف مجاز اداره، دکمه «{dept.nextWorkflowStepTitle ? `ارسال نهایی به ${dept.nextWorkflowStepTitle}` : 'ثبت و تایید نهایی'}» قفل خواهد بود.
                  </p>
                </div>
              </div>

              {itemsWithError.length > 0 && (
                <button
                  type="button"
                  onClick={() => setShowOnlyErrors((prev) => !prev)}
                  className={`inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-xl text-xs font-bold transition-all shadow-xs ${
                    showOnlyErrors
                      ? 'bg-rose-700 text-white hover:bg-rose-800'
                      : 'bg-white text-rose-700 border border-rose-300 hover:bg-rose-100/60'
                  }`}
                >
                  <Filter className="w-3.5 h-3.5" />
                  {showOnlyErrors ? 'نمایش همه پرسنل' : `فقط ردیف‌های دارای خطا (${formatNumber(itemsWithError.length)} نفر)`}
                </button>
              )}
            </div>

            {/* Violation Cards Grid */}
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4 mb-4">
              {/* Overtime Violation Card */}
              {isOvertimeOverBudget && (
                <div className="bg-white/95 rounded-xl p-4 border border-rose-200 shadow-2xs flex flex-col justify-between">
                  <div>
                    <div className="flex items-center justify-between mb-2">
                      <span className="text-xs font-bold text-gray-800">تخطی از سقف اضافه کار اداره</span>
                      <span className="inline-block px-2 py-0.5 rounded-full text-[10px] font-black bg-rose-100 text-rose-800 border border-rose-200">
                        مبلغ مازاد
                      </span>
                    </div>

                    <div className="space-y-1.5 text-xs text-gray-600 mb-3">
                      <div className="flex justify-between">
                        <span>سقف مصوب اداره:</span>
                        <strong className="text-gray-900 font-bold">
                          {formatNumber(effectiveOvertimePriceCap)} ریال
                        </strong>
                      </div>
                      <div className="flex justify-between">
                        <span>مجموع تخصیص یافته فعلی:</span>
                        <strong className="text-rose-700 font-bold">
                          {formatNumber(totalOvertimeLive)} ریال
                        </strong>
                      </div>
                    </div>
                  </div>

                  <div className="pt-2 border-t border-rose-100">
                    <div className="bg-rose-100/90 text-rose-900 font-black px-3 py-2 rounded-lg text-xs flex items-center justify-between">
                      <span>میزان مازاد (باید کسر شود):</span>
                      <span dir="ltr" className="text-sm font-black text-rose-700">
                        + {formatNumber(totalOvertimeLive - effectiveOvertimePriceCap!)} ریال
                      </span>
                    </div>
                  </div>
                </div>
              )}

              {/* Welfare Violation Card */}
              {isWelfareOverBudget && (
                <div className="bg-white/95 rounded-xl p-4 border border-rose-200 shadow-2xs flex flex-col justify-between">
                  <div>
                    <div className="flex items-center justify-between mb-2">
                      <span className="text-xs font-bold text-gray-800">تخطی از سقف رفاهی اداره</span>
                      <span className="inline-block px-2 py-0.5 rounded-full text-[10px] font-black bg-rose-100 text-rose-800 border border-rose-200">
                        مبلغ مازاد
                      </span>
                    </div>

                    <div className="space-y-1.5 text-xs text-gray-600 mb-3">
                      <div className="flex justify-between">
                        <span>سقف مصوب اداره:</span>
                        <strong className="text-gray-900 font-bold">
                          {formatNumber(effectiveWelfarePriceCap)} ریال
                        </strong>
                      </div>
                      <div className="flex justify-between">
                        <span>مجموع تخصیص یافته فعلی:</span>
                        <strong className="text-rose-700 font-bold">
                          {formatNumber(totalWelfareLive)} ریال
                        </strong>
                      </div>
                    </div>
                  </div>

                  <div className="pt-2 border-t border-rose-100">
                    <div className="bg-rose-100/90 text-rose-900 font-black px-3 py-2 rounded-lg text-xs flex items-center justify-between">
                      <span>میزان مازاد (باید کسر شود):</span>
                      <span dir="ltr" className="text-sm font-black text-rose-700">
                        + {formatNumber(totalWelfareLive - effectiveWelfarePriceCap!)} ریال
                      </span>
                    </div>
                  </div>
                </div>
              )}

              {/* Bonus Violation Card */}
              {isBonusOverBudget && (
                <div className="bg-white/95 rounded-xl p-4 border border-purple-200 shadow-2xs flex flex-col justify-between">
                  <div>
                    <div className="flex items-center justify-between mb-2">
                      <span className="text-xs font-bold text-purple-900">تخطی از سقف بودجه پاداش نیم درصد</span>
                      <span className="inline-block px-2 py-0.5 rounded-full text-[10px] font-black bg-purple-100 text-purple-800 border border-purple-200">
                        مبلغ مازاد
                      </span>
                    </div>

                    <div className="space-y-1.5 text-xs text-gray-600 mb-3">
                      <div className="flex justify-between">
                        <span>سقف بودجه مصوب:</span>
                        <strong className="text-gray-900 font-bold">{formatNumber(dept.baseBonusCap)} ریال</strong>
                      </div>
                      <div className="flex justify-between">
                        <span>مجموع تخصیص یافته:</span>
                        <strong className="text-purple-700 font-bold">{formatNumber(totalBonusLive)} ریال</strong>
                      </div>
                    </div>
                  </div>

                  <div className="pt-2 border-t border-purple-100">
                    <div className="bg-purple-100/90 text-purple-900 font-black px-3 py-2 rounded-lg text-xs flex items-center justify-between">
                      <span>میزان مازاد:</span>
                      <span dir="ltr" className="text-sm font-black text-purple-700">
                        + {formatNumber(totalBonusLive - dept.baseBonusCap!)} ریال
                      </span>
                    </div>
                  </div>
                </div>
              )}

              {/* Individual Employee Errors Card */}
              {individualValidationErrors.length > 0 && (
                <div className="bg-white/95 rounded-xl p-4 border border-amber-300 shadow-2xs flex flex-col justify-between col-span-1 md:col-span-2 lg:col-span-1">
                  <div>
                    <div className="flex items-center justify-between mb-2">
                      <span className="text-xs font-bold text-amber-900">خطاهای فردی پرسنل</span>
                      <span className="inline-block px-2 py-0.5 rounded-full text-[10px] font-black bg-amber-100 text-amber-800 border border-amber-200">
                        {formatNumber(individualValidationErrors.length)} خطا
                      </span>
                    </div>

                    <div className="max-h-28 overflow-y-auto space-y-1 text-[11px] text-amber-900 pr-1">
                      {individualValidationErrors.map((err, idx) => (
                        <div key={idx} className="flex items-start gap-1">
                          <span className="text-amber-500 font-bold">•</span>
                          <span>{err}</span>
                        </div>
                      ))}
                    </div>
                  </div>

                  <div className="pt-2 border-t border-amber-100 mt-2">
                    <button
                      type="button"
                      onClick={() => setShowOnlyErrors(true)}
                      className="w-full text-center text-xs font-bold text-amber-800 hover:text-amber-900 bg-amber-50 hover:bg-amber-100 border border-amber-200 py-1.5 rounded-lg transition-colors"
                    >
                      فیلتر جدول جهت اصلاح این ردیف‌ها
                    </button>
                  </div>
                </div>
              )}
            </div>

            <p className="text-[11px] text-rose-700 font-bold flex items-center gap-1.5">
              <span>*</span>
              <span>
                توجه: برای ثبت و ارسال نهایی، مجموع مقادیر باید کمتر یا مساوی سقف‌های مصوب اداره باشد و هیچ فردی دارای خطای مقدار نامعتبر نباشد.
              </span>
            </p>
          </div>
        )}

        {errorMsg && (
          <div className="mb-6 p-4 bg-red-50 border border-red-200 text-red-800 rounded-xl flex items-center gap-2 text-sm">
            <AlertCircle className="w-5 h-5 text-red-600 flex-shrink-0" />
            {errorMsg}
          </div>
        )}

        {successMsg && (
          <div className="mb-6 p-4 bg-emerald-50 border border-emerald-200 text-emerald-800 rounded-xl flex items-center gap-2 text-sm">
            <Check className="w-5 h-5 text-emerald-600" />
            {successMsg}
          </div>
        )}

        {/* Header card */}
        <div className="bg-white rounded-2xl border border-gray-200 p-6 shadow-sm mb-6">
          <div className="flex flex-col lg:flex-row justify-between items-start lg:items-center gap-4 pb-6 border-b border-gray-100">
            <div>
              <div className="flex items-center gap-2 mb-2">
                <span className="text-xs font-semibold text-primary-700 bg-primary-50 px-2.5 py-0.5 rounded">
                  {dept.cycleTitle}
                </span>
                <span
                  className={`inline-flex items-center gap-1.5 text-xs font-medium px-3 py-1 rounded-full border ${statusInfo.color}`}
                >
                  <span className={`w-1.5 h-1.5 rounded-full ${statusInfo.dot}`} />
                  {statusInfo.label}
                </span>
              </div>
              <h1 className="text-2xl font-bold text-gray-900 flex items-center gap-2">
                <Building2 className="w-7 h-7 text-primary-600" />
                کاربرگ اختصاصی {dept.departmentName}
              </h1>
              <p className="text-xs text-gray-500 mt-1">
                تکمیل و بازبینی ساعت/نرخ اضافه کار، درصد رفاهی و پاداش نیم درصد کارکنان اداره
              </p>
            </div>

            {/* Offline Excel export / import buttons */}
            <div className="flex items-center gap-2">
              <button
                onClick={handleExportDeptExcel}
                className="inline-flex items-center gap-1.5 text-xs bg-white border border-gray-300 hover:bg-gray-50 text-gray-700 px-3.5 py-2 rounded-lg font-medium shadow-sm transition-colors"
                title="دانلود کاربرگ اکسل برای تکمیل آفلاین"
              >
                <Download className="w-4 h-4 text-emerald-600" />
                دانلود اکسل اداره
              </button>

              {!isReadOnly && (
                <>
                  <input
                    ref={fileInputRef}
                    type="file"
                    accept=".xlsx,.xls"
                    className="hidden"
                    onChange={handleImportExcel}
                  />
                  <button
                    onClick={() => fileInputRef.current?.click()}
                    disabled={importing}
                    className="inline-flex items-center gap-1.5 text-xs bg-white border border-gray-300 hover:bg-gray-50 text-gray-700 px-3.5 py-2 rounded-lg font-medium shadow-sm transition-colors disabled:opacity-50"
                    title="بارگذاری اکسل تکمیل شده"
                  >
                    {importing ? (
                      <Loader2 className="w-4 h-4 animate-spin" />
                    ) : (
                      <Upload className="w-4 h-4 text-blue-600" />
                    )}
                    بارگذاری اکسل تکمیل شده
                  </button>
                </>
              )}
            </div>
          </div>

          {/* Department Budget Caps & Live Totals */}
          {isBonus ? (
            <div className="grid grid-cols-1 sm:grid-cols-4 gap-4 pt-6">
              <div className="bg-gray-50 rounded-xl p-4 border border-gray-100">
                <span className="text-xs text-gray-500 block mb-1">تعداد کارکنان اداره</span>
                <span className="text-xl font-bold text-gray-900">{formatNumber(dept.employeeCount)} نفر</span>
              </div>

              <div className="bg-gray-50 rounded-xl p-4 border border-gray-100">
                <span className="text-xs text-gray-500 block mb-1">سقف بودجه پاداش اداره</span>
                <span className="text-lg font-bold text-gray-900">
                  {dept.baseBonusCap ? `${formatNumber(dept.baseBonusCap)} ریال` : '—'}
                </span>
              </div>

              <div className="bg-gray-50 rounded-xl p-4 border border-gray-100">
                <span className="text-xs text-gray-500 block mb-1">سقف‌های مصوب سمت‌ها</span>
                <div className="text-[11px] space-y-0.5 text-gray-700">
                  <div>رئیس گروه: <strong className="text-gray-900">{formatNumber(dept.groupHeadBonusCap)}</strong> ریال</div>
                  <div>کارشناس ارشد: <strong className="text-gray-900">{formatNumber(dept.seniorExpertBonusCap)}</strong> ریال</div>
                  <div>سایر کارکنان: <strong className="text-gray-900">{formatNumber(dept.otherStaffBonusCap)}</strong> ریال</div>
                </div>
              </div>

              <div className={`rounded-xl p-4 border ${isBonusOverBudget ? 'bg-red-50 border-red-200' : 'bg-purple-50 border-purple-200'}`}>
                <span className="text-xs text-gray-500 block mb-1">مجموع پاداش تخصیص‌یافته</span>
                <span className={`text-lg font-bold ${isBonusOverBudget ? 'text-red-700' : 'text-purple-700'}`}>
                  {formatNumber(totalBonusLive)} ریال
                </span>
                {isBonusOverBudget && (
                  <span className="block text-[10px] text-red-600 font-bold mt-1">تخطی از سقف بودجه اداره</span>
                )}
              </div>
            </div>
          ) : (
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 pt-6">
              <div className="bg-gray-50 rounded-xl p-4 border border-gray-100">
                <span className="text-xs text-gray-500 block mb-1">تعداد کارکنان اداره</span>
                <span className="text-xl font-bold text-gray-900">{formatNumber(dept.employeeCount)} نفر</span>
              </div>

              <div className={`rounded-xl p-4 border ${isOvertimeOverBudget ? 'bg-red-50 border-red-200' : 'bg-gray-50 border-gray-100'}`}>
                <div className="flex justify-between items-start">
                  <span className="text-xs text-gray-500 block mb-1">
                    سقف بودجه اضافه کار مصوب
                  </span>
                  {effectiveOvertimePriceCap && (
                    <span className="text-[10px] text-gray-400">
                      سقف: {formatNumber(effectiveOvertimePriceCap)} ریال
                    </span>
                  )}
                </div>
                <div>
                  <div className={`text-lg font-bold ${isOvertimeOverBudget ? 'text-red-700' : 'text-primary-700'}`}>
                    {formatNumber(totalOvertimeLive)} ریال
                  </div>
                  <div className="text-[11px] text-gray-500 mt-0.5 font-medium">
                    مجموع ساعات: {formatNumber(totalOvertimeHoursLive)} ساعت
                  </div>
                </div>
                {isOvertimeOverBudget && (
                  <span className="block text-[10px] text-red-600 font-bold mt-1">مازاد بر سقف بودجه اداره</span>
                )}
              </div>

              <div className={`rounded-xl p-4 border ${isWelfareOverBudget ? 'bg-red-50 border-red-200' : 'bg-gray-50 border-gray-100'}`}>
                <div className="flex justify-between items-start">
                  <span className="text-xs text-gray-500 block mb-1">
                    سقف بودجه رفاهی مصوب
                  </span>
                  {effectiveWelfarePriceCap && (
                    <span className="text-[10px] text-gray-400">
                      سقف: {formatNumber(effectiveWelfarePriceCap)} ریال
                    </span>
                  )}
                </div>
                <div>
                  <div className={`text-lg font-bold ${isWelfareOverBudget ? 'text-red-700' : 'text-emerald-700'}`}>
                    {formatNumber(totalWelfareLive)} ریال
                  </div>
                  <div className="text-[11px] text-gray-500 mt-0.5 font-medium">
                    مجموع درصدها: {formatNumber(totalWelfarePercentLive)}٪
                  </div>
                </div>
                {isWelfareOverBudget && (
                  <span className="block text-[10px] text-red-600 font-bold mt-1">مازاد بر سقف بودجه اداره</span>
                )}
              </div>

              <div className="bg-gray-50 rounded-xl p-4 border border-gray-100 flex flex-col justify-center">
                <span className="text-xs text-gray-500 block mb-1">وضعیت رعایت سقف‌ها</span>
                {canSubmit ? (
                  <span className="inline-flex items-center gap-1 text-xs font-bold text-green-700">
                    <CheckCircle2 className="w-4 h-4 text-green-600" />
                    کلیه سقف‌ها رعایت شده است
                  </span>
                ) : (
                  <span className="inline-flex items-center gap-1 text-xs font-bold text-red-700">
                    <XCircle className="w-4 h-4 text-red-600" />
                    نیازمند اصلاح مقادیر مازاد
                  </span>
                )}
              </div>
            </div>
          )}
        </div>

        {/* Interactive Live Editable Table */}
        <div className="bg-white rounded-2xl border border-gray-200 shadow-sm overflow-hidden mb-6">
          <div className="p-4 border-b border-gray-200 flex flex-col sm:flex-row justify-between items-start sm:items-center gap-3 bg-gray-50/50">
            <div className="flex flex-wrap items-center gap-2.5 w-full sm:w-auto">
              <div className="relative w-full sm:w-72">
                <Search className="w-4 h-4 text-gray-400 absolute right-3 top-3" />
                <input
                  type="text"
                  placeholder="جستجو با شماره پرسنلی یا نام..."
                  value={searchTerm}
                  onChange={(e) => setSearchTerm(e.target.value)}
                  className="w-full pr-9 pl-3 py-1.5 text-xs bg-white border border-gray-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-primary-500"
                />
              </div>

              {/* Filter Tabs / Quick Toggle */}
              <div className="inline-flex rounded-lg border border-gray-200 bg-white p-0.5 text-xs shadow-2xs">
                <button
                  type="button"
                  onClick={() => setShowOnlyErrors(false)}
                  className={`px-3 py-1.5 rounded-md font-medium transition-colors ${
                    !showOnlyErrors
                      ? 'bg-primary-50 text-primary-700 font-bold'
                      : 'text-gray-600 hover:text-gray-900'
                  }`}
                >
                  همه پرسنل ({formatNumber(items.length)})
                </button>
                <button
                  type="button"
                  onClick={() => setShowOnlyErrors(true)}
                  className={`px-3 py-1.5 rounded-md font-medium transition-colors flex items-center gap-1.5 ${
                    showOnlyErrors
                      ? 'bg-rose-50 text-rose-700 font-bold'
                      : 'text-gray-600 hover:text-gray-900'
                  }`}
                >
                  <span>ردیف‌های دارای خطا</span>
                  {itemsWithError.length > 0 && (
                    <span className="px-1.5 py-0.2 rounded-full text-[10px] font-bold bg-rose-600 text-white">
                      {formatNumber(itemsWithError.length)}
                    </span>
                  )}
                </button>
              </div>
            </div>

            <span className="text-xs text-gray-500">
              تعداد ردیف‌ها: {formatNumber(filteredItems.length)} از {formatNumber(items.length)}
            </span>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-xs border-collapse text-right">
              <thead>
                <tr className="bg-primary-50/80 border-b border-gray-200 text-gray-700 font-bold">
                  <th className="px-3 py-3">شماره کارمند</th>
                  <th className="px-3 py-3">نام و رده شغلی</th>
                  <th className="px-3 py-3 text-center">نوع استخدام</th>
                  <th className="px-3 py-3 text-center">پست</th>
                  {!isBonus && (
                    <>
                      <th className="px-2 py-3 text-center">ساعت/نرخ پایه</th>
                      <th className="px-2 py-3 text-center bg-primary-100/60 font-black">
                        <div>ساعت اضافه کار نهایی</div>
                        <div className="text-[10px] font-normal text-primary-900 mt-0.5">
                          {rules.enableMinOvertimeThreshold
                            ? `(۰ یا ${formatNumber(rules.minOvertimeHoursThreshold)} به بالا)`
                            : '(۰ تا سقف مجاز)'}
                        </div>
                      </th>
                      <th className="px-2 py-3 text-center">رفاهی پایه (ریال)</th>
                      <th className="px-2 py-3 text-center bg-primary-100/60 font-black">
                        <div>درصد رفاهی نهایی (سقف {formatNumber(rules.maxWelfarePercentage)}٪)</div>
                        <div className="text-[10px] font-normal text-primary-900 mt-0.5">
                          {rules.enableMinWelfareThreshold
                            ? `(۰ یا ${formatNumber(rules.minWelfarePercentageThreshold)}٪ تا ${formatNumber(rules.maxWelfarePercentage)}٪)`
                            : `(۰ تا ${formatNumber(rules.maxWelfarePercentage)}٪)`}
                        </div>
                      </th>
                      <th className="px-3 py-3 text-left">مبلغ اضافه کار (ریال)</th>
                      <th className="px-3 py-3 text-left">مبلغ رفاهی (ریال)</th>
                    </>
                  )}
                  {isBonus && (
                    <>
                      <th className="px-3 py-3 text-center">رده و سقف مصوب</th>
                      <th className="px-3 py-3 text-left bg-purple-50 font-black">مبلغ پاداش نیم درصد (ریال)</th>
                    </>
                  )}
                  <th className="px-2 py-3 text-center">محروم</th>
                  <th className="px-3 py-3">توضیحات و دلایل اصلاح</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-gray-200">
                {filteredItems.map((item, idx) => {
                  const maxOt = item.isLaborPosition ? rules.maxOvertimeHoursLabor : rules.maxOvertimeHoursStandard
                  const isOtExceeded = item.adjustedOvertimeRate != null && item.adjustedOvertimeRate > maxOt
                  const isOtUnderMin =
                    rules.enableMinOvertimeThreshold &&
                    item.adjustedOvertimeRate != null &&
                    item.adjustedOvertimeRate > 0 &&
                    item.adjustedOvertimeRate < rules.minOvertimeHoursThreshold
                  const isOtNotInt =
                    rules.requireIntegerOvertime &&
                    item.adjustedOvertimeRate != null &&
                    !Number.isInteger(item.adjustedOvertimeRate)
                  const isOtInvalid = isOtExceeded || isOtUnderMin || isOtNotInt

                  const isWelfareExceeded = item.adjustedWelfareRate != null && item.adjustedWelfareRate > rules.maxWelfarePercentage
                  const isWelfareUnderMin =
                    rules.enableMinWelfareThreshold &&
                    item.adjustedWelfareRate != null &&
                    item.adjustedWelfareRate > 0 &&
                    item.adjustedWelfareRate < rules.minWelfarePercentageThreshold
                  const isWelfareInvalid = isWelfareExceeded || isWelfareUnderMin

                  const isBonusExceeded = isBonus && item.maxBonusLimit != null && ((item.adjustedBonusAmount ?? 0) > item.maxBonusLimit)
                  const hasRowError = isOtInvalid || isWelfareInvalid || isBonusExceeded

                  return (
                    <tr
                      key={item.id}
                      className={`${item.isExcluded ? 'bg-gray-100 text-gray-400' : hasRowError ? 'bg-rose-50/60 border-r-4 border-r-rose-500' : idx % 2 === 0 ? 'bg-white' : 'bg-gray-50/50'} hover:bg-primary-50/30 transition-colors`}
                    >
                      <td className="px-3 py-2 font-mono font-medium text-gray-900">
                        {item.personnelNumber}
                      </td>

                      <td className="px-3 py-2">
                        <div className="font-medium text-gray-900">{item.employeeName}</div>
                        {!isBonus && (
                          <div className="mt-0.5">
                            {item.isLaborPosition ? (
                              <span className="inline-block px-1.5 py-0.5 text-[10px] font-bold rounded bg-amber-100 text-amber-800">
                                مشاغل کارگری (سقف ۱۲۰ ساعت)
                              </span>
                            ) : (
                              <span className="inline-block px-1.5 py-0.5 text-[10px] font-medium rounded bg-slate-100 text-slate-600">
                                سایر کارکنان (سقف ۱۷۵ ساعت)
                              </span>
                            )}
                          </div>
                        )}
                      </td>

                      <td className="px-3 py-2 text-center whitespace-nowrap">
                        <span className="inline-block px-2.5 py-0.5 text-[11px] font-medium rounded-md bg-blue-50 text-blue-800 border border-blue-200/60">
                          {item.isLaborPosition ? 'مشاغل کارگری' : (item.employmentType || 'رسمی')}
                        </span>
                      </td>

                      <td className="px-3 py-2 text-center">
                        <span className="text-xs text-gray-800 font-semibold">
                          {item.positionTitle || 'حسابرس'}
                        </span>
                      </td>

                      {!isBonus && (
                        <>
                          <td className="px-2 py-2 text-center text-gray-500">
                            {formatNumber(item.initialOvertimeRate)}
                          </td>

                          <td className="px-2 py-2 text-center bg-primary-50/40">
                            {isReadOnly ? (
                              <span className={`font-bold ${isOtInvalid ? 'text-red-600' : 'text-primary-800'}`}>
                                {formatNumber(item.adjustedOvertimeRate)}
                              </span>
                            ) : (
                              <div className="flex flex-col items-center">
                                <input
                                  type="number"
                                  step="1"
                                  min="0"
                                  max={maxOt}
                                  disabled={item.isExcluded}
                                  placeholder="—"
                                  title={`حداکثر سقف مجاز: ${maxOt} ساعت`}
                                  value={item.adjustedOvertimeRate ?? ''}
                                  onChange={(e) =>
                                    handleRateChange(
                                      item.id,
                                      'adjustedOvertimeRate',
                                      e.target.value === '' ? null : parseFloat(e.target.value)
                                    )
                                  }
                                  className={`w-20 px-2 py-1 text-center font-bold text-xs bg-white border rounded focus:ring-2 focus:outline-none ${
                                    isOtInvalid
                                      ? 'border-red-500 bg-red-50 text-red-700 ring-2 ring-red-300'
                                      : 'border-primary-300 focus:ring-primary-500'
                                  }`}
                                />
                                {isOtExceeded && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5 whitespace-nowrap">
                                    حداکثر {formatNumber(maxOt)}
                                  </span>
                                )}
                                {isOtUnderMin && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5 whitespace-nowrap">
                                    ۰ یا حداقل {formatNumber(rules.minOvertimeHoursThreshold)}
                                  </span>
                                )}
                                {isOtNotInt && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5 whitespace-nowrap">
                                    عدد صحیح
                                  </span>
                                )}
                              </div>
                            )}
                          </td>

                          <td className="px-2 py-2 text-center text-gray-500">
                            {item.initialWelfareRate != null ? formatNumber(item.initialWelfareRate) : '—'}
                          </td>

                          <td className="px-2 py-2 text-center bg-primary-50/40">
                            {isReadOnly ? (
                              <span className={`font-bold ${isWelfareInvalid ? 'text-red-600' : 'text-primary-800'}`}>
                                {formatNumber(item.adjustedWelfareRate)}%
                              </span>
                            ) : (
                              <div className="flex flex-col items-center">
                                <input
                                  type="number"
                                  step="1"
                                  min="0"
                                  max={rules.maxWelfarePercentage}
                                  disabled={item.isExcluded}
                                  placeholder="—"
                                  title={`حداکثر سقف مجاز: ${formatNumber(rules.maxWelfarePercentage)}٪`}
                                  value={item.adjustedWelfareRate ?? ''}
                                  onChange={(e) =>
                                    handleRateChange(
                                      item.id,
                                      'adjustedWelfareRate',
                                      e.target.value === '' ? null : parseFloat(e.target.value)
                                    )
                                  }
                                  className={`w-16 px-2 py-1 text-center font-bold text-xs bg-white border rounded focus:ring-2 focus:outline-none ${
                                    isWelfareInvalid
                                      ? 'border-red-500 bg-red-50 text-red-700 ring-2 ring-red-300'
                                      : 'border-primary-300 focus:ring-primary-500'
                                  }`}
                                />
                                {isWelfareExceeded && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5 whitespace-nowrap">
                                    حداکثر {formatNumber(rules.maxWelfarePercentage)}٪
                                  </span>
                                )}
                                {isWelfareUnderMin && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5 whitespace-nowrap">
                                    ۰ یا حداقل {formatNumber(rules.minWelfarePercentageThreshold)}٪
                                  </span>
                                )}
                              </div>
                            )}
                          </td>

                          <td className="px-3 py-2 text-left font-semibold text-gray-900">
                            {formatNumber(item.calculatedOvertimeAmount || 0)}
                          </td>

                          <td className="px-3 py-2 text-left font-semibold text-gray-900">
                            {formatNumber(item.calculatedWelfareAmount || 0)}
                          </td>
                        </>
                      )}

                      {isBonus && (
                        <>
                          <td className="px-3 py-2 text-center">
                            <span className="inline-block px-2 py-0.5 text-[10px] font-medium rounded bg-purple-100 text-purple-800">
                              {item.positionTierDisplayName || 'سایر کارکنان'}
                            </span>
                            {item.maxBonusLimit && (
                              <div className="text-[10px] text-gray-500 mt-0.5">
                                سقف: {formatNumber(item.maxBonusLimit)} ریال
                              </div>
                            )}
                          </td>

                          <td className="px-3 py-2 text-left bg-purple-50/40">
                            {isReadOnly ? (
                              <span className={`font-bold ${isBonusExceeded ? 'text-red-600' : 'text-gray-900'}`}>
                                {formatNumber(item.adjustedBonusAmount ?? 0)}
                              </span>
                            ) : (
                              <div className="flex flex-col">
                                <input
                                  type="number"
                                  step="100000"
                                  min="0"
                                  max={item.maxBonusLimit ?? undefined}
                                  disabled={item.isExcluded}
                                  value={item.adjustedBonusAmount ?? 0}
                                  onChange={(e) =>
                                    handleRateChange(
                                      item.id,
                                      'adjustedBonusAmount',
                                      e.target.value === '' ? 0 : parseFloat(e.target.value)
                                    )
                                  }
                                  className={`w-32 px-2 py-1 text-left font-bold text-xs bg-white border rounded focus:ring-2 focus:outline-none ${
                                    isBonusExceeded
                                      ? 'border-red-500 bg-red-50 text-red-700 ring-2 ring-red-300'
                                      : 'border-purple-300 focus:ring-purple-500'
                                  }`}
                                />
                                {isBonusExceeded && (
                                  <span className="text-[10px] text-red-600 font-bold mt-0.5">
                                    بیش از سقف سمت ({formatNumber(item.maxBonusLimit)})
                                  </span>
                                )}
                              </div>
                            )}
                          </td>
                        </>
                      )}

                      <td className="px-2 py-2 text-center">
                        <input
                          type="checkbox"
                          disabled={isReadOnly}
                          checked={item.isExcluded}
                          onChange={(e) => handleRateChange(item.id, 'isExcluded', e.target.checked)}
                          className="rounded border-gray-300 text-primary-600 focus:ring-primary-500"
                        />
                      </td>

                      <td className="px-3 py-2">
                        {isReadOnly ? (
                          <span className="text-gray-600">{item.officerNotes || '—'}</span>
                        ) : (
                          <input
                            type="text"
                            placeholder="توضیح دلایل تغییر نرخ..."
                            value={item.officerNotes ?? ''}
                            onChange={(e) => handleRateChange(item.id, 'officerNotes', e.target.value)}
                            className="w-full px-2 py-1 text-xs border border-gray-200 rounded focus:ring-1 focus:ring-primary-500 focus:outline-none"
                          />
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </div>

        {/* Freshness Context Banner */}
        {(dept.cycleStatus === 'Finalized' || dept.cycleStatus === 'Archived') ? (
          <div className="mb-3 px-4 py-2.5 rounded-xl bg-gray-100 border border-gray-300 text-gray-700 text-xs flex items-center gap-2 font-medium">
            <AlertCircle className="w-4 h-4 text-gray-500 shrink-0" />
            <span>توجه: این کاربرگ مربوط به یک دوره قدیمی و نهایی‌شده ({dept.cycleTitle}) است و صرفاً جهت مشاهده آرشیو نمایش داده می‌شود.</span>
          </div>
        ) : !isReadOnly ? (
          <div className="mb-3 px-4 py-2.5 rounded-xl bg-blue-50 border border-blue-200 text-blue-900 text-xs flex items-center gap-2 font-bold">
            <span className="w-2 h-2 rounded-full bg-blue-600 animate-pulse shrink-0" />
            <span>این کاربرگ فعال ({dept.cycleTitle}) نیازمند تکمیل و ارسال نهایی است.</span>
          </div>
        ) : null}

        {/* Dynamic Role-Tree Mini Stepper */}
        {dept.workflowTrail && dept.workflowTrail.length > 0 && (
          <div className="bg-white rounded-2xl border border-gray-200 px-5 py-3.5 mb-4 shadow-2xs flex flex-wrap items-center gap-2">
            <span className="text-[11px] font-bold text-gray-500 ml-1">مسیر ارسال و تایید:</span>
            {dept.workflowTrail.map((step, idx) => (
              <div key={step.stepKey} className="flex items-center gap-2">
                <span
                  className={`px-2.5 py-1 rounded-lg text-[11px] font-bold border ${
                    step.state === 'completed'
                      ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
                      : step.state === 'current'
                      ? 'bg-primary-600 text-white border-primary-600 shadow-2xs'
                      : step.state === 'skipped'
                      ? 'bg-gray-100 text-gray-400 border-dashed border-gray-300 line-through'
                      : 'bg-gray-50 text-gray-600 border-gray-200'
                  }`}
                  title={step.state === 'skipped' ? 'این نقش در تنظیمات گردش کار غیرفعال (رد) شده است' : step.title}
                >
                  {step.title}
                  {step.state === 'skipped' && (
                    <span className="mr-1 text-[10px] font-normal no-underline">(رد)</span>
                  )}
                </span>
                {idx < dept.workflowTrail!.length - 1 && (
                  <span className="text-gray-300 text-xs">←</span>
                )}
              </div>
            ))}
            {user?.role === 'Admin' && (
              <div className="mr-auto flex items-center gap-3">
                <Link
                  href="/admin/payroll-rules"
                  className="text-[11px] font-bold text-emerald-700 hover:text-emerald-900 underline underline-offset-2"
                >
                  تنظیم قوانین
                </Link>
                <Link
                  href="/admin/payroll-workflow"
                  className="text-[11px] font-bold text-primary-600 hover:text-primary-800 underline underline-offset-2"
                >
                  پیکربندی مسیر نقش‌ها
                </Link>
              </div>
            )}
          </div>
        )}

        {/* Bottom Actions Toolbar */}
        <div className="bg-white rounded-2xl border border-gray-200 p-6 shadow-sm flex flex-col sm:flex-row justify-between items-center gap-4">
          <div className="w-full sm:w-1/2">
            <label className="block text-xs font-medium text-gray-700 mb-1">
              {dept.nextWorkflowStepTitle
                ? `یادداشت و توضیحات جهت ${dept.nextWorkflowStepTitle}`
                : 'یادداشت و توضیحات نهایی'}
            </label>
            <input
              type="text"
              disabled={isReadOnly}
              value={notes}
              onChange={(e) => {
                setNotes(e.target.value)
                setIsDirty(true)
              }}
              placeholder="توضیحات کلی در خصوص مبالغ این ماه..."
              className="w-full px-3 py-2 text-xs border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:outline-none"
            />
          </div>

          <div className="flex flex-col sm:flex-row items-end sm:items-center gap-3 w-full sm:w-auto justify-end">
            {!isReadOnly && (
              <>
                <button
                  onClick={handleSaveDraft}
                  disabled={saving || !isDirty}
                  className="px-4 py-2.5 bg-white border border-gray-300 hover:bg-gray-50 text-gray-700 rounded-lg text-xs font-bold flex items-center gap-2 shadow-sm transition-colors disabled:opacity-40"
                >
                  {saving ? <Loader2 className="w-4 h-4 animate-spin" /> : <Save className="w-4 h-4 text-amber-600" />}
                  ذخیره موقت پیش‌نویس
                </button>

                <div className="flex flex-col items-end">
                  <button
                    onClick={handleSubmitFinal}
                    disabled={submitting || !canSubmit}
                    className="px-6 py-2.5 bg-primary-600 hover:bg-primary-700 text-white rounded-lg text-xs font-bold flex items-center gap-2 shadow-sm transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
                    title={
                      !canSubmit
                        ? 'به دلیل تخطی از سقف‌های بودجه یا سقف‌های فردی غیرفعال است'
                        : dept.nextWorkflowStepTitle
                        ? `ارسال نهایی به ${dept.nextWorkflowStepTitle}`
                        : 'ثبت و تایید نهایی کاربرگ'
                    }
                  >
                    {submitting ? (
                      <Loader2 className="w-4 h-4 animate-spin" />
                    ) : (
                      <Send className="w-4 h-4" />
                    )}
                    {dept.nextWorkflowStepTitle
                      ? `ارسال نهایی به ${dept.nextWorkflowStepTitle}`
                      : 'ثبت و تایید نهایی کاربرگ'}
                  </button>
                  {!canSubmit && (
                    <span className="text-[10px] text-red-600 font-bold mt-1">
                      سقف‌های بودجه یا فردی رعایت نشده است
                    </span>
                  )}
                </div>
              </>
            )}

            {canReview && (dept.status === 'Submitted' || dept.status === 'DeputyApproved') && (
              <div className="flex items-center gap-2">
                <button
                  onClick={() => handleReview(true, dept.nextWorkflowStepKey ? 'Deputy' : 'Manager')}
                  disabled={reviewing}
                  className={`px-4 py-2.5 text-white rounded-lg text-xs font-bold flex items-center gap-2 shadow-sm transition-colors disabled:opacity-50 ${
                    dept.nextWorkflowStepTitle
                      ? 'bg-purple-600 hover:bg-purple-700'
                      : 'bg-emerald-600 hover:bg-emerald-700'
                  }`}
                  title={
                    dept.nextWorkflowStepTitle
                      ? `تایید و ارجاع به ${dept.nextWorkflowStepTitle}`
                      : 'تایید نهایی کاربرگ'
                  }
                >
                  {reviewing ? <Loader2 className="w-4 h-4 animate-spin" /> : <CheckCircle2 className="w-4 h-4" />}
                  {dept.nextWorkflowStepTitle
                    ? `تایید ${dept.currentWorkflowStepTitle || ''} و ارجاع به ${dept.nextWorkflowStepTitle}`
                    : `تایید نهایی (${dept.currentWorkflowStepTitle || 'مدیر'})`}
                </button>
                <button
                  onClick={() => setRejectModalOpen(true)}
                  disabled={reviewing}
                  className="px-4 py-2.5 bg-red-50 hover:bg-red-100 text-red-700 border border-red-200 rounded-lg text-xs font-bold flex items-center gap-2 transition-colors disabled:opacity-50"
                  title="عدم تایید و عودت جهت اصلاح"
                >
                  <XCircle className="w-4 h-4" />
                  عدم تایید و عودت جهت اصلاح
                </button>
              </div>
            )}

            {canReview && dept.status === 'Approved' && (
              <button
                onClick={() => setRejectModalOpen(true)}
                disabled={reviewing}
                className="px-4 py-2.5 bg-gray-50 hover:bg-red-50 text-gray-600 hover:text-red-700 border border-gray-300 hover:border-red-200 rounded-lg text-xs font-medium flex items-center gap-2 transition-colors disabled:opacity-50"
                title="عودت پرونده جهت اصلاح مجدد"
              >
                <XCircle className="w-4 h-4" />
                عودت پرونده جهت اصلاح مجدد
              </button>
            )}

            {isReadOnly && !canReview && (
              <span className="text-xs text-gray-500 italic">
                کاربرگ در حالت فقط خواندنی قرار دارد ({statusInfo.label}).
              </span>
            )}
          </div>
        </div>

        {/* Sticky Floating Bottom Bar on Violation */}
        {!isReadOnly && (hasBudgetViolation || individualValidationErrors.length > 0) && (
          <div className="fixed bottom-3 inset-x-3 sm:inset-x-8 max-w-7xl mx-auto z-40 bg-white/95 backdrop-blur-md border-2 border-rose-400 rounded-2xl p-3.5 shadow-2xl flex flex-col md:flex-row items-center justify-between gap-3 animate-in fade-in slide-in-from-bottom-3">
            <div className="flex flex-wrap items-center gap-2.5 w-full md:w-auto">
              <div className="flex items-center gap-2">
                <span className="w-2.5 h-2.5 rounded-full bg-rose-600 animate-ping" />
                <span className="text-xs font-black text-rose-900">وضعیت کاربرگ: نیازمند اصلاح مقادیر مازاد</span>
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                {isOvertimeOverBudget && (
                  <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-black bg-rose-100 text-rose-800 border border-rose-300">
                    اضافه کار: +{formatNumber(totalOvertimeLive - effectiveOvertimePriceCap!)} ریال
                  </span>
                )}
                {isWelfareOverBudget && (
                  <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-black bg-rose-100 text-rose-800 border border-rose-300">
                    رفاهی: +{formatNumber(totalWelfareLive - effectiveWelfarePriceCap!)} ریال
                  </span>
                )}
                {isBonusOverBudget && (
                  <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-black bg-purple-100 text-purple-800 border border-purple-300">
                    پاداش: +{formatNumber(totalBonusLive - dept.baseBonusCap!)} ریال
                  </span>
                )}
                {individualValidationErrors.length > 0 && (
                  <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-black bg-amber-100 text-amber-900 border border-amber-300">
                    {formatNumber(individualValidationErrors.length)} خطای فردی
                  </span>
                )}
              </div>
            </div>

            <div className="flex items-center gap-2 w-full md:w-auto justify-end">
              <button
                type="button"
                onClick={() => {
                  const el = document.getElementById('department-violations-banner')
                  el?.scrollIntoView({ behavior: 'smooth', block: 'center' })
                }}
                className="px-3 py-1.5 bg-rose-50 hover:bg-rose-100 text-rose-800 border border-rose-200 rounded-xl text-xs font-bold flex items-center gap-1.5 transition-colors"
              >
                <ArrowUp className="w-3.5 h-3.5" />
                مشاهده جزئیات خطاها
              </button>

              <button
                type="button"
                onClick={handleSubmitFinal}
                disabled={submitting || !canSubmit}
                className="px-5 py-2 bg-primary-600 hover:bg-primary-700 text-white rounded-xl text-xs font-bold flex items-center gap-1.5 shadow-sm transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
                title={!canSubmit ? 'به دلیل تخطی از سقف‌های بودجه یا سقف‌های فردی غیرفعال است' : 'ارسال نهایی به معاونت'}
              >
                {submitting ? <Loader2 className="w-4 h-4 animate-spin" /> : <Send className="w-4 h-4" />}
                {dept.nextWorkflowStepTitle
                  ? `ارسال نهایی به ${dept.nextWorkflowStepTitle}`
                  : 'ثبت و تایید نهایی'}
              </button>
            </div>
          </div>
        )}

        {/* Rejection Modal */}
        {rejectModalOpen && (
          <div className="fixed inset-0 bg-black/50 backdrop-blur-sm z-50 flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl max-w-lg w-full p-6 shadow-xl">
              <div className="flex justify-between items-center pb-3 border-b border-gray-200 mb-4">
                <h3 className="text-base font-bold text-gray-900 flex items-center gap-2">
                  <XCircle className="w-5 h-5 text-red-600" />
                  عدم تایید و عودت جهت اصلاح: {dept.departmentName}
                </h3>
                <button
                  onClick={() => setRejectModalOpen(false)}
                  className="text-gray-400 hover:text-gray-600 text-lg font-bold"
                >
                  ✕
                </button>
              </div>

              <form
                onSubmit={(e) => {
                  e.preventDefault()
                  if (!rejectionReason.trim()) {
                    alert('لطفاً دلیل عدم تایید را وارد نمایید.')
                    return
                  }
                  handleReview(false)
                }}
                className="space-y-4"
              >
                <p className="text-xs text-gray-500 leading-relaxed">
                  با ثبت عودت، کاربرگ به وضعیت «نیازمند اصلاح» تغییر یافته و رییس اداره می‌تواند پس از اعمال اصلاحات لازم، مجدداً آن را ارسال نماید.
                </p>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-1">
                    دلایل و توضیحات عدم تایید <span className="text-red-500">*</span>
                  </label>
                  <textarea
                    required
                    rows={4}
                    value={rejectionReason}
                    onChange={(e) => setRejectionReason(e.target.value)}
                    placeholder="مثال: سقف ساعت اضافه کار پرسنل واحد ... رعایت نشده است؛ لطفاً اصلاح گردد."
                    className="w-full border border-gray-300 rounded-lg p-3 text-sm focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                </div>

                <div className="flex justify-end gap-3 pt-3 border-t border-gray-200">
                  <button
                    type="button"
                    onClick={() => setRejectModalOpen(false)}
                    className="px-4 py-2 border border-gray-300 text-gray-700 rounded-lg hover:bg-gray-50 text-sm font-medium"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={reviewing}
                    className="px-5 py-2 bg-red-600 hover:bg-red-700 text-white rounded-lg text-sm font-medium flex items-center gap-2 shadow-sm disabled:opacity-50"
                  >
                    {reviewing ? <Loader2 className="w-4 h-4 animate-spin" /> : <XCircle className="w-4 h-4" />}
                    ثبت عودت به اداره
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
      </div>
    </ProtectedRoute>
  )
}
