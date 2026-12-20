'use client'

import { useState, useEffect, useMemo } from 'react'
import Link from 'next/link'
import { useRouter } from 'next/navigation'
import ProtectedRoute from '@/components/ProtectedRoute'
import {
  payrollCyclesApi,
  DEPT_STATUS_LABELS,
  type PayrollDepartmentEntrySummaryDto,
} from '@/lib/api/payrollCycles'
import { PROCESS_TYPE_LABELS } from '@/lib/api/payroll'
import {
  PayrollFreshnessBadges,
  formatRelativeAgeFa,
} from '@/components/payroll/PayrollFreshnessBadge'
import {
  Building2,
  Calendar,
  AlertCircle,
  Loader2,
  ChevronLeft,
  Clock,
  Hash,
  Archive,
  Sparkles,
  ArrowLeft,
} from 'lucide-react'

function formatNumber(v: number | null | undefined): string {
  if (v == null) return '—'
  return v.toLocaleString('fa-IR')
}

export default function MyDepartmentPage() {
  const router = useRouter()
  const [entries, setEntries] = useState<PayrollDepartmentEntrySummaryDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [activeTab, setActiveTab] = useState<'active' | 'archive'>('active')

  useEffect(() => {
    const fetchData = async () => {
      setLoading(true)
      try {
        const myEntries = await payrollCyclesApi.getMyDepartmentEntries()
        setEntries(myEntries)

        // Keep direct redirect when user has exactly one total entry
        if (myEntries.length === 1) {
          router.replace(`/payroll/department/${myEntries[0].id}`)
        }
      } catch (err: any) {
        setError(err?.response?.data?.error || err.message || 'خطا در دریافت اطلاعات کارپوشه اداره')
      } finally {
        setLoading(false)
      }
    }

    fetchData()
  }, [router])

  const activeEntries = useMemo(
    () =>
      entries.filter(
        (e) =>
          e.isActionRequired ||
          (e.isNewest && e.cycleStatus !== 'Finalized' && e.cycleStatus !== 'Archived')
      ),
    [entries]
  )

  const archiveEntries = useMemo(
    () => entries.filter((e) => !activeEntries.some((a) => a.id === e.id)),
    [entries, activeEntries]
  )

  const newestActionEntry = useMemo(
    () => activeEntries.find((e) => e.isActionRequired) || activeEntries[0] || null,
    [activeEntries]
  )

  const renderCard = (dept: PayrollDepartmentEntrySummaryDto, isArchiveCard: boolean) => {
    const statusInfo = DEPT_STATUS_LABELS[dept.status] || {
      label: dept.status,
      color: 'bg-gray-100 text-gray-700 border-gray-200',
      dot: 'bg-gray-400',
    }
    const isFinalized = dept.cycleStatus === 'Finalized' || dept.cycleStatus === 'Archived'
    const isReviewState = dept.status === 'Submitted' || dept.status === 'DeputyApproved'
    const actionLabel = isReviewState
      ? `نیازمند بررسی (${dept.currentWorkflowStepTitle || 'تایید'})`
      : 'نیازمند تکمیل و ارسال'

    return (
      <div
        key={dept.id}
        onClick={() => router.push(`/payroll/department/${dept.id}`)}
        className={`rounded-2xl transition-all cursor-pointer p-5 flex flex-col justify-between border ${
          isArchiveCard
            ? 'bg-gray-50/70 border-gray-200 opacity-85 hover:opacity-100 hover:border-gray-300'
            : dept.isNewest
            ? 'bg-white border-primary-400 ring-2 ring-primary-500/20 shadow-md hover:shadow-lg'
            : 'bg-white border-amber-300 shadow-sm hover:shadow-md'
        }`}
      >
        <div>
          {/* Freshness Badges */}
          <div className="mb-3 flex items-center justify-between gap-2 flex-wrap">
            <PayrollFreshnessBadges
              isNewest={dept.isNewest}
              isRecent={dept.isRecent}
              isActionRequired={dept.isActionRequired}
              isFinalized={isFinalized}
              actionLabel={actionLabel}
            />
            <span
              className={`inline-flex items-center gap-1.5 text-[11px] font-medium px-2.5 py-0.5 rounded-full border ${statusInfo.color}`}
            >
              <span className={`w-1.5 h-1.5 rounded-full ${statusInfo.dot}`} />
              {statusInfo.label}
            </span>
          </div>

          {/* Cycle Title & Process Type */}
          <div className="mb-3">
            <div className="flex items-center gap-1.5 flex-wrap mb-1.5">
              {dept.processType && (
                <span className="text-[11px] font-semibold text-primary-700 bg-primary-50 px-2 py-0.5 rounded">
                  {PROCESS_TYPE_LABELS[dept.processType] || dept.processType}
                </span>
              )}
              {dept.cycleCode && (
                <span className="inline-flex items-center gap-1 bg-slate-900 text-slate-100 px-2 py-0.5 rounded font-mono text-[10px]">
                  <Hash className="w-2.5 h-2.5 text-amber-400" />
                  {dept.cycleCode}
                </span>
              )}
            </div>

            <h3 className={`text-base font-black ${isArchiveCard ? 'text-gray-700' : 'text-gray-900'}`}>
              {dept.cycleTitle || dept.departmentName}
            </h3>
            <p className="text-xs text-gray-500 mt-0.5 flex items-center gap-1.5">
              <Building2 className="w-3.5 h-3.5 text-gray-400" />
              <span>{dept.departmentName}</span>
            </p>
          </div>

          {/* Meta: Fiscal Period & Age */}
          <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-[11px] text-gray-500 mb-3">
            {dept.fiscalYear && dept.fiscalMonth ? (
              <span className="inline-flex items-center gap-1">
                <Calendar className="w-3.5 h-3.5 text-gray-400" />
                دوره مالی: {formatNumber(dept.fiscalMonth)} / {dept.fiscalYear}
              </span>
            ) : null}
            {dept.cycleCreatedAt && (
              <span className="inline-flex items-center gap-1">
                <Clock className="w-3.5 h-3.5 text-gray-400" />
                {formatRelativeAgeFa(dept.cycleCreatedAt)}
              </span>
            )}
          </div>

          {/* Stats */}
          <div className="grid grid-cols-2 gap-3 bg-gray-50/90 rounded-lg p-3 text-xs border border-gray-100 my-3">
            <div>
              <span className="text-gray-400 block">تعداد کارکنان:</span>
              <span className="font-semibold text-gray-800">{formatNumber(dept.employeeCount)} نفر</span>
            </div>
            <div>
              <span className="text-gray-400 block">سقف بودجه مصوب:</span>
              <span className="font-semibold text-gray-800">
                {dept.baseOvertimeCap ? `${formatNumber(dept.baseOvertimeCap)} ریال` : '—'}
              </span>
            </div>
          </div>

          <div className="space-y-1 text-xs text-gray-600 border-t border-gray-100 pt-3">
            <div className="flex justify-between">
              <span className="text-gray-400">مجموع اضافه کار:</span>
              <span className="font-bold text-primary-700">{formatNumber(dept.totalOvertimeAmount)} ریال</span>
            </div>
            <div className="flex justify-between">
              <span className="text-gray-400">مجموع رفاهی:</span>
              <span className="font-bold text-emerald-700">{formatNumber(dept.totalWelfareAmount)} ریال</span>
            </div>
            {dept.cycleDeadline && !isFinalized && (
              <div className="flex justify-between text-amber-700 font-bold pt-1 border-t border-dashed border-gray-200">
                <span>مهلت ارسال اداره:</span>
                <span>{new Date(dept.cycleDeadline).toLocaleDateString('fa-IR')}</span>
              </div>
            )}
          </div>
        </div>

        <div
          className={`border-t border-gray-100 pt-3 mt-4 flex items-center justify-between text-xs font-bold ${
            isArchiveCard ? 'text-gray-500' : 'text-primary-600'
          }`}
        >
          <span>
            {isArchiveCard ? 'مشاهده سابقه کاربرگ' : dept.isActionRequired ? 'ورود جهت تکمیل / بررسی' : 'ورود به کاربرگ'}
          </span>
          <ChevronLeft className="w-4 h-4" />
        </div>
      </div>
    )
  }

  return (
    <ProtectedRoute>
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        {/* Header */}
        <div className="flex flex-col sm:flex-row justify-between items-start sm:items-center gap-4 mb-6">
          <div>
            <h1 className="text-2xl font-bold text-gray-900 flex items-center gap-2">
              <Building2 className="w-7 h-7 text-primary-600" />
              کارپوشه و کاربرگ‌های اختصاصی اداره
            </h1>
            <p className="text-sm text-gray-500 mt-1">
              جدیدترین لیست‌های نیازمند تکمیل یا بررسی در بالای صفحه متمایز شده‌اند
            </p>
          </div>

          <Link
            href="/payroll/cycles"
            className="inline-flex items-center gap-1.5 text-xs text-primary-600 hover:text-primary-800 font-medium"
          >
            مشاهده تمام دوره‌های سازمان <ChevronLeft className="w-4 h-4" />
          </Link>
        </div>

        {error && (
          <div className="mb-6 p-4 bg-red-50 border border-red-200 text-red-700 rounded-lg flex items-center gap-2 text-sm">
            <AlertCircle className="w-5 h-5 flex-shrink-0" />
            {error}
          </div>
        )}

        {loading ? (
          <div className="flex justify-center items-center py-20">
            <Loader2 className="w-8 h-8 text-primary-600 animate-spin" />
          </div>
        ) : entries.length > 0 ? (
          <div className="space-y-6">
            {/* Two-Tab Switcher: Active vs بایگانی */}
            <div className="inline-flex rounded-xl border border-gray-200 bg-white p-1 shadow-2xs gap-1">
              <button
                type="button"
                onClick={() => setActiveTab('active')}
                className={`px-4 py-2 rounded-lg text-xs font-bold flex items-center gap-2 transition-all ${
                  activeTab === 'active'
                    ? 'bg-primary-600 text-white shadow-xs'
                    : 'text-gray-600 hover:bg-gray-50 hover:text-gray-900'
                }`}
              >
                <Sparkles className="w-3.5 h-3.5" />
                <span>لیست‌های جدید و فعال</span>
                <span
                  className={`px-1.5 py-0.5 rounded-full text-[10px] font-black ${
                    activeTab === 'active' ? 'bg-white/20 text-white' : 'bg-blue-100 text-blue-800'
                  }`}
                >
                  {formatNumber(activeEntries.length)}
                </span>
              </button>
              <button
                type="button"
                onClick={() => setActiveTab('archive')}
                className={`px-4 py-2 rounded-lg text-xs font-bold flex items-center gap-2 transition-all ${
                  activeTab === 'archive'
                    ? 'bg-slate-700 text-white shadow-xs'
                    : 'text-gray-600 hover:bg-gray-50 hover:text-gray-900'
                }`}
              >
                <Archive className="w-3.5 h-3.5" />
                <span>بایگانی سوابق قبلی</span>
                <span
                  className={`px-1.5 py-0.5 rounded-full text-[10px] font-black ${
                    activeTab === 'archive' ? 'bg-white/20 text-white' : 'bg-gray-200 text-gray-700'
                  }`}
                >
                  {formatNumber(archiveEntries.length)}
                </span>
              </button>
            </div>

            {activeTab === 'active' ? (
              <div className="space-y-6">
                {/* Top Action Banner */}
                {newestActionEntry && activeEntries.some((e) => e.isActionRequired) && (
                  <div className="bg-gradient-to-l from-blue-600 to-primary-700 text-white rounded-2xl p-5 shadow-md flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
                    <div className="flex items-start gap-3">
                      <Sparkles className="w-6 h-6 text-amber-300 shrink-0 mt-0.5" />
                      <div>
                        <h2 className="text-base font-black">
                          شما {formatNumber(activeEntries.filter((e) => e.isActionRequired).length)} کاربرگ جدید / نیازمند اقدام دارید
                        </h2>
                        <p className="text-xs text-blue-100 mt-1">
                          جدیدترین لیست: <strong>{newestActionEntry.cycleTitle || newestActionEntry.departmentName}</strong>
                          {newestActionEntry.cycleCode ? ` (${newestActionEntry.cycleCode})` : ''}
                        </p>
                      </div>
                    </div>
                    <button
                      type="button"
                      onClick={() => router.push(`/payroll/department/${newestActionEntry.id}`)}
                      className="px-4 py-2 bg-white text-primary-700 hover:bg-blue-50 rounded-xl text-xs font-black flex items-center gap-1.5 shadow-sm shrink-0 transition-colors"
                    >
                      باز کردن جدیدترین لیست
                      <ArrowLeft className="w-4 h-4" />
                    </button>
                  </div>
                )}

                {activeEntries.length > 0 ? (
                  <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
                    {activeEntries.map((dept) => renderCard(dept, false))}
                  </div>
                ) : (
                  <div className="bg-white rounded-2xl border border-dashed border-gray-300 p-10 text-center">
                    <Sparkles className="w-10 h-10 text-gray-300 mx-auto mb-3" />
                    <h3 className="text-base font-bold text-gray-800 mb-1">
                      هیچ لیست جدید یا نیازمند اقدامی وجود ندارد
                    </h3>
                    <p className="text-xs text-gray-500">
                      سوابق دوره‌های قبلی در تب «بایگانی سوابق قبلی» قابل مشاهده است.
                    </p>
                  </div>
                )}
              </div>
            ) : (
              <div className="space-y-4">
                <div className="px-4 py-2.5 rounded-xl bg-gray-100 border border-gray-200 text-gray-600 text-xs flex items-center gap-2 font-medium">
                  <Archive className="w-4 h-4 text-gray-500 shrink-0" />
                  <span>این بخش صرفاً شامل سوابق قبلی، تکمیل‌شده و دوره‌های بایگانی‌شده است.</span>
                </div>
                {archiveEntries.length > 0 ? (
                  <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
                    {archiveEntries.map((dept) => renderCard(dept, true))}
                  </div>
                ) : (
                  <div className="bg-white rounded-2xl border border-dashed border-gray-300 p-10 text-center">
                    <Archive className="w-10 h-10 text-gray-300 mx-auto mb-3" />
                    <h3 className="text-base font-bold text-gray-800 mb-1">
                      هیچ سابقه بایگانی‌شده‌ای وجود ندارد
                    </h3>
                  </div>
                )}
              </div>
            )}
          </div>
        ) : (
          <div className="bg-white rounded-2xl border border-gray-200 p-8 shadow-sm text-center">
            <Building2 className="w-12 h-12 text-gray-300 mx-auto mb-3" />
            <h3 className="text-lg font-bold text-gray-900 mb-1">
              هیچ کاربرگ اختصاصی ثبت‌شده‌ای به نام واحد سازمانی شما یافت نشد
            </h3>
            <p className="text-xs text-gray-500 max-w-md mx-auto mb-6">
              شما می‌توانید از طریق فهرست دوره‌های سازمان، کاربرگ مربوط به اداره خود را انتخاب نموده و وارد آن شوید.
            </p>

            <Link
              href="/payroll/cycles"
              className="inline-flex items-center gap-2 bg-primary-600 hover:bg-primary-700 text-white px-5 py-2.5 rounded-lg text-sm font-medium transition-colors shadow-sm"
            >
              <Calendar className="w-4 h-4" />
              مشاهده دوره‌های محاسبه فعال
            </Link>
          </div>
        )}
      </div>
    </ProtectedRoute>
  )
}
