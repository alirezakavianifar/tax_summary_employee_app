'use client'

import { useState, useEffect } from 'react'
import Link from 'next/link'
import { useParams, useRouter } from 'next/navigation'
import ProtectedRoute from '@/components/ProtectedRoute'
import { useAuth } from '@/contexts/AuthContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import {
  payrollCyclesApi,
  CYCLE_STATUS_LABELS,
  DEPT_STATUS_LABELS,
  type PayrollCycleDetailDto,
  type PayrollDepartmentEntrySummaryDto,
} from '@/lib/api/payrollCycles'
import { PROCESS_TYPE_LABELS } from '@/lib/api/payroll'
import { toPersianDigits } from '@/lib/jalali'
import SendToOfficesModal from '@/components/payroll/SendToOfficesModal'
import { IconTooltipAction } from '@/components/reporting/IconTooltipAction'
import {
  Calendar,
  Building2,
  Users,
  CheckCircle2,
  XCircle,
  AlertCircle,
  Download,
  Lock,
  ArrowRight,
  Loader2,
  ExternalLink,
  DollarSign,
  FileSpreadsheet,
  ShieldCheck,
  Send,
  Sliders,
  SlidersHorizontal,
  Edit3,
  Percent,
  Sparkles,
  Check,
  Shield,
  Table2,
  BarChart3,
  Wallet,
  Eye,
  EyeOff,
  Save,
  RotateCcw,
  X,
} from 'lucide-react'
import type { PayrollCycleTableConfigDto } from '@/lib/api/payrollCycles'

const DEFAULT_TABLE_CONFIG: PayrollCycleTableConfigDto = {
  columns: [
    { key: 'departmentName', label: 'نام اداره / کاربرگ', visible: true },
    { key: 'status', label: 'وضعیت', visible: true },
    { key: 'employeeCount', label: 'تعداد نفرات', visible: true },
    { key: 'baseBudgetCap', label: 'سقف اضافه کار (ریال)', visible: true },
    { key: 'baseWelfareCap', label: 'سقف رفاهی (ریال)', visible: true },
    { key: 'totalOvertime', label: 'جمع اضافه کار (ریال)', visible: true },
    { key: 'totalWelfare', label: 'جمع رفاهی (ریال)', visible: true },
    { key: 'totalBonus', label: 'جمع پاداش تخصیصی (ریال)', visible: true },
    { key: 'submissions', label: 'ارسال و تاییدات', visible: true },
    { key: 'actions', label: 'عملیات', visible: true },
  ],
  overtimeKpi: { label: 'اضافه کار', sourceColumn: 'totalOvertime' },
  welfareKpi: { label: 'رفاهی', sourceColumn: 'totalWelfare' },
}

const KPI_SOURCE_OPTIONS = [
  { value: 'totalOvertime', label: 'جمع اضافه کار (ریال)' },
  { value: 'totalWelfare', label: 'جمع رفاهی (ریال)' },
  { value: 'baseOvertimeCap', label: 'سقف اضافه کار (ریال)' },
  { value: 'baseWelfareCap', label: 'سقف رفاهی (ریال)' },
  { value: 'combinedOtWelfare', label: 'مجموع اضافه کار و رفاهی' },
]

function formatNumber(v: number | null | undefined): string {
  if (v == null) return '—'
  return v.toLocaleString('fa-IR')
}

export default function CycleDetailPage() {
  const { user } = useAuth()
  const { isActionVisible, isModuleVisible } = useMenuSettings()
  const params = useParams()
  const router = useRouter()
  const cycleId = params.id as string

  const [cycle, setCycle] = useState<PayrollCycleDetailDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [exporting, setExporting] = useState(false)
  const [finalizing, setFinalizing] = useState(false)
  const [sendingToOffices, setSendingToOffices] = useState(false)
  const [isSendConfirmOpen, setIsSendConfirmOpen] = useState(false)
  const [successBanner, setSuccessBanner] = useState<string | null>(null)
  const [tableConfig, setTableConfig] = useState<PayrollCycleTableConfigDto>(DEFAULT_TABLE_CONFIG)
  const [configDraft, setConfigDraft] = useState<PayrollCycleTableConfigDto>(DEFAULT_TABLE_CONFIG)
  const [isEditingColumns, setIsEditingColumns] = useState(false)
  const [savingTableConfig, setSavingTableConfig] = useState(false)

  // Adjust Total Amounts Modal state
  const [isAdjustTotalsOpen, setIsAdjustTotalsOpen] = useState(false)
  const [adjustActiveTab, setAdjustActiveTab] = useState<'overtime' | 'welfare' | 'both'>('both')
  const [targetOtInput, setTargetOtInput] = useState('')
  const [targetWfInput, setTargetWfInput] = useState('')
  const [otPercentInput, setOtPercentInput] = useState('')
  const [wfPercentInput, setWfPercentInput] = useState('')
  const [submittingAdjustTotals, setSubmittingAdjustTotals] = useState(false)

  // Tweak Department Values Modal state
  const [editingDept, setEditingDept] = useState<PayrollDepartmentEntrySummaryDto | null>(null)
  const [deptBaseCapInput, setDeptBaseCapInput] = useState('')
  const [deptOtInput, setDeptOtInput] = useState('')
  const [deptWfInput, setDeptWfInput] = useState('')
  const [submittingDeptTweak, setSubmittingDeptTweak] = useState(false)

  // Rejection modal state
  const [rejectingDept, setRejectingDept] = useState<PayrollDepartmentEntrySummaryDto | null>(null)
  const [rejectionReason, setRejectionReason] = useState('')
  const [submittingReview, setSubmittingReview] = useState(false)


  const loadCycle = async () => {
    setLoading(true)
    try {
      const data = await payrollCyclesApi.getCycleById(cycleId)
      setCycle(data)
    } catch (err: any) {
      setError(err?.response?.data?.error || err.message || 'خطا در دریافت اطلاعات دوره محاسبه')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    if (cycleId) {
      loadCycle()
    }
    payrollCyclesApi
      .getTableConfig()
      .then((cfg) => {
        if (cfg?.columns?.length) {
          // Ensure newly introduced default columns (e.g. baseWelfareCap) are present
          const mergedCols = [...cfg.columns]
          for (const defCol of DEFAULT_TABLE_CONFIG.columns) {
            if (!mergedCols.some((c) => c.key === defCol.key)) {
              mergedCols.push(defCol)
            }
          }
          const merged = { ...cfg, columns: mergedCols }
          setTableConfig(merged)
          setConfigDraft(merged)
        }
      })
      .catch(() => {})
  }, [cycleId])

  const getCol = (key: string) => {
    const active = isEditingColumns ? configDraft : tableConfig
    return (
      active.columns.find((c) => c.key === key) ||
      DEFAULT_TABLE_CONFIG.columns.find((c) => c.key === key)!
    )
  }

  const isColVisible = (key: string) => {
    if (key === 'departmentName' || key === 'actions') return true
    if (isEditingColumns) return true // show all while editing so hidden ones can be restored in place
    return getCol(key).visible
  }

  const updateColLabel = (key: string, label: string) => {
    setConfigDraft((prev) => ({
      ...prev,
      columns: prev.columns.map((c) => (c.key === key ? { ...c, label } : c)),
    }))
  }

  const toggleColVisible = (key: string) => {
    if (key === 'departmentName' || key === 'actions') return
    setConfigDraft((prev) => ({
      ...prev,
      columns: prev.columns.map((c) => (c.key === key ? { ...c, visible: !c.visible } : c)),
    }))
  }

  const handleSaveTableConfig = async () => {
    setSavingTableConfig(true)
    try {
      const saved = await payrollCyclesApi.saveTableConfig(configDraft)
      setTableConfig(saved)
      setConfigDraft(saved)
      setIsEditingColumns(false)
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ذخیره تنظیمات ستون‌ها')
    } finally {
      setSavingTableConfig(false)
    }
  }

  const computeKpiValue = (sourceColumn: string) => {
    const list = cycle?.departmentEntries ?? []
    switch (sourceColumn) {
      case 'totalOvertime':
        return list.reduce((s, d) => s + (d.totalOvertimeAmount || 0), 0)
      case 'totalWelfare':
        return list.reduce((s, d) => s + (d.totalWelfareAmount || 0), 0)
      case 'baseOvertimeCap':
        return list.reduce((s, d) => s + (d.baseOvertimeCap ?? 0), 0)
      case 'baseWelfareCap':
        return list.reduce((s, d) => s + (d.baseWelfareCap ?? 0), 0)
      case 'combinedOtWelfare':
        return list.reduce((s, d) => s + (d.totalOvertimeAmount || 0) + (d.totalWelfareAmount || 0), 0)
      default:
        return 0
    }
  }

  const handleExportMasterExcel = async (singleSheet = false) => {
    setExporting(true)
    try {
      const blob = await payrollCyclesApi.exportMasterExcel(cycleId, singleSheet)
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      const suffix = singleSheet ? 'تک_شیت' : 'چندبرگی'
      a.download = `payroll_master_${suffix}_${cycle?.title || 'cycle'}_${new Date().toISOString().slice(0, 10)}.xlsx`
      document.body.appendChild(a)
      a.click()
      window.URL.revokeObjectURL(url)
      document.body.removeChild(a)
    } catch (err: any) {
      alert('خطا در دریافت فایل اکسل تجمیعی: ' + (err.message || ''))
    } finally {
      setExporting(false)
    }
  }

  const handleExportPivotExcel = async () => {
    setExporting(true)
    try {
      const blob = await payrollCyclesApi.exportPivotExcel(cycleId)
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = `payroll_pivot_${cycle?.title || 'cycle'}_${new Date().toISOString().slice(0, 10)}.xlsx`
      document.body.appendChild(a)
      a.click()
      window.URL.revokeObjectURL(url)
      document.body.removeChild(a)
    } catch (err: any) {
      alert('خطا در دریافت فایل اکسل خلاصه / پیوت: ' + (err.message || ''))
    } finally {
      setExporting(false)
    }
  }

  const handleFinalizeCycle = async () => {
    if (!confirm('آیا از نهایی‌سازی و قفل این دوره محاسبه اطمینان دارید؟ پس از نهایی‌سازی امکان ویرایش توسط ادارات وجود نخواهد داشت.')) return

    setFinalizing(true)
    try {
      const updated = await payrollCyclesApi.finalizeCycle(cycleId)
      setCycle(updated)
      alert('دوره محاسبه با موفقیت نهایی و قفل گردید.')
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در نهایی‌سازی دوره')
    } finally {
      setFinalizing(false)
    }
  }

  const handleQuickApprove = async (deptId: string, stage: 'Deputy' | 'Manager' = 'Manager') => {
    const confirmMsg =
      stage === 'Deputy'
        ? 'آیا از تایید این کاربرگ در مرحله معاونت اداره و ارجاع به دفتر مدیریت اطمینان دارید؟'
        : 'آیا از تایید نهایی این کاربرگ توسط دفتر مدیریت اطمینان دارید؟'
    if (!confirm(confirmMsg)) return

    try {
      await payrollCyclesApi.reviewDepartment(deptId, { approve: true, reviewStage: stage })
      await loadCycle()
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در تایید اداره')
    }
  }

  const handleRejectSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!rejectingDept) return
    if (!rejectionReason.trim()) {
      alert('لطفاً دلیل عدم تایید را وارد کنید')
      return
    }

    setSubmittingReview(true)
    try {
      await payrollCyclesApi.reviewDepartment(rejectingDept.id, {
        approve: false,
        rejectionReason: rejectionReason.trim(),
      })
      setRejectingDept(null)
      setRejectionReason('')
      await loadCycle()
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در ثبت عدم تایید')
    } finally {
      setSubmittingReview(false)
    }
  }

  const isAdmin = user?.role === 'Admin'
  const isCreator = Boolean(cycle?.createdByUsername && user?.username && cycle.createdByUsername === user.username)
  const canManageCycles =
    isAdmin ||
    isCreator ||
    isActionVisible('action_payroll_create_cycle', 'module_payroll') ||
    isActionVisible('/payroll/cycles/create', 'module_payroll')
  const isDraft = cycle?.status === 'Draft'
  const canTweak = canManageCycles && (isDraft || isAdmin)
  const canExportMasterMulti = isAdmin || isActionVisible('action_payroll_export_master_multi', 'module_payroll')
  const canExportMasterSingle = isAdmin || isActionVisible('action_payroll_export_master_single', 'module_payroll')
  const canExportMasterPivot = isAdmin || isActionVisible('action_payroll_export_master_pivot', 'module_payroll')

  const canReview =
    user?.role === 'Admin' ||
    user?.role === 'Manager' ||
    user?.role === 'OfficeHead' ||
    user?.role === 'GroupHead' ||
    user?.role === 'Expert'

  if (loading) {
    return (
      <ProtectedRoute>
        <div className="flex justify-center items-center min-h-[60vh]">
          <Loader2 className="w-8 h-8 text-primary-600 animate-spin" />
        </div>
      </ProtectedRoute>
    )
  }

  if (!cycle) {
    return (
      <ProtectedRoute>
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12 text-center">
          <AlertCircle className="w-12 h-12 text-red-500 mx-auto mb-3" />
          <h2 className="text-xl font-bold text-gray-900 mb-2">دوره محاسبه یافت نشد</h2>
          <Link href="/payroll/cycles" className="text-primary-600 hover:underline text-sm">
            بازگشت به فهرست دوره‌ها
          </Link>
        </div>
      </ProtectedRoute>
    )
  }

  // If the cycle is Draft and the user cannot manage cycles / is not the creator, hide the cycle details
  if (isDraft && !canManageCycles) {
    return (
      <ProtectedRoute>
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-12 text-center">
          <AlertCircle className="w-12 h-12 text-amber-500 mx-auto mb-3" />
          <h2 className="text-xl font-bold text-gray-900 mb-2">دوره محاسبه در مرحله پیش‌نویس است</h2>
          <p className="text-sm text-gray-500 mb-4">
            این دوره در مرحله پیش‌نویس است و هنوز توسط ایجادکننده یا مدیر ارشد به ادارات ارسال نشده است.
          </p>
          <Link href="/payroll/cycles" className="text-primary-600 hover:underline text-sm font-medium">
            بازگشت به فهرست دوره‌ها
          </Link>
        </div>
      </ProtectedRoute>
    )
  }

  const statusInfo = CYCLE_STATUS_LABELS[cycle.status] || {
    label: cycle.status,
    color: 'bg-gray-100 text-gray-800 border-gray-200',
  }

  const isBonus = cycle.processType === 'HalfPercentBonus'
  const totalDepts = cycle.departmentEntries.length
  const submittedDepts = cycle.departmentEntries.filter(
    (d) => d.status === 'Submitted' || d.status === 'DeputyApproved' || d.status === 'Approved'
  ).length
  const deputyApprovedDepts = cycle.departmentEntries.filter((d) => d.status === 'DeputyApproved').length
  const approvedDepts = cycle.departmentEntries.filter((d) => d.status === 'Approved').length
  const totalEmployees = cycle.departmentEntries.reduce((sum, d) => sum + d.employeeCount, 0)
  const totalOvertime = cycle.departmentEntries.reduce((sum, d) => sum + d.totalOvertimeAmount, 0)
  const totalWelfare = cycle.departmentEntries.reduce((sum, d) => sum + d.totalWelfareAmount, 0)
  const totalOvertimeCap = Math.round(
    cycle.departmentEntries.reduce((sum, d) => sum + (d.baseOvertimeCap ?? 0), 0)
  )
  const totalWelfareCap = Math.round(
    cycle.departmentEntries.reduce((sum, d) => sum + (d.baseWelfareCap ?? 0), 0)
  )
  const totalBonus = cycle.departmentEntries.reduce((sum, d) => sum + (d.totalBonusAmount || 0), 0)
  const totalBonusCap = cycle.departmentEntries.reduce((sum, d) => sum + (d.baseBonusCap ?? 0), 0)

  const handleConfirmSendToOffices = async () => {
    if (!cycle) return

    setSendingToOffices(true)
    try {
      const updated = await payrollCyclesApi.sendToOffices(cycleId)
      setCycle(updated)
      setIsSendConfirmOpen(false)
      setSuccessBanner(
        'دوره محاسبه با موفقیت به کلیه ادارات ارسال گردید و وضعیت آن به «در حال دریافت اطلاعات ادارات» تغییر یافت.'
      )
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ارسال دوره به ادارات')
    } finally {
      setSendingToOffices(false)
    }
  }

  const openAdjustTotalsModal = (tab: 'overtime' | 'welfare' | 'both' = 'both') => {
    setAdjustActiveTab(tab)
    setTargetOtInput(totalOvertimeCap > 0 ? totalOvertimeCap.toString() : '')
    setTargetWfInput(totalWelfareCap > 0 ? totalWelfareCap.toString() : '')
    setOtPercentInput('')
    setWfPercentInput('')
    setIsAdjustTotalsOpen(true)
  }

  const handleAdjustTotalsSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setSubmittingAdjustTotals(true)
    try {
      const rawOt = targetOtInput.replace(/,/g, '').trim()
      const rawWf = targetWfInput.replace(/,/g, '').trim()
      const parsedOt = rawOt ? parseInt(rawOt, 10) : null
      const parsedWf = rawWf ? parseInt(rawWf, 10) : null
      const parsedOtPct = otPercentInput.trim() ? parseFloat(otPercentInput) : null
      const parsedWfPct = wfPercentInput.trim() ? parseFloat(wfPercentInput) : null

      const updated = await payrollCyclesApi.adjustCycleTotals(cycleId, {
        targetTotalOvertimeAmount: (adjustActiveTab === 'overtime' || adjustActiveTab === 'both') ? parsedOt : null,
        targetTotalWelfareAmount: (adjustActiveTab === 'welfare' || adjustActiveTab === 'both') ? parsedWf : null,
        overtimeAdjustmentPercentage: (adjustActiveTab === 'overtime' || adjustActiveTab === 'both') ? parsedOtPct : null,
        welfareAdjustmentPercentage: (adjustActiveTab === 'welfare' || adjustActiveTab === 'both') ? parsedWfPct : null,
      })
      setCycle(updated)
      setIsAdjustTotalsOpen(false)
      alert('مبالغ کل دوره با موفقیت تعدیل و در کلیه ادارات بازتوزیع گردید.')
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در تعدیل مبالغ کل دوره')
    } finally {
      setSubmittingAdjustTotals(false)
    }
  }

  const openDeptEditModal = (dept: PayrollDepartmentEntrySummaryDto) => {
    setEditingDept(dept)
    setDeptBaseCapInput(dept.baseOvertimeCap ? dept.baseOvertimeCap.toString() : '')
    setDeptOtInput(dept.totalOvertimeAmount ? dept.totalOvertimeAmount.toString() : '')
    setDeptWfInput(dept.totalWelfareAmount ? dept.totalWelfareAmount.toString() : '')
  }

  const handleDeptTweakSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!editingDept) return

    setSubmittingDeptTweak(true)
    try {
      const rawBase = deptBaseCapInput.replace(/,/g, '').trim()
      const rawOt = deptOtInput.replace(/,/g, '').trim()
      const rawWf = deptWfInput.replace(/,/g, '').trim()

      const baseCap = rawBase ? parseFloat(rawBase) : null
      const otAmount = rawOt ? parseInt(rawOt, 10) : null
      const wfAmount = rawWf ? parseInt(rawWf, 10) : null

      await payrollCyclesApi.tweakDepartmentValues(editingDept.id, {
        baseOvertimeCap: baseCap,
        baseWelfareCap: baseCap,
        totalOvertimeAmount: otAmount,
        totalWelfareAmount: wfAmount,
      })
      await loadCycle()
      setEditingDept(null)
      alert('مقادیر اداره با موفقیت ذخیره شد.')
    } catch (err: any) {
      alert(err?.response?.data?.error || err.message || 'خطا در ویرایش مقادیر اداره')
    } finally {
      setSubmittingDeptTweak(false)
    }
  }


  return (
    <ProtectedRoute>
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-4">
        {/* Breadcrumb / Top bar */}
        <div className="flex items-center gap-2 text-xs text-gray-500 mb-2.5">
          <Link href="/payroll/cycles" className="hover:text-primary-600 flex items-center gap-1">
            <ArrowRight className="w-3.5 h-3.5" />
            فهرست دوره‌های محاسبه
          </Link>
          <span>/</span>
          <span className="text-gray-900 font-medium truncate">{cycle.title}</span>
        </div>

        {/* Success Banner Notification */}
        {successBanner && (
          <div className="bg-emerald-50 border border-emerald-200 text-emerald-900 rounded-2xl p-4 mb-6 shadow-sm flex items-center justify-between animate-in fade-in slide-in-from-top-2">
            <div className="flex items-center gap-3">
              <div className="w-9 h-9 rounded-xl bg-emerald-600 text-white flex items-center justify-center flex-shrink-0 shadow-sm">
                <CheckCircle2 className="w-5 h-5" />
              </div>
              <div>
                <h4 className="text-sm font-bold text-emerald-950">ارسال با موفقیت انجام شد</h4>
                <p className="text-xs text-emerald-800 mt-0.5">{successBanner}</p>
              </div>
            </div>
            <button
              onClick={() => setSuccessBanner(null)}
              className="text-emerald-700 hover:text-emerald-900 text-xs font-semibold px-2.5 py-1.5 rounded-lg hover:bg-emerald-100 transition-colors"
            >
              متوجه شدم
            </button>
          </div>
        )}

        {/* Pre-Distribution Draft Alert Banner */}
        {isDraft && (
          <div className="bg-gradient-to-r from-amber-50 to-orange-50 border border-amber-200 rounded-2xl p-5 mb-6 shadow-2xs flex flex-col md:flex-row items-start md:items-center justify-between gap-4">
            <div className="flex items-start sm:items-center gap-3.5">
              <div className="w-11 h-11 rounded-xl bg-amber-100 text-amber-700 flex items-center justify-center flex-shrink-0 border border-amber-200/60 shadow-2xs">
                <Sliders className="w-5 h-5" />
              </div>
              <div>
                <div className="flex items-center gap-2">
                  <h2 className="text-sm font-bold text-amber-900">
                    وضعیت پیش‌نویس (آماده‌سازی و تنظیم اولیه مقادیر قبل از ارسال به ادارات)
                  </h2>
                  <span className="text-[11px] font-semibold bg-amber-200/80 text-amber-800 px-2 py-0.5 rounded-md">
                    عدم دسترسی ادارات
                  </span>
                </div>
                <p className="text-xs text-amber-800 mt-1 leading-relaxed max-w-3xl">
                  این دوره در مرحله پیش‌نویس است و هنوز در دسترس ادارات قرار نگرفته است. شما به عنوان ایجادکننده دوره می‌توانید مبالغ کل اضافه کار و رفاهی را از کارت‌های خلاصه، یا مقادیر هر اداره را در جدول زیر تنظیم نمایید. پس از نهایی‌سازی ارقام، بر روی «ارسال به ادارات» کلیک کنید.
                </p>
              </div>
            </div>

            {canManageCycles && (
              <div className="flex items-center gap-2 w-full md:w-auto justify-end">
                <button
                  onClick={() => openAdjustTotalsModal('both')}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold text-amber-800 bg-white hover:bg-amber-100/60 border border-amber-300 shadow-2xs transition-colors"
                >
                  <SlidersHorizontal className="w-3.5 h-3.5 text-amber-700" />
                  تعدیل مبالغ کل دوره
                </button>
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="ارسال به ادارات"
                  onClick={() => setIsSendConfirmOpen(true)}
                  disabled={sendingToOffices}
                  className="bg-primary-600 hover:bg-primary-700 text-white shadow-sm disabled:opacity-50"
                >
                  {sendingToOffices ? <Loader2 className="w-4 h-4 animate-spin" /> : <Send className="w-4 h-4" />}
                </IconTooltipAction>
              </div>
            )}
          </div>
        )}

        {/* Compact Main Header & Inline KPI Strip */}
        <div className="bg-white rounded-xl border border-gray-200 px-4 py-3 shadow-xs mb-4">
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-2.5 pb-2.5 border-b border-gray-100">
            <div className="min-w-0">
              <div className="flex items-center gap-2 flex-wrap">
                <h1 className="text-lg sm:text-xl font-bold text-gray-900 truncate">{cycle.title}</h1>
                <span className="text-[11px] font-semibold text-primary-700 bg-primary-50 px-2 py-0.5 rounded whitespace-nowrap">
                  {PROCESS_TYPE_LABELS[cycle.processType] || cycle.processType}
                </span>
                <span className={`text-[11px] font-medium px-2.5 py-0.5 rounded-full border whitespace-nowrap ${statusInfo.color}`}>
                  {statusInfo.label}
                </span>
              </div>
              <p className="text-[11px] text-gray-500 mt-1 flex flex-wrap items-center gap-x-2.5 gap-y-0.5">
                <span>دوره مالی: {formatNumber(cycle.fiscalMonth)} / {toPersianDigits(cycle.fiscalYear)}</span>
                <span>|</span>
                <span>ایجادکننده: {cycle.createdByUsername}</span>
                <span>|</span>
                <span>تاریخ ایجاد: {new Date(cycle.createdAt).toLocaleDateString('fa-IR')}</span>
                {cycle.deadline && (
                  <>
                    <span>|</span>
                    <span className="text-amber-700 font-semibold bg-amber-50 px-1.5 py-0.2 rounded border border-amber-200 text-[11px]">
                      مهلت ارسال: {new Date(cycle.deadline).toLocaleDateString('fa-IR')}
                    </span>
                  </>
                )}
              </p>
            </div>

            {/* Action buttons — single crisp horizontal row */}
            <div className="flex flex-wrap lg:flex-nowrap items-center gap-1.5 shrink-0">
              {isDraft && canManageCycles && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="ارسال به ادارات"
                  onClick={() => setIsSendConfirmOpen(true)}
                  disabled={sendingToOffices}
                  className="bg-primary-600 hover:bg-primary-700 text-white shadow-xs disabled:opacity-50"
                >
                  {sendingToOffices ? <Loader2 className="w-4 h-4 animate-spin" /> : <Send className="w-4 h-4" />}
                </IconTooltipAction>
              )}

              {canTweak && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="تعدیل مبالغ کل دوره"
                  onClick={() => openAdjustTotalsModal('both')}
                  className="bg-amber-50 hover:bg-amber-100 text-amber-700 border border-amber-300"
                >
                  <SlidersHorizontal className="w-4 h-4" />
                </IconTooltipAction>
              )}

              {canExportMasterMulti && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="دانلود اکسل چندبرگی (هر اداره یک شیت)"
                  onClick={() => handleExportMasterExcel(false)}
                  disabled={exporting}
                  className="bg-emerald-600 hover:bg-emerald-700 text-white shadow-xs"
                >
                  {exporting ? <Loader2 className="w-4 h-4 animate-spin" /> : <FileSpreadsheet className="w-4 h-4" />}
                </IconTooltipAction>
              )}

              {canExportMasterSingle && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="دانلود اکسل تک‌شیت (همه ادارات در یک شیت)"
                  onClick={() => handleExportMasterExcel(true)}
                  disabled={exporting}
                  className="bg-teal-50 hover:bg-teal-100 text-teal-700 border border-teal-300"
                >
                  {exporting ? <Loader2 className="w-4 h-4 animate-spin" /> : <Table2 className="w-4 h-4" />}
                </IconTooltipAction>
              )}

              {canExportMasterPivot && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  label="دانلود اکسل خلاصه / پیوت (گروه‌بندی‌شده به تفکیک اداره)"
                  onClick={handleExportPivotExcel}
                  disabled={exporting}
                  className="bg-indigo-50 hover:bg-indigo-100 text-indigo-700 border border-indigo-300"
                >
                  {exporting ? <Loader2 className="w-4 h-4 animate-spin" /> : <BarChart3 className="w-4 h-4" />}
                </IconTooltipAction>
              )}

              {isAdmin && (
                <IconTooltipAction
                  size="md"
                  tooltipPlacement="bottom"
                  href="/admin/menu-settings?highlight=action_payroll_export_master_multi"
                  label="تنظیم دسترسی نقش‌ها به دکمه‌های اکسل"
                  className="bg-purple-50 hover:bg-purple-100 text-purple-700 border border-purple-200"
                >
                  <Shield className="w-4 h-4" />
                </IconTooltipAction>
              )}

              {canManageCycles && !isDraft && cycle.status !== 'Finalized' && (
                <button
                  onClick={handleFinalizeCycle}
                  disabled={finalizing}
                  className="inline-flex items-center gap-1.5 bg-primary-600 hover:bg-primary-700 text-white px-3 py-1.5 rounded-lg font-medium shadow-xs transition-colors text-xs whitespace-nowrap disabled:opacity-50"
                >
                  {finalizing ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Lock className="w-3.5 h-3.5" />}
                  نهایی‌سازی دوره
                </button>
              )}
            </div>
          </div>

          {/* Inline KPI Summary Strip */}
          <div className="pt-2.5 flex flex-wrap items-center justify-between gap-x-5 gap-y-1.5 text-xs">
            <div className="flex items-center gap-1.5">
              <Building2 className="w-3.5 h-3.5 text-primary-600" />
              <span className="text-gray-500">ادارات:</span>
              <strong className="text-gray-900 font-bold">{formatNumber(totalDepts)}</strong>
              <span className="text-emerald-600 font-medium">
                ({formatNumber(approvedDepts)} تایید نهایی / {formatNumber(deputyApprovedDepts)} معاونت)
              </span>
            </div>

            <div className="hidden sm:block h-4 w-px bg-gray-200" />

            <div className="flex items-center gap-1.5">
              <Users className="w-3.5 h-3.5 text-primary-600" />
              <span className="text-gray-500">کارکنان:</span>
              <strong className="text-gray-900 font-bold">{formatNumber(totalEmployees)} نفر</strong>
            </div>

            <div className="hidden sm:block h-4 w-px bg-gray-200" />

            {isBonus ? (
              <>
                <div className="flex items-center gap-1.5">
                  <DollarSign className="w-3.5 h-3.5 text-purple-600" />
                  <span className="text-purple-700 font-medium">پاداش نیم درصد:</span>
                  <strong className="text-purple-900 font-bold">{formatNumber(totalBonus)} ریال</strong>
                </div>

                <div className="hidden sm:block h-4 w-px bg-gray-200" />

                <div className="flex items-center gap-1.5">
                  <Wallet className="w-3.5 h-3.5 text-indigo-600" />
                  <span className="text-indigo-700 font-medium">جمع سقف بودجه:</span>
                  <strong className="text-indigo-900 font-bold">{formatNumber(totalBonusCap)} ریال</strong>
                </div>
              </>
            ) : (
              <>
                <div className="flex items-center gap-1.5">
                  <Wallet className="w-3.5 h-3.5 text-indigo-600" />
                  <span className="text-indigo-700 font-medium">
                    {getCol('baseBudgetCap').label.replace(/\s*\(ریال\)\s*$/, '')}:
                  </span>
                  <strong className="text-indigo-900 font-bold">
                    {formatNumber(Math.round(computeKpiValue('baseOvertimeCap')))} ریال
                  </strong>
                </div>

                <div className="hidden sm:block h-4 w-px bg-gray-200" />

                <div className="flex items-center gap-1.5">
                  <Wallet className="w-3.5 h-3.5 text-teal-600" />
                  <span className="text-teal-700 font-medium">
                    {getCol('baseWelfareCap').label.replace(/\s*\(ریال\)\s*$/, '')}:
                  </span>
                  <strong className="text-teal-900 font-bold">
                    {formatNumber(Math.round(computeKpiValue('baseWelfareCap')))} ریال
                  </strong>
                </div>

                <div className="hidden sm:block h-4 w-px bg-gray-200" />

                <div className="flex items-center gap-1.5">
                  <DollarSign className="w-3.5 h-3.5 text-primary-600" />
                  <span className="text-gray-500">{tableConfig.overtimeKpi.label}:</span>
                  <strong className="text-gray-900 font-bold">
                    {formatNumber(computeKpiValue(tableConfig.overtimeKpi.sourceColumn))} ریال
                  </strong>
                  {canTweak && (
                    <button
                      onClick={() => openAdjustTotalsModal('overtime')}
                      className="text-[10px] font-semibold text-primary-700 hover:text-primary-900 bg-primary-50 hover:bg-primary-100 border border-primary-200 px-1.5 py-0.5 rounded inline-flex items-center gap-0.5 transition-colors"
                      title="ویرایش و تعدیل مبلغ کل"
                    >
                      <Edit3 className="w-2.5 h-2.5" />
                      تعدیل
                    </button>
                  )}
                </div>

                <div className="hidden sm:block h-4 w-px bg-gray-200" />

                <div className="flex items-center gap-1.5">
                  <DollarSign className="w-3.5 h-3.5 text-emerald-600" />
                  <span className="text-gray-500">{tableConfig.welfareKpi.label}:</span>
                  <strong className="text-gray-900 font-bold">
                    {formatNumber(computeKpiValue(tableConfig.welfareKpi.sourceColumn))} ریال
                  </strong>
                  {canTweak && (
                    <button
                      onClick={() => openAdjustTotalsModal('welfare')}
                      className="text-[10px] font-semibold text-primary-700 hover:text-primary-900 bg-primary-50 hover:bg-primary-100 border border-primary-200 px-1.5 py-0.5 rounded inline-flex items-center gap-0.5 transition-colors"
                      title="ویرایش و تعدیل مبلغ کل"
                    >
                      <Edit3 className="w-2.5 h-2.5" />
                      تعدیل
                    </button>
                  )}
                </div>
              </>
            )}
          </div>
        </div>


        {/* Department Submissions Table */}
        <div className="bg-white rounded-xl border border-gray-200 shadow-xs overflow-hidden">
          <div className="px-4 py-3 border-b border-gray-200 flex flex-col sm:flex-row justify-between items-start sm:items-center gap-2.5">
            <div>
              <div className="flex items-center gap-2">
                <h2 className="text-base font-bold text-gray-900 flex items-center gap-2">
                  <Building2 className="w-4 h-4 text-primary-600" />
                  کاربرگ‌ها و وضعیت ارسال ادارات
                </h2>
              </div>
              <p className="text-xs text-gray-500">
                برای بازبینی ریز اقلام یا تایید نهایی، بر روی نام هر اداره یا دکمه بازبینی کلیک کنید.
              </p>
            </div>

            {/* Office Scope Indicator + In-Place Column Config Toggle */}
            <div className="flex items-center gap-2">
              {isAdmin && (
                <IconTooltipAction
                  size="sm"
                  tooltipPlacement="bottom"
                  label={isEditingColumns ? 'بستن ویرایش ستون‌ها' : 'تنظیم نام، نمایش و منبع شاخص‌های جدول'}
                  onClick={() => {
                    if (isEditingColumns) {
                      setConfigDraft(tableConfig)
                      setIsEditingColumns(false)
                    } else {
                      setConfigDraft(tableConfig)
                      setIsEditingColumns(true)
                    }
                  }}
                  className={
                    isEditingColumns
                      ? 'bg-primary-600 text-white border border-primary-600'
                      : 'bg-white text-gray-600 hover:bg-primary-50 hover:text-primary-700 border border-gray-300'
                  }
                >
                  <SlidersHorizontal className="w-3.5 h-3.5" />
                </IconTooltipAction>
              )}
              {user?.role === 'Admin' ? (
                <span className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold bg-emerald-50 text-emerald-800 border border-emerald-200 shadow-2xs">
                  <ShieldCheck className="w-3.5 h-3.5 text-emerald-600" />
                  دسترسی مدیر ارشد (مشاهده تمامی ادارات استان)
                </span>
              ) : (
                <span className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold bg-blue-50 text-blue-800 border border-blue-200 shadow-2xs">
                  <Building2 className="w-3.5 h-3.5 text-blue-600" />
                  نمایش ادارات منتسب به شما ({formatNumber(cycle.departmentEntries.length)} اداره مجاز)
                </span>
              )}
            </div>
          </div>

          {/* Inline KPI Source-Column Binding Bar (Admin Edit Mode) */}
          {isAdmin && isEditingColumns && (
            <div className="px-4 py-2.5 bg-primary-50/70 border-b border-primary-200 flex flex-wrap items-center justify-between gap-3 text-xs">
              <div className="flex flex-wrap items-center gap-3">
                {!isBonus && (
                  <>
                    <div className="flex items-center gap-1.5">
                      <span className="font-bold text-primary-900">شاخص ۱:</span>
                      <input
                        type="text"
                        value={configDraft.overtimeKpi.label}
                        onChange={(e) =>
                          setConfigDraft((p) => ({
                            ...p,
                            overtimeKpi: { ...p.overtimeKpi, label: e.target.value },
                          }))
                        }
                        className="w-24 px-2 py-1 rounded border border-primary-300 bg-white text-xs font-bold"
                      />
                      <select
                        value={configDraft.overtimeKpi.sourceColumn}
                        onChange={(e) =>
                          setConfigDraft((p) => ({
                            ...p,
                            overtimeKpi: { ...p.overtimeKpi, sourceColumn: e.target.value },
                          }))
                        }
                        className="px-2 py-1 rounded border border-primary-300 bg-white text-xs"
                      >
                        {KPI_SOURCE_OPTIONS.map((o) => (
                          <option key={o.value} value={o.value}>
                            {o.label}
                          </option>
                        ))}
                      </select>
                    </div>

                    <div className="flex items-center gap-1.5">
                      <span className="font-bold text-emerald-900">شاخص ۲:</span>
                      <input
                        type="text"
                        value={configDraft.welfareKpi.label}
                        onChange={(e) =>
                          setConfigDraft((p) => ({
                            ...p,
                            welfareKpi: { ...p.welfareKpi, label: e.target.value },
                          }))
                        }
                        className="w-24 px-2 py-1 rounded border border-emerald-300 bg-white text-xs font-bold"
                      />
                      <select
                        value={configDraft.welfareKpi.sourceColumn}
                        onChange={(e) =>
                          setConfigDraft((p) => ({
                            ...p,
                            welfareKpi: { ...p.welfareKpi, sourceColumn: e.target.value },
                          }))
                        }
                        className="px-2 py-1 rounded border border-emerald-300 bg-white text-xs"
                      >
                        {KPI_SOURCE_OPTIONS.map((o) => (
                          <option key={o.value} value={o.value}>
                            {o.label}
                          </option>
                        ))}
                      </select>
                    </div>
                  </>
                )}
                <span className="text-[11px] text-primary-800">
                  نام هر ستون و آیکون چشم را مستقیماً در سرستون جدول ویرایش کنید.
                </span>
              </div>

              <div className="flex items-center gap-1.5 shrink-0">
                <button
                  type="button"
                  onClick={() => setConfigDraft(DEFAULT_TABLE_CONFIG)}
                  className="px-2.5 py-1 rounded-lg bg-white border border-gray-300 text-gray-700 hover:bg-gray-50 font-bold inline-flex items-center gap-1"
                >
                  <RotateCcw className="w-3 h-3" />
                  پیش‌فرض
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setConfigDraft(tableConfig)
                    setIsEditingColumns(false)
                  }}
                  className="px-2.5 py-1 rounded-lg bg-white border border-gray-300 text-gray-700 hover:bg-gray-50 font-bold inline-flex items-center gap-1"
                >
                  <X className="w-3 h-3" />
                  انصراف
                </button>
                <button
                  type="button"
                  disabled={savingTableConfig}
                  onClick={handleSaveTableConfig}
                  className="px-3 py-1 rounded-lg bg-primary-600 hover:bg-primary-700 text-white font-bold inline-flex items-center gap-1 disabled:opacity-50"
                >
                  {savingTableConfig ? <Loader2 className="w-3 h-3 animate-spin" /> : <Save className="w-3 h-3" />}
                  ذخیره
                </button>
              </div>
            </div>
          )}

          {cycle.departmentEntries.length === 0 ? (
            <div className="p-12 text-center bg-gray-50/50">
              <div className="w-14 h-14 bg-amber-50 text-amber-600 rounded-2xl flex items-center justify-center mx-auto mb-3 border border-amber-200">
                <AlertCircle className="w-7 h-7" />
              </div>
              <h3 className="text-sm font-bold text-gray-800 mb-1.5">
                هیچ کاربرگی برای ادارات منتسب به شما در این دوره یافت نشد
              </h3>
              <p className="text-xs text-gray-500 max-w-md mx-auto mb-5 leading-relaxed">
                {user?.role === 'Admin'
                  ? 'هنوز هیچ کاربرگ اداره‌ای در این دوره ثبت یا بارگذاری نشده است.'
                  : 'حساب کاربری شما به هیچ‌کدام از ادارات تعریف شده در این دوره تخصیص داده نشده است یا هنوز کاربرگی برای اداره شما ایجاد نشده است. جهت بررسی دسترسی، با مدیر ارشد سامانه تماس حاصل فرمایید.'}
              </p>
              <Link
                href="/payroll/cycles"
                className="inline-flex items-center gap-1.5 text-xs font-medium text-primary-600 hover:text-primary-800 hover:underline"
              >
                <ArrowRight className="w-4 h-4" />
                بازگشت به فهرست دوره‌های محاسبه
              </Link>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-sm border-collapse text-right">
                <thead>
                  <tr className="bg-gray-50 border-b border-gray-200 text-gray-600 text-xs font-semibold">
                    {([
                      { key: 'departmentName', className: 'px-6 py-3.5', locked: true },
                      { key: 'status', className: 'px-4 py-3.5', locked: false },
                      { key: 'employeeCount', className: 'px-4 py-3.5', locked: false },
                      { key: 'baseBudgetCap', className: 'px-4 py-3.5', locked: false },
                      ...(isBonus
                        ? [{ key: 'totalBonus', className: 'px-4 py-3.5', locked: false }]
                        : [
                            { key: 'baseWelfareCap', className: 'px-4 py-3.5', locked: false },
                            { key: 'totalOvertime', className: 'px-4 py-3.5', locked: false },
                            { key: 'totalWelfare', className: 'px-4 py-3.5', locked: false },
                          ]),
                      { key: 'submissions', className: 'px-4 py-3.5', locked: false },
                      { key: 'actions', className: 'px-6 py-3.5 text-center', locked: true },
                    ] as const).map((colDef) => {
                      const col = getCol(colDef.key)
                      if (!isColVisible(colDef.key)) return null
                      return (
                        <th
                          key={colDef.key}
                          className={`${colDef.className} ${isEditingColumns && !col.visible ? 'opacity-45 bg-gray-100' : ''}`}
                        >
                          {isEditingColumns ? (
                            <div className="flex items-center gap-1">
                              <input
                                type="text"
                                value={col.label}
                                onChange={(e) => updateColLabel(colDef.key, e.target.value)}
                                className="w-full min-w-[90px] px-1.5 py-0.5 text-xs bg-white border border-primary-300 rounded focus:outline-none focus:ring-1 focus:ring-primary-500"
                              />
                              {!colDef.locked && (
                                <button
                                  type="button"
                                  onClick={() => toggleColVisible(colDef.key)}
                                  title={col.visible ? 'مخفی کردن ستون' : 'نمایش ستون'}
                                  className="p-1 rounded hover:bg-gray-200 text-gray-600 shrink-0"
                                >
                                  {col.visible ? <Eye className="w-3.5 h-3.5 text-emerald-600" /> : <EyeOff className="w-3.5 h-3.5 text-gray-400" />}
                                </button>
                              )}
                            </div>
                          ) : (
                            col.label
                          )}
                        </th>
                      )
                    })}
                  </tr>
                </thead>
              <tbody className="divide-y divide-gray-200">
                {cycle.departmentEntries.map((dept) => {
                  const deptStatus = DEPT_STATUS_LABELS[dept.status] || {
                    label: dept.status,
                    color: 'bg-gray-100 text-gray-700 border-gray-200',
                    dot: 'bg-gray-400',
                  }

                  return (
                    <tr key={dept.id} className="hover:bg-gray-50/80 transition-colors">
                      <td className="px-6 py-4 font-medium text-gray-900">
                        <Link
                          href={`/payroll/department/${dept.id}`}
                          className="text-primary-600 hover:text-primary-800 font-semibold flex items-center gap-1.5"
                        >
                          <Building2 className="w-4 h-4 text-gray-400" />
                          {dept.departmentName}
                        </Link>
                        {dept.rejectionReason && (
                          <span className="block text-xs text-red-600 mt-1">
                            علت عدم تایید: {dept.rejectionReason}
                          </span>
                        )}
                      </td>

                      {isColVisible('status') && (
                        <td className={`px-4 py-4 ${isEditingColumns && !getCol('status').visible ? 'opacity-35' : ''}`}>
                          <span
                            className={`inline-flex items-center gap-1.5 text-xs font-medium px-2.5 py-1 rounded-full border ${deptStatus.color}`}
                          >
                            <span className={`w-1.5 h-1.5 rounded-full ${deptStatus.dot}`} />
                            {deptStatus.label}
                          </span>
                        </td>
                      )}

                      {isColVisible('employeeCount') && (
                        <td className={`px-4 py-4 text-gray-600 font-medium ${isEditingColumns && !getCol('employeeCount').visible ? 'opacity-35' : ''}`}>
                          {formatNumber(dept.employeeCount)} نفر
                        </td>
                      )}

                      {isBonus ? (
                        <>
                          {isColVisible('baseBudgetCap') && (
                            <td className={`px-4 py-4 text-gray-600 ${isEditingColumns && !getCol('baseBudgetCap').visible ? 'opacity-35' : ''}`}>
                              {dept.baseBonusCap ? formatNumber(dept.baseBonusCap) : '—'}
                            </td>
                          )}
                          {isColVisible('totalBonus') && (
                            <td className={`px-4 py-4 font-semibold text-purple-900 ${isEditingColumns && !getCol('totalBonus').visible ? 'opacity-35' : ''}`}>
                              {formatNumber(dept.totalBonusAmount)}
                            </td>
                          )}
                        </>
                      ) : (
                        <>
                          {isColVisible('baseBudgetCap') && (
                            <td className={`px-4 py-4 text-gray-600 ${isEditingColumns && !getCol('baseBudgetCap').visible ? 'opacity-35' : ''}`}>
                              {dept.baseOvertimeCap ? formatNumber(dept.baseOvertimeCap) : '—'}
                            </td>
                          )}
                          {isColVisible('baseWelfareCap') && (
                            <td className={`px-4 py-4 text-gray-600 ${isEditingColumns && !getCol('baseWelfareCap').visible ? 'opacity-35' : ''}`}>
                              {dept.baseWelfareCap ? formatNumber(dept.baseWelfareCap) : '—'}
                            </td>
                          )}
                          {isColVisible('totalOvertime') && (
                            <td className={`px-4 py-4 font-semibold text-gray-900 ${isEditingColumns && !getCol('totalOvertime').visible ? 'opacity-35' : ''}`}>
                              {formatNumber(dept.totalOvertimeAmount)}
                            </td>
                          )}
                          {isColVisible('totalWelfare') && (
                            <td className={`px-4 py-4 font-semibold text-gray-900 ${isEditingColumns && !getCol('totalWelfare').visible ? 'opacity-35' : ''}`}>
                              {formatNumber(dept.totalWelfareAmount)}
                            </td>
                          )}
                        </>
                      )}

                      {isColVisible('submissions') && (
                        <td className={`px-4 py-4 text-xs text-gray-500 ${isEditingColumns && !getCol('submissions').visible ? 'opacity-35' : ''}`}>
                        {dept.submittedByUsername ? (
                          <div className="space-y-1">
                            <div>
                              <span className="text-gray-400">ارسال: </span>
                              <span className="font-medium text-gray-700">{dept.submittedByUsername}</span>
                              {dept.submittedAt && (
                                <span className="text-[10px] text-gray-400 block">
                                  {new Date(dept.submittedAt).toLocaleDateString('fa-IR')}
                                </span>
                              )}
                            </div>
                            {dept.deputyApprovedByUsername && (
                              <div className="text-purple-700 bg-purple-50 px-1.5 py-0.5 rounded text-[11px] border border-purple-100">
                                <span>معاونت: {dept.deputyApprovedByUsername}</span>
                              </div>
                            )}
                            {dept.approvedByUsername && (
                              <div className="text-emerald-700 bg-emerald-50 px-1.5 py-0.5 rounded text-[11px] border border-emerald-100">
                                <span>مدیریت: {dept.approvedByUsername}</span>
                              </div>
                            )}
                          </div>
                        ) : (
                          <span className="text-gray-400">ارسال نشده</span>
                        )}
                        </td>
                      )}

                      <td className="px-3 py-2.5 text-center">
                        <div className="flex items-center justify-center gap-1 flex-nowrap">
                          <IconTooltipAction
                            size="sm"
                            tooltipPlacement="top"
                            label="بازبینی"
                            href={`/payroll/department/${dept.id}`}
                            className="bg-white border border-gray-300 hover:bg-gray-50 text-gray-700 shadow-sm"
                          >
                            <ExternalLink className="w-3.5 h-3.5" />
                          </IconTooltipAction>

                          {canTweak && (
                            <IconTooltipAction
                              size="sm"
                              tooltipPlacement="top"
                              label="ویرایش مقادیر (سرانه پایه، اضافه کار و رفاهی)"
                              onClick={() => openDeptEditModal(dept)}
                              className="bg-amber-50 hover:bg-amber-100 text-amber-800 border border-amber-300 shadow-2xs"
                            >
                              <SlidersHorizontal className="w-3.5 h-3.5 text-amber-700" />
                            </IconTooltipAction>
                          )}

                          {canReview && dept.status === 'Submitted' && (
                            <>
                              <IconTooltipAction
                                size="sm"
                                tooltipPlacement="top"
                                label="تایید معاونت و ارجاع به دفتر مدیریت"
                                onClick={() => handleQuickApprove(dept.id, 'Deputy')}
                                className="bg-purple-50 hover:bg-purple-100 text-purple-700 border border-purple-200"
                              >
                                <CheckCircle2 className="w-3.5 h-3.5" />
                              </IconTooltipAction>

                              <IconTooltipAction
                                size="sm"
                                tooltipPlacement="top"
                                label="عدم تایید و عودت به رییس اداره"
                                onClick={() => {
                                  setRejectingDept(dept)
                                  setRejectionReason('')
                                }}
                                className="bg-red-50 hover:bg-red-100 text-red-700 border border-red-200"
                              >
                                <XCircle className="w-3.5 h-3.5" />
                              </IconTooltipAction>
                            </>
                          )}

                          {canReview && dept.status === 'DeputyApproved' && (
                            <>
                              <IconTooltipAction
                                size="sm"
                                tooltipPlacement="top"
                                label="تایید نهایی دفتر مدیریت"
                                onClick={() => handleQuickApprove(dept.id, 'Manager')}
                                className="bg-emerald-50 hover:bg-emerald-100 text-emerald-700 border border-emerald-200"
                              >
                                <CheckCircle2 className="w-3.5 h-3.5" />
                              </IconTooltipAction>

                              <IconTooltipAction
                                size="sm"
                                tooltipPlacement="top"
                                label="عدم تایید و عودت به اداره"
                                onClick={() => {
                                  setRejectingDept(dept)
                                  setRejectionReason('')
                                }}
                                className="bg-red-50 hover:bg-red-100 text-red-700 border border-red-200"
                              >
                                <XCircle className="w-3.5 h-3.5" />
                              </IconTooltipAction>
                            </>
                          )}

                          {canReview && dept.status === 'Approved' && (
                            <IconTooltipAction
                              size="sm"
                              tooltipPlacement="top"
                              label="عودت پرونده جهت اصلاح مجدد"
                              onClick={() => {
                                setRejectingDept(dept)
                                setRejectionReason('')
                              }}
                              className="bg-gray-50 hover:bg-red-50 text-gray-500 hover:text-red-700 border border-gray-200 hover:border-red-200"
                            >
                              <XCircle className="w-3.5 h-3.5" />
                            </IconTooltipAction>
                          )}
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          )}
        </div>

        {/* Rejection Modal */}
        {rejectingDept && (
          <div className="fixed inset-0 bg-black/50 backdrop-blur-sm z-50 flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl max-w-lg w-full p-6 shadow-xl">
              <div className="flex justify-between items-center pb-3 border-b border-gray-200 mb-4">
                <h3 className="text-base font-bold text-gray-900 flex items-center gap-2">
                  <XCircle className="w-5 h-5 text-red-600" />
                  عدم تایید و ارجاع جهت اصلاح: {rejectingDept.departmentName}
                </h3>
                <button
                  onClick={() => setRejectingDept(null)}
                  className="text-gray-400 hover:text-gray-600 text-lg font-bold"
                >
                  ✕
                </button>
              </div>

              <form onSubmit={handleRejectSubmit} className="space-y-4">
                <p className="text-xs text-gray-500 leading-relaxed">
                  با ثبت عدم تایید، وضعیت کاربرگ این اداره به «نیازمند اصلاح» تغییر یافته و رییس اداره می‌تواند پس از اعمال تغییرات، مجدداً آن را ارسال نماید.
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
                    placeholder="مثال: مجموع ساعت اضافه کار بیشتر از سقف مصوب است؛ لطفا نرخ آقای ... اصلاح گردد."
                    className="w-full border border-gray-300 rounded-lg p-3 text-sm focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                </div>

                <div className="flex justify-end gap-3 pt-3 border-t border-gray-200">
                  <button
                    type="button"
                    onClick={() => setRejectingDept(null)}
                    className="px-4 py-2 border border-gray-300 text-gray-700 rounded-lg hover:bg-gray-50 text-sm font-medium"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={submittingReview}
                    className="px-5 py-2 bg-red-600 hover:bg-red-700 text-white rounded-lg text-sm font-medium flex items-center gap-2 shadow-sm disabled:opacity-50"
                  >
                    {submittingReview ? (
                      <Loader2 className="w-4 h-4 animate-spin" />
                    ) : (
                      <XCircle className="w-4 h-4" />
                    )}
                    ثبت و ارجاع به اداره
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
        {/* Adjust Total Amounts Modal */}
        {isAdjustTotalsOpen && (
          <div className="fixed inset-0 bg-black/50 backdrop-blur-sm z-50 flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl max-w-2xl w-full p-6 shadow-2xl overflow-hidden">
              <div className="flex justify-between items-center pb-4 border-b border-gray-200 mb-5">
                <div className="flex items-center gap-2.5">
                  <div className="w-10 h-10 rounded-xl bg-primary-50 text-primary-600 flex items-center justify-center border border-primary-100">
                    <Sliders className="w-5 h-5" />
                  </div>
                  <div>
                    <h3 className="text-base font-bold text-gray-900">
                      تعدیل مبالغ کل دوره محاسبه
                    </h3>
                    <p className="text-xs text-gray-500 mt-0.5">
                      تنظیم سقف بودجه اضافه کار و رفاهی و بازتوزیع تناسبی در کلیه ادارات
                    </p>
                  </div>
                </div>
                <button
                  onClick={() => setIsAdjustTotalsOpen(false)}
                  className="w-8 h-8 rounded-lg flex items-center justify-center text-gray-400 hover:text-gray-600 hover:bg-gray-100 text-base font-bold transition-colors"
                >
                  ✕
                </button>
              </div>

              {/* Tab Selector */}
              <div className="flex items-center gap-2 p-1 bg-gray-100 rounded-xl mb-5 text-xs font-semibold">
                <button
                  type="button"
                  onClick={() => setAdjustActiveTab('both')}
                  className={`flex-1 py-2 rounded-lg transition-all ${
                    adjustActiveTab === 'both' ? 'bg-white text-gray-900 shadow-2xs' : 'text-gray-600 hover:text-gray-900'
                  }`}
                >
                  اضافه کار و رفاهی
                </button>
                <button
                  type="button"
                  onClick={() => setAdjustActiveTab('overtime')}
                  className={`flex-1 py-2 rounded-lg transition-all ${
                    adjustActiveTab === 'overtime' ? 'bg-white text-gray-900 shadow-2xs' : 'text-gray-600 hover:text-gray-900'
                  }`}
                >
                  فقط اضافه کار
                </button>
                <button
                  type="button"
                  onClick={() => setAdjustActiveTab('welfare')}
                  className={`flex-1 py-2 rounded-lg transition-all ${
                    adjustActiveTab === 'welfare' ? 'bg-white text-gray-900 shadow-2xs' : 'text-gray-600 hover:text-gray-900'
                  }`}
                >
                  فقط رفاهی
                </button>
              </div>

              <form onSubmit={handleAdjustTotalsSubmit} className="space-y-5">
                <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                  {/* Overtime Card Input */}
                  {(adjustActiveTab === 'overtime' || adjustActiveTab === 'both') && (
                    <div className="p-4 rounded-xl border border-gray-200 bg-gray-50/60 space-y-3">
                      <div className="flex items-center justify-between">
                        <label className="text-xs font-bold text-gray-800 flex items-center gap-1.5">
                          <DollarSign className="w-4 h-4 text-primary-600" />
                          مجموع سقف بودجه اضافه کار
                        </label>
                        <span className="text-[11px] text-gray-500 font-medium">
                          فعلی: {formatNumber(totalOvertimeCap)}
                        </span>
                      </div>

                      <div>
                        <span className="text-[11px] text-gray-600 block mb-1">مبلغ جدید مورد نظر (ریال):</span>
                        <input
                          type="text"
                          dir="ltr"
                          value={targetOtInput}
                          onChange={(e) => {
                            setTargetOtInput(e.target.value)
                            setOtPercentInput('')
                          }}
                          placeholder="مثلاً 55,000,000,000"
                          className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none bg-white"
                        />
                      </div>

                      <div>
                        <span className="text-[11px] text-gray-600 block mb-1">یا تغییر درصدی (+/-):</span>
                        <div className="relative">
                          <input
                            type="number"
                            dir="ltr"
                            step="0.01"
                            value={otPercentInput}
                            onChange={(e) => {
                              setOtPercentInput(e.target.value)
                              const pct = parseFloat(e.target.value)
                              if (!isNaN(pct)) {
                                const newTotal = Math.round(totalOvertimeCap * (1 + pct / 100))
                                setTargetOtInput(newTotal.toString())
                              }
                            }}
                            placeholder="مثلاً -4.5 یا 5"
                            className="w-full border border-gray-300 rounded-lg px-3 py-2 pr-8 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none bg-white"
                          />
                          <span className="absolute right-2.5 top-2.5 text-xs text-gray-400 font-bold">٪</span>
                        </div>
                      </div>

                      {targetOtInput && !isNaN(parseInt(targetOtInput.replace(/,/g, ''), 10)) && (
                        <div className="text-[11px] pt-1 text-gray-600 border-t border-gray-200/80 flex items-center justify-between">
                          <span>اختلاف با مقدار فعلی:</span>
                          <span
                            dir="ltr"
                            className={`font-semibold ${
                              parseInt(targetOtInput.replace(/,/g, ''), 10) - totalOvertimeCap >= 0
                                ? 'text-emerald-600'
                                : 'text-red-600'
                            }`}
                          >
                            {(parseInt(targetOtInput.replace(/,/g, ''), 10) - totalOvertimeCap).toLocaleString('fa-IR')}{' '}
                            ریال
                          </span>
                        </div>
                      )}
                    </div>
                  )}

                  {/* Welfare Card Input */}
                  {(adjustActiveTab === 'welfare' || adjustActiveTab === 'both') && (
                    <div className="p-4 rounded-xl border border-gray-200 bg-gray-50/60 space-y-3">
                      <div className="flex items-center justify-between">
                        <label className="text-xs font-bold text-gray-800 flex items-center gap-1.5">
                          <DollarSign className="w-4 h-4 text-primary-600" />
                          مجموع سقف بودجه رفاهی
                        </label>
                        <span className="text-[11px] text-gray-500 font-medium">
                          فعلی: {formatNumber(totalWelfareCap)}
                        </span>
                      </div>

                      <div>
                        <span className="text-[11px] text-gray-600 block mb-1">مبلغ جدید مورد نظر (ریال):</span>
                        <input
                          type="text"
                          dir="ltr"
                          value={targetWfInput}
                          onChange={(e) => {
                            setTargetWfInput(e.target.value)
                            setWfPercentInput('')
                          }}
                          placeholder="مثلاً 70,000,000,000"
                          className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none bg-white"
                        />
                      </div>

                      <div>
                        <span className="text-[11px] text-gray-600 block mb-1">یا تغییر درصدی (+/-):</span>
                        <div className="relative">
                          <input
                            type="number"
                            dir="ltr"
                            step="0.01"
                            value={wfPercentInput}
                            onChange={(e) => {
                              setWfPercentInput(e.target.value)
                              const pct = parseFloat(e.target.value)
                              if (!isNaN(pct)) {
                                const newTotal = Math.round(totalWelfareCap * (1 + pct / 100))
                                setTargetWfInput(newTotal.toString())
                              }
                            }}
                            placeholder="مثلاً -2.5 یا 3"
                            className="w-full border border-gray-300 rounded-lg px-3 py-2 pr-8 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none bg-white"
                          />
                          <span className="absolute right-2.5 top-2.5 text-xs text-gray-400 font-bold">٪</span>
                        </div>
                      </div>

                      {targetWfInput && !isNaN(parseInt(targetWfInput.replace(/,/g, ''), 10)) && (
                        <div className="text-[11px] pt-1 text-gray-600 border-t border-gray-200/80 flex items-center justify-between">
                          <span>اختلاف با مقدار فعلی:</span>
                          <span
                            dir="ltr"
                            className={`font-semibold ${
                              parseInt(targetWfInput.replace(/,/g, ''), 10) - totalWelfareCap >= 0
                                ? 'text-emerald-600'
                                : 'text-red-600'
                            }`}
                          >
                            {(parseInt(targetWfInput.replace(/,/g, ''), 10) - totalWelfareCap).toLocaleString('fa-IR')}{' '}
                            ریال
                          </span>
                        </div>
                      )}
                    </div>
                  )}
                </div>

                <div className="p-3 bg-blue-50/80 rounded-xl border border-blue-100 flex items-start gap-2.5">
                  <Sparkles className="w-4 h-4 text-blue-600 mt-0.5 flex-shrink-0" />
                  <p className="text-xs text-blue-900 leading-relaxed">
                    با ذخیره این فرم، ضریب تناسب محاسبه شده و به طور خودکار بر روی کلیه ادارات استان و نفرات اعمال خواهد شد، به طوری که مجموع کل جدید دقیقاً برابر ارقام تنظیمی شما خواهد بود.
                  </p>
                </div>

                <div className="flex justify-end gap-3 pt-4 border-t border-gray-200">
                  <button
                    type="button"
                    onClick={() => setIsAdjustTotalsOpen(false)}
                    className="px-4 py-2 border border-gray-300 text-gray-700 rounded-lg hover:bg-gray-50 text-sm font-medium"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={submittingAdjustTotals}
                    className="px-5 py-2 bg-primary-600 hover:bg-primary-700 text-white rounded-lg text-sm font-medium flex items-center gap-2 shadow-sm disabled:opacity-50"
                  >
                    {submittingAdjustTotals ? <Loader2 className="w-4 h-4 animate-spin" /> : <Check className="w-4 h-4" />}
                    اعمال و بازتوزیع مبالغ
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}

        {/* Tweak Department Values Modal */}
        {editingDept && (
          <div className="fixed inset-0 bg-black/50 backdrop-blur-sm z-50 flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl max-w-lg w-full p-6 shadow-2xl">
              <div className="flex justify-between items-center pb-4 border-b border-gray-200 mb-4">
                <div className="flex items-center gap-2.5">
                  <div className="w-10 h-10 rounded-xl bg-amber-50 text-amber-600 flex items-center justify-center border border-amber-200">
                    <SlidersHorizontal className="w-5 h-5" />
                  </div>
                  <div>
                    <h3 className="text-base font-bold text-gray-900">
                      ویرایش مقادیر اداره: {editingDept.departmentName}
                    </h3>
                    <p className="text-xs text-gray-500 mt-0.5">
                      تعداد پرسنل: {formatNumber(editingDept.employeeCount)} نفر
                    </p>
                  </div>
                </div>
                <button
                  onClick={() => setEditingDept(null)}
                  className="w-8 h-8 rounded-lg flex items-center justify-center text-gray-400 hover:text-gray-600 hover:bg-gray-100 text-base font-bold transition-colors"
                >
                  ✕
                </button>
              </div>

              <form onSubmit={handleDeptTweakSubmit} className="space-y-4">
                <div>
                  <label className="block text-xs font-semibold text-gray-700 mb-1">
                    سرانه پایه اداره (ضریب سرانه):
                  </label>
                  <input
                    type="text"
                    dir="ltr"
                    value={deptBaseCapInput}
                    onChange={(e) => setDeptBaseCapInput(e.target.value)}
                    placeholder="مثلاً 1,653"
                    className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold text-gray-700 mb-1">
                    جمع مبلغ اضافه کار اداره (ریال):
                  </label>
                  <input
                    type="text"
                    dir="ltr"
                    value={deptOtInput}
                    onChange={(e) => setDeptOtInput(e.target.value)}
                    placeholder="مثلاً 806,499,135"
                    className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                  {deptOtInput && !isNaN(parseInt(deptOtInput.replace(/,/g, ''), 10)) && (
                    <span className="text-[11px] text-gray-400 block mt-1">
                      معادل: {parseInt(deptOtInput.replace(/,/g, ''), 10).toLocaleString('fa-IR')} ریال
                    </span>
                  )}
                </div>

                <div>
                  <label className="block text-xs font-semibold text-gray-700 mb-1">
                    جمع مبلغ رفاهی اداره (ریال):
                  </label>
                  <input
                    type="text"
                    dir="ltr"
                    value={deptWfInput}
                    onChange={(e) => setDeptWfInput(e.target.value)}
                    placeholder="مثلاً 1,011,555,140"
                    className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm text-left font-mono focus:ring-2 focus:ring-primary-500 focus:outline-none"
                  />
                  {deptWfInput && !isNaN(parseInt(deptWfInput.replace(/,/g, ''), 10)) && (
                    <span className="text-[11px] text-gray-400 block mt-1">
                      معادل: {parseInt(deptWfInput.replace(/,/g, ''), 10).toLocaleString('fa-IR')} ریال
                    </span>
                  )}
                </div>

                <div className="p-3 bg-amber-50 rounded-xl border border-amber-200">
                  <p className="text-xs text-amber-800 leading-relaxed">
                    با ویرایش ارقام این اداره، مبالغ پرسنل به تناسب تنظیم شده و مجموع کل استان نیز به روزرسانی خواهد شد.
                  </p>
                </div>

                <div className="flex justify-end gap-3 pt-3 border-t border-gray-200">
                  <button
                    type="button"
                    onClick={() => setEditingDept(null)}
                    className="px-4 py-2 border border-gray-300 text-gray-700 rounded-lg hover:bg-gray-50 text-sm font-medium"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={submittingDeptTweak}
                    className="px-5 py-2 bg-primary-600 hover:bg-primary-700 text-white rounded-lg text-sm font-medium flex items-center gap-2 shadow-sm disabled:opacity-50"
                  >
                    {submittingDeptTweak ? <Loader2 className="w-4 h-4 animate-spin" /> : <Check className="w-4 h-4" />}
                    ذخیره تغییرات اداره
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}

        {/* Send to Offices Confirmation Modal */}
        <SendToOfficesModal
          isOpen={isSendConfirmOpen}
          onClose={() => setIsSendConfirmOpen(false)}
          onConfirm={handleConfirmSendToOffices}
          isSubmitting={sendingToOffices}
          cycleTitle={cycle.title}
          cycleCode={cycle.cycleCode}
          totalDepts={totalDepts}
          totalEmployees={totalEmployees}
          totalOvertime={totalOvertime}
          totalWelfare={totalWelfare}
          totalBonus={totalBonus}
          processType={cycle.processType}
        />
      </div>
    </ProtectedRoute>
  )
}
