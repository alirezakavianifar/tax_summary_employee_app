'use client'

import React, { Suspense, useEffect, useRef, useState } from 'react'
import Link from 'next/link'
import { useParams, useRouter, useSearchParams } from 'next/navigation'
import { reportingApi } from '@/lib/api/reporting'
import {
  ReportDefinition,
  ReportExecutionResult,
  ReportFilterParameters,
  SavedReportPreset,
  SavedPivotPresetEnvelope,
  PivotQueryRequest,
} from '@/types/reporting'
import { ReportFilterBar } from '@/components/reporting/ReportFilterBar'
import { DynamicDataTable } from '@/components/reporting/DynamicDataTable'
import { ExportActionMenu } from '@/components/reporting/ExportActionMenu'
import { IconTooltipAction, FloatingTooltipBadge } from '@/components/reporting/IconTooltipAction'
import {
  ArrowRight,
  FileSpreadsheet,
  RefreshCw,
  AlertCircle,
  Check,
  SlidersHorizontal,
  Trash2,
  Award,
  UserCheck,
  X,
  TrendingUp,
  Building2,
  Calendar,
  Clock,
  CheckCircle2,
  Plus,
  Database,
  BarChart3,
  Maximize2,
  Minimize2,
  Columns3,
  LayoutGrid,
  GitBranch,
  Pencil,
} from 'lucide-react'
import { ReportTweakDrawer } from '@/components/reporting/ReportTweakDrawer'
import { ReportViewSettingsModal } from '@/components/reporting/ReportViewSettingsModal'
import { DeleteReportModal } from '@/components/reporting/DeleteReportModal'
import { ReportAuditorPerformanceTab } from '@/components/reporting/ReportAuditorPerformanceTab'
import { ReportExecutiveKpiTab } from '@/components/reporting/ReportExecutiveKpiTab'
import { RowDetailDrawer, type RowDrawerMode } from '@/components/reporting/RowDetailDrawer'
import { SqlServerSummaryTab } from '@/components/reporting/SqlServerSummaryTab'
import { TaxpayerDrilldownWorkspace } from '@/components/reporting/TaxpayerDrilldownWorkspace'
import { PivotWorkspace } from '@/components/reporting/pivot/PivotWorkspace'
import { AuditorAvatar } from '@/components/reporting/AuditorAvatar'
import { InlineEditableText } from '@/components/reporting/InlineEditableText'
import { sqlServerReportApi } from '@/lib/api/sqlServerReport'
import type { QuickFilterOption, SqlRowEditCapabilities } from '@/types/sqlServerReport'
import { toPersianDigits, formatIsoToJalali } from '@/lib/jalali'
import { useAuth } from '@/contexts/AuthContext'
import { useBranding } from '@/contexts/BrandingContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { menuSettingsApi } from '@/lib/api/menuSettings'
import { resolveEffectiveReportVisuals } from '@/lib/constants/reportVisuals'

function StandardReportDetailContent() {
  const router = useRouter()
  const params = useParams()
  const searchParams = useSearchParams()
  const code = (params?.code as string) || ''

  const initialView = searchParams.get('view') as
    | 'table'
    | 'pivot'
    | 'performance'
    | 'supervisor_performance'
    | 'office_performance'
    | 'kpi'
    | 'sql_summary'
    | 'taxpayer_drilldown'
    | null
  const initialAuditor = searchParams.get('auditor')
  const initialFullscreen = searchParams.get('fullscreen') === '1'
  const initialPresetId = searchParams.get('presetId')

  const [reportDef, setReportDef] = useState<ReportDefinition | null>(null)
  const [executionResult, setExecutionResult] = useState<ReportExecutionResult | null>(null)
  const [isLoading, setIsLoading] = useState<boolean>(true)
  const [error, setError] = useState<string | null>(null)
  const [saveSuccess, setSaveSuccess] = useState<string | null>(null)
  const [isTweakOpen, setIsTweakOpen] = useState(false)
  const [isViewSettingsOpen, setIsViewSettingsOpen] = useState(false)
  const [isInlineEditMode, setIsInlineEditMode] = useState(false)
  const [isDeleteModalOpen, setIsDeleteModalOpen] = useState(false)
  const [isTableFullscreen, setIsTableFullscreen] = useState(initialFullscreen && initialView !== 'pivot' && initialView !== 'taxpayer_drilldown')
  const [isPivotFullscreen, setIsPivotFullscreen] = useState(initialFullscreen && initialView === 'pivot')
  const [isDrilldownFullscreen, setIsDrilldownFullscreen] = useState(initialFullscreen && initialView === 'taxpayer_drilldown')
  const [activeView, setActiveView] = useState<
    'table' | 'pivot' | 'performance' | 'supervisor_performance' | 'office_performance' | 'kpi' | 'sql_summary' | 'taxpayer_drilldown'
  >(initialView || 'table')
  const [savedPresets, setSavedPresets] = useState<SavedReportPreset[]>([])
  const [initialPivotPresetConfig, setInitialPivotPresetConfig] = useState<PivotQueryRequest | null>(null)
  const [initialPivotHeatmap, setInitialPivotHeatmap] = useState(false)
  const [quickFilterOptions, setQuickFilterOptions] = useState<QuickFilterOption[]>([])
  const [autoRefreshSeconds, setAutoRefreshSeconds] = useState<number>(0)
  const [lastRefreshedAt, setLastRefreshedAt] = useState<string | null>(null)
  const [inspectedRow, setInspectedRow] = useState<{ row: Record<string, any>; rowNumber: number } | null>(null)
  const [rowDrawerMode, setRowDrawerMode] = useState<RowDrawerMode>('view')
  const [isCreateRowOpen, setIsCreateRowOpen] = useState(false)
  const [rowEditCaps, setRowEditCaps] = useState<SqlRowEditCapabilities | null>(null)

  // Menu Settings Integration for Report Assignment
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const { reportVisualPolicy, prefersReducedMotion } = useBranding()
  const { settings, refreshSettings, isActionVisible } = useMenuSettings()
  const canEditReport = isAdmin || isActionVisible('action_reporting_edit_custom_dataset', 'module_reporting')
  const canDeleteReport = isAdmin || isActionVisible('action_reporting_delete_custom_dataset', 'module_reporting')
  const [pinSubmitting, setPinSubmitting] = useState(false)

  const isCurrentReportInMenu = React.useMemo(() => {
    if (!code) return false
    const norm = code.toLowerCase()
    return settings.some(
      (s) =>
        (s.reportCode && s.reportCode.toLowerCase() === norm) ||
        (s.route && s.route.toLowerCase().replace(/\/+$/, '') === `/reporting/standard/${norm}`)
    )
  }, [code, settings])

  const handleQuickPinCurrentReport = async () => {
    const reportTitle = reportDef?.title || executionResult?.reportTitle || code
    try {
      setPinSubmitting(true)
      await menuSettingsApi.createMenuSetting({
        parentKey: 'module_reporting',
        title: reportTitle,
        route: `/reporting/standard/${code}`,
        reportCode: code,
        iconName: 'FileSpreadsheet',
        description: reportDef?.description || null,
        isVisible: true,
        adminOnly: false,
      })
      await refreshSettings()
      setSaveSuccess(`گزارش «${reportTitle}» با موفقیت به منوی گزارش‌ها افزوده شد.`)
      setTimeout(() => setSaveSuccess(null), 3000)
    } catch (err: any) {
      setError(err?.response?.data?.error || 'خطا در افزودن گزارش به منو')
    } finally {
      setPinSubmitting(false)
    }
  }

  const isSqlServer = reportDef?.sourceKind === 'SqlServer'
  const reportActorType = reportDef?.resolvedCapabilities?.actorType ?? null
  const showPivotTab = reportDef?.resolvedCapabilities?.showPivotTab ?? true
  const showPerformanceTab = reportDef?.resolvedCapabilities?.showPerformanceTab ?? false
  const hasSupervisorData = reportDef?.resolvedCapabilities?.hasSupervisorData ?? false
  const hasOfficeData = reportDef?.resolvedCapabilities?.hasOfficeData ?? false
  const showOfficePerformanceTab = hasOfficeData && reportActorType !== 'office'
  const showExecutiveKpiTab = reportDef?.resolvedCapabilities?.showExecutiveKpiTab ?? false
  const showSqlSummaryTab = reportDef?.resolvedCapabilities?.showSqlSummaryTab ?? isSqlServer
  const showTaxpayerDrilldownTab = reportDef?.resolvedCapabilities?.showTaxpayerDrilldownTab ?? false

  // Record per-user view timestamp so catalog cards clear unseen/updated highlights
  useEffect(() => {
    if (!code) return
    reportingApi.markReportViewed(code).catch(() => {
      // Best-effort tracking; never disrupt report viewing
    })
  }, [code])

  useEffect(() => {
    if (!reportDef?.resolvedCapabilities) return
    const caps = reportDef.resolvedCapabilities
    if (activeView === 'pivot' && !caps.showPivotTab) setActiveView('table')
    else if (activeView === 'performance' && !caps.showPerformanceTab) setActiveView('table')
    else if (activeView === 'supervisor_performance' && !caps.hasSupervisorData) setActiveView('table')
    else if (activeView === 'office_performance' && !(caps.hasOfficeData && caps.actorType !== 'office')) setActiveView('table')
    else if (activeView === 'kpi' && !caps.showExecutiveKpiTab) setActiveView('table')
    else if (activeView === 'sql_summary' && !caps.showSqlSummaryTab) setActiveView('table')
    else if (activeView === 'taxpayer_drilldown' && !caps.showTaxpayerDrilldownTab) setActiveView('table')
  }, [reportDef?.resolvedCapabilities, activeView])

  const [filters, setFilters] = useState<ReportFilterParameters>({
    pageNumber: 1,
    pageSize: 15,
    auditorName: initialAuditor || undefined,
  })

  const loadMeta = async () => {
    try {
      const catalog = await reportingApi.getCatalog(undefined, true)
      const def = catalog.find((c) => c.code.toLowerCase() === code.toLowerCase())
      if (def) {
        setReportDef(def)
        if (!initialView && !initialPresetId && def.type === 2) {
          setActiveView('pivot')
        }
        try {
          const presets = await reportingApi.getSavedPresets(def.id)
          setSavedPresets(presets || [])
          if (initialPresetId) {
            const matched = presets.find((p) => p.id === initialPresetId)
            if (matched) {
              try {
                const parsedFilters = JSON.parse(matched.filterCriteriaJson) as ReportFilterParameters
                if (parsedFilters) setFilters((prev) => ({ ...prev, ...parsedFilters, pageNumber: 1 }))
              } catch { /* ignore */ }
              if (matched.visibleColumnsJson) {
                try {
                  const env = JSON.parse(matched.visibleColumnsJson) as SavedPivotPresetEnvelope
                  if (env?.viewMode === 'pivot' && env.pivotConfig) {
                    setInitialPivotPresetConfig({
                      ...env.pivotConfig,
                      filterParameters: filters,
                      includeRawDataSheetInExport: false,
                    })
                    setInitialPivotHeatmap(Boolean(env.showHeatmap))
                    setActiveView('pivot')
                  }
                } catch { /* ignore */ }
              }
            }
          }
        } catch {
          setSavedPresets([])
        }
      }
    } catch (err) {
      console.error('Failed to load definition:', err)
    }
  }

  const refreshSavedPresets = async () => {
    if (!reportDef?.id) return
    try {
      const presets = await reportingApi.getSavedPresets(reportDef.id)
      setSavedPresets(presets || [])
    } catch {
      // ignore
    }
  }

  // Load report metadata
  useEffect(() => {
    if (code) {
      loadMeta()
    }
  }, [code])

  const loadQuickFilters = async () => {
    if (!code || reportDef?.sourceKind !== 'SqlServer') {
      setQuickFilterOptions([])
      return
    }
    try {
      const opts = await sqlServerReportApi.getQuickFilterOptions(code)
      setQuickFilterOptions(opts || [])
    } catch {
      setQuickFilterOptions([])
    }
  }

  useEffect(() => {
    loadQuickFilters()
  }, [code, reportDef?.sourceKind])

  const loadRowEditCapabilities = async () => {
    if (!code || reportDef?.sourceKind !== 'SqlServer') {
      setRowEditCaps(null)
      return
    }
    try {
      const caps = await sqlServerReportApi.getRowEditCapabilities(code)
      setRowEditCaps(caps)
    } catch {
      setRowEditCaps(null)
    }
  }

  useEffect(() => {
    loadRowEditCapabilities()
  }, [code, reportDef?.sourceKind])

  // Execute report (with sequence guard to prevent stale out-of-order responses from overwriting newer filters)
  const executeSeqRef = useRef(0)
  const execute = async () => {
    if (!code) return
    const seq = ++executeSeqRef.current
    try {
      setIsLoading(true)
      setError(null)
      const res = await reportingApi.executeStandardReport(code, filters)
      if (seq !== executeSeqRef.current) return
      setExecutionResult(res)
      setLastRefreshedAt(
        new Date().toLocaleTimeString('fa-IR', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
      )
    } catch (err: any) {
      if (seq !== executeSeqRef.current) return
      setError(err?.response?.data?.error || err?.message || 'خطا در بارگذاری گزارش')
    } finally {
      if (seq === executeSeqRef.current) {
        setIsLoading(false)
      }
    }
  }

  useEffect(() => {
    execute()
  }, [
    code,
    filters.pageNumber,
    filters.pageSize,
    filters.sortBy,
    filters.sortDescending,
    filters.auditorName,
    filters.department,
    filters.searchTerm,
    filters.caseStatus,
    filters.fiscalYear,
    filters.taxSourceCode,
    filters.shamsiDateFrom,
    filters.shamsiDateTo,
    JSON.stringify(filters.columnFilters || {}),
    JSON.stringify(filters.pivotFilters || []),
  ])

  useEffect(() => {
    if (autoRefreshSeconds <= 0) return
    const timer = setInterval(() => {
      execute()
    }, autoRefreshSeconds * 1000)
    return () => clearInterval(timer)
  }, [autoRefreshSeconds, code, JSON.stringify(filters)])

  const handleSaveCustomLabel = async (key: string, nextValue: string) => {
    if (!reportDef) return
    const currentViewSettings = reportDef.viewSettings || { actorMode: 'auto' as const }
    const nextLabels: Record<string, string> = { ...(currentViewSettings.customLabels || {}) }
    const trimmed = nextValue.trim()
    if (trimmed) {
      nextLabels[key] = trimmed
    } else {
      delete nextLabels[key]
    }
    const updated = await reportingApi.updateViewSettings(code, {
      ...currentViewSettings,
      customLabels: Object.keys(nextLabels).length > 0 ? nextLabels : null,
    })
    setReportDef(updated)
    setSaveSuccess('برچسب با موفقیت ذخیره شد')
    window.setTimeout(() => setSaveSuccess(null), 2000)
  }

  const handleViewAuditorCases = (actorName: string) => {
    setActiveView('table')
    if (reportActorType === 'office') {
      setFilters((prev) => ({
        ...prev,
        department: actorName,
        auditorName: undefined,
        pageNumber: 1,
      }))
    } else {
      setFilters((prev) => ({
        ...prev,
        auditorName: actorName,
        pageNumber: 1,
      }))
    }
  }

  const handleViewSupervisorCases = (supervisorName: string) => {
    setActiveView('table')
    const allCols = executionResult?.columns || reportDef?.columns || []
    const supCol = allCols.find((c) => c.persianLabel?.includes('نام سرممیز') || c.persianLabel?.trim() === 'سرممیز')
    if (supCol) {
      setFilters((prev) => ({
        ...prev,
        auditorName: undefined,
        columnFilters: {
          ...(prev.columnFilters || {}),
          [supCol.fieldName]: supervisorName,
        },
        pageNumber: 1,
      }))
    } else {
      setFilters((prev) => ({
        ...prev,
        searchTerm: supervisorName,
        auditorName: undefined,
        pageNumber: 1,
      }))
    }
  }

  const handleViewOfficeCases = (officeName: string) => {
    setActiveView('table')
    setFilters((prev) => ({
      ...prev,
      department: officeName,
      auditorName: undefined,
      pageNumber: 1,
    }))
  }

  const handleClearAuditorFilter = () => {
    setFilters((prev) => ({
      ...prev,
      auditorName: undefined,
      pageNumber: 1,
    }))
  }

  const handleClearDepartmentFilter = () => {
    setFilters((prev) => ({
      ...prev,
      department: undefined,
      pageNumber: 1,
    }))
  }

  const handleApplyFilters = (newFilters: ReportFilterParameters) => {
    setFilters((prev) => ({
      ...prev,
      ...newFilters,
      pageNumber: 1,
    }))
  }

  const handleSortChange = (field: string) => {
    setFilters((prev) => {
      const isSame = prev.sortBy === field
      return {
        ...prev,
        sortBy: field,
        sortDescending: isSame ? !prev.sortDescending : false,
      }
    })
  }

  const handleExportExcel = async () => {
    try {
      await reportingApi.exportStandardReportExcel(
        code,
        filters,
        `${reportDef?.title || code}_خروجی.xlsx`
      )
    } catch (err: any) {
      let message = 'خطا در صدور فایل اکسل'
      if (err?.code === 'ECONNABORTED' || err?.message?.includes('timeout')) {
        message = 'مدت زمان صدور فایل به دلیل حجم بالای داده‌ها بیش از حد مجاز شد. لطفاً فیلتر محدودتری اعمال فرمایید یا مجدداً تلاش کنید.'
      } else if (err?.response?.data instanceof Blob) {
        try {
          const text = await err.response.data.text()
          const json = JSON.parse(text)
          if (json?.error) message = json.error
        } catch {
          // ignore parsing error
        }
      } else if (err?.response?.data?.error) {
        message = err.response.data.error
      }
      alert(message)
    }
  }

  const handleSavePreset = async () => {
    if (!reportDef) return
    const name = window.prompt('نام الگوی فیلتر ذخیره‌شده را وارد فرمایید:')
    if (!name || !name.trim()) return

    try {
      await reportingApi.savePreset({
        reportDefinitionId: reportDef.id,
        presetName: name.trim(),
        filterCriteriaJson: JSON.stringify(filters),
        visibleColumnsJson: reportDef.viewSettings?.visualSettings
          ? JSON.stringify({ viewMode: 'table', visualSettings: reportDef.viewSettings.visualSettings })
          : undefined,
        isSharedWithOffice: false,
      })
      setSaveSuccess(`الگوی «${name.trim()}» با موفقیت ذخیره شد.`)
      setTimeout(() => setSaveSuccess(null), 4000)
    } catch (err: any) {
      alert(err?.response?.data?.error || 'خطا در ذخیره الگو')
    }
  }

  const isExcel =
    reportDef?.sourceKind === 'Excel' ||
    (!isSqlServer && !reportDef?.isSystemReport && code.toUpperCase().startsWith('REP_CUSTOM_'))
  const isCustom = !reportDef?.isSystemReport && (isSqlServer || isExcel)

  const effectiveVisuals = React.useMemo(
    () =>
      resolveEffectiveReportVisuals({
        origin: isSqlServer ? 'SqlServer' : isExcel ? 'Excel' : 'System',
        visualSettings: reportDef?.viewSettings?.visualSettings,
        policy: reportVisualPolicy,
        prefersReducedMotion,
        isInactive: reportDef ? !reportDef.isActive : false,
      }),
    [isSqlServer, isExcel, reportDef, reportVisualPolicy, prefersReducedMotion]
  )

  const hasActiveFilters = Boolean(
    filters.searchTerm ||
      filters.auditorName ||
      filters.department ||
      filters.shamsiDateFrom ||
      filters.shamsiDateTo ||
      Object.values(filters.columnFilters || {}).some(Boolean) ||
      (filters.pivotFilters && filters.pivotFilters.length > 0)
  )

  const filterBarElement = (
    <ReportFilterBar
      filters={filters}
      onChange={(newFilters) => setFilters(newFilters)}
      onApply={execute}
      onReset={() => setFilters({ pageNumber: 1, pageSize: 15 })}
      onSavePreset={handleSavePreset}
      quickFilterOptions={quickFilterOptions}
      isLoading={isLoading}
    />
  )

  const fullscreenToolbarActions = (
    <>
      {isSqlServer && rowEditCaps?.canInsert && (
        <button
          type="button"
          onClick={() => {
            setInspectedRow(null)
            setRowDrawerMode('create')
            setIsCreateRowOpen(true)
          }}
          className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-blue-600 hover:bg-blue-500 text-white transition-colors cursor-pointer"
        >
          <Plus className="w-3.5 h-3.5" />
          <span>افزودن سطر جدید</span>
        </button>
      )}

      <ExportActionMenu
        onExportExcel={handleExportExcel}
        disabled={isLoading || !executionResult}
        label="خروجی"
      />

      {isSqlServer && (
        <div className="flex items-center gap-1.5 bg-slate-800 border border-slate-700 rounded-xl px-2.5 py-1.5 text-xs text-blue-300">
          <Clock className="w-3.5 h-3.5 text-blue-400 shrink-0" />
          <select
            value={autoRefreshSeconds}
            onChange={(e) => setAutoRefreshSeconds(Number(e.target.value))}
            aria-label="بروزرسانی خودکار داده‌ها از SQL Server"
            className="bg-transparent font-bold text-blue-200 text-xs focus:outline-none cursor-pointer"
          >
            <option value={0} className="bg-slate-900 text-white">خاموش</option>
            <option value={30} className="bg-slate-900 text-white">هر ۳۰ ثانیه</option>
            <option value={60} className="bg-slate-900 text-white">هر ۱ دقیقه</option>
            <option value={300} className="bg-slate-900 text-white">هر ۵ دقیقه</option>
          </select>
        </div>
      )}

      <button
        type="button"
        onClick={execute}
        disabled={isLoading}
        title="تازه‌سازی داده‌های گزارش"
        aria-label="تازه‌سازی داده‌های گزارش"
        className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 transition-colors disabled:opacity-50 cursor-pointer"
      >
        <RefreshCw className={`w-3.5 h-3.5 ${isLoading ? 'animate-spin text-amber-400' : ''}`} />
        <span className="hidden md:inline">تازه‌سازی</span>
      </button>
    </>
  )

  return (
    <div className="space-y-3.5 print-landscape">
      {/* Explicit A4 Landscape Orientation for Multi-Column Standard Reports */}
      <style jsx global>{`
        @media print {
          @page {
            size: A4 landscape !important;
            margin: 6mm 8mm !important;
          }
        }
      `}</style>

      {/* Official Print Letterhead (Print Only) */}
      <div className="print-only mb-6 border-b-2 border-slate-900 pb-4">
        <div className="flex items-center justify-between">
          <div className="text-right">
            <h2 className="text-sm font-black text-slate-900">جمهوری اسلامی ایران</h2>
            <h3 className="text-xs font-bold text-slate-800">سازمان امور مالیاتی کشور</h3>
            <h4 className="text-[11px] font-semibold text-slate-600">اداره کل امور مالیاتی استان خوزستان</h4>
          </div>
          <div className="text-center">
            <h1 className="text-base font-black text-slate-900">
              {reportDef?.title || executionResult?.reportTitle || 'گزارش آماری و عملکرد'}
            </h1>
            <div className="text-[11px] font-mono text-slate-500 mt-0.5">کد گزارش: {reportDef?.code || code}</div>
          </div>
          <div className="text-left text-[11px] text-slate-600 space-y-0.5">
            {reportDef?.createdAt && (
              <div>تاریخ ایجاد گزارش: {formatIsoToJalali(reportDef.createdAt, true)}</div>
            )}
            {reportDef?.expiresAt && (
              <div>مهلت اعتبار گزارش: {formatIsoToJalali(reportDef.expiresAt, true)}</div>
            )}
            <div>تاریخ چاپ: {toPersianDigits(new Date().toLocaleDateString('fa-IR'))}</div>
            <div>زمان چاپ: {toPersianDigits(new Date().toLocaleTimeString('fa-IR', { hour: '2-digit', minute: '2-digit' }))}</div>
            {filters.department && <div>اداره: {filters.department}</div>}
            {filters.auditorName && <div>مامور مالیاتی: {filters.auditorName}</div>}
          </div>
        </div>
      </div>

      {/* Unified Command Header Card */}
      <div className={`bg-white px-3.5 py-2.5 rounded-xl border border-slate-200/90 ${effectiveVisuals.palette.headerTopBorder} shadow-xs flex flex-col md:flex-row md:items-center justify-between gap-2.5 no-print`}>
        <div className="min-w-0">
          {/* Breadcrumb + Code Badge + Type Label */}
          <div className="flex items-center gap-2 mb-1 flex-wrap">
            <Link
              href="/reporting/standard"
              className="inline-flex items-center gap-1 text-[11px] font-bold text-slate-500 hover:text-amber-700 transition-colors"
            >
              <ArrowRight className="w-3.5 h-3.5" />
              <span>کاتالوگ گزارش‌ها</span>
            </Link>
            <span className="text-slate-300">/</span>
            <span className="font-mono text-xs font-bold px-2 py-0.5 rounded-md bg-amber-50 text-amber-800 border border-amber-200">
              {reportDef?.code || code}
            </span>
            {isSqlServer ? (
              <>
                <span className="inline-flex items-center gap-1.5 text-[11px] font-bold px-2 py-0.5 rounded-md bg-blue-50 text-blue-700 border border-blue-200">
                  {effectiveVisuals.showLiveBeacon ? (
                    <span className="relative flex h-2 w-2 shrink-0">
                      <span
                        className={`animate-ping absolute inline-flex h-full w-full rounded-full opacity-75 ${effectiveVisuals.palette.liveDotPing}`}
                      />
                      <span
                        className={`relative inline-flex rounded-full h-2 w-2 ${effectiveVisuals.palette.liveDotBg}`}
                      />
                    </span>
                  ) : (
                    <Database className="w-3 h-3 shrink-0" />
                  )}
                  <span>اتصال زنده SQL Server</span>
                </span>
                {lastRefreshedAt && (
                  <span className="inline-flex items-center gap-1 text-[11px] font-mono text-slate-600 bg-slate-100 border border-slate-200 px-2 py-0.5 rounded-md">
                    <Clock className="w-3 h-3 text-blue-600 shrink-0" />
                    <span>
                      بروزرسانی: {toPersianDigits(lastRefreshedAt)}
                      {executionResult?.queryDurationMs !== undefined
                        ? ` (${toPersianDigits(executionResult.queryDurationMs)} ms)`
                        : ''}
                    </span>
                  </span>
                )}
              </>
            ) : (
              <span className="text-[11px] text-slate-400">
                {isExcel ? 'گزارش اکسل سفارشی' : 'گزارش استاندارد مصوب'}
              </span>
            )}
            {reportDef?.createdAt && (
              <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-slate-600 bg-slate-100 border border-slate-200 px-2 py-0.5 rounded-md">
                <Calendar className="w-3 h-3 text-amber-600 shrink-0" />
                <span>تاریخ ایجاد: {formatIsoToJalali(reportDef.createdAt, true)}</span>
              </span>
            )}
            {reportDef?.expiresAt && (
              <span
                className={`inline-flex items-center gap-1 text-[11px] font-semibold px-2 py-0.5 rounded-md border ${
                  reportDef.isExpired
                    ? 'text-rose-700 bg-rose-50 border-rose-200'
                    : 'text-blue-700 bg-blue-50 border-blue-200'
                }`}
              >
                <Clock className="w-3 h-3 shrink-0" />
                <span>
                  {reportDef.isExpired
                    ? `منقضی شده (${formatIsoToJalali(reportDef.expiresAt, true)})`
                    : `مهلت اعتبار: تا ${formatIsoToJalali(reportDef.expiresAt, true)}`}
                </span>
              </span>
            )}
          </div>

          {/* Title & Description */}
          <div className="flex items-baseline gap-2 flex-wrap">
            <h1 className="text-base sm:text-lg font-black text-slate-800 truncate">
              <InlineEditableText
                value={reportDef?.title || executionResult?.reportTitle || 'گزارش آماری'}
                defaultValue={reportDef?.title || executionResult?.reportTitle || 'گزارش آماری'}
                isEditMode={isAdmin && isInlineEditMode}
                allowEmpty={false}
                maxLength={200}
                onSave={async (nextTitle) => {
                  const updated = await reportingApi.updateReportMetadata(code, { title: nextTitle })
                  setReportDef(updated)
                  setSaveSuccess('عنوان گزارش با موفقیت ذخیره شد')
                  window.setTimeout(() => setSaveSuccess(null), 2500)
                }}
              />
            </h1>
            {(reportDef?.description || (isAdmin && isInlineEditMode)) && (
              <span
                className="text-xs text-slate-500 hidden lg:inline truncate max-w-xl"
                title={reportDef?.description || ''}
              >
                —{' '}
                <InlineEditableText
                  value={reportDef?.description || ''}
                  defaultValue=""
                  placeholder="افزودن توضیحات گزارش..."
                  isEditMode={isAdmin && isInlineEditMode}
                  allowEmpty={true}
                  maxLength={500}
                  onSave={async (nextDesc) => {
                    const updated = await reportingApi.updateReportMetadata(code, { description: nextDesc })
                    setReportDef(updated)
                    setSaveSuccess('توضیحات گزارش با موفقیت ذخیره شد')
                    window.setTimeout(() => setSaveSuccess(null), 2500)
                  }}
                />
              </span>
            )}
          </div>
        </div>

        {/* Unified Actions Bar (Export, Menu Pin, Tweak, Delete, Auto-Refresh, Refresh) */}
        <div className="flex items-center gap-2 flex-wrap shrink-0">
          {activeView !== 'pivot' && (
            <ExportActionMenu
              iconOnly
              onExportExcel={handleExportExcel}
              disabled={isLoading || !executionResult}
            />
          )}

          {/* Admin Inline Label Edit Toggle */}
          {isAdmin && reportDef && (
            <IconTooltipAction
              size="md"
              onClick={() => setIsInlineEditMode((prev) => !prev)}
              label={isInlineEditMode ? 'پایان ویرایش عناوین' : 'ویرایش عناوین درجا'}
              ariaLabel="فعال یا غیرفعال کردن حالت ویرایش درجای عناوین و برچسب‌های گزارش"
              className={
                isInlineEditMode
                  ? 'bg-amber-500 text-slate-950 border border-amber-400 shadow-xs'
                  : 'bg-amber-50 text-amber-800 hover:bg-amber-500 hover:text-white border border-amber-200 shadow-2xs'
              }
            >
              <Pencil className="w-4 h-4" />
            </IconTooltipAction>
          )}

          {/* Admin Add to Menu action */}
          {isAdmin && (
            isCurrentReportInMenu ? (
              <IconTooltipAction
                asStatus
                size="md"
                label="موجود در منوی گزارش‌ها"
                ariaLabel="این گزارش در حال حاضر در منوی گزارش‌ها موجود است"
                className="bg-emerald-50 text-emerald-700 border border-emerald-200 shadow-2xs"
              >
                <CheckCircle2 className="w-4 h-4 text-emerald-600" />
              </IconTooltipAction>
            ) : (
              <IconTooltipAction
                size="md"
                disabled={pinSubmitting}
                onClick={handleQuickPinCurrentReport}
                label="افزودن به منوی گزارش‌ها"
                ariaLabel="افزودن و تخصیص مستقیم این گزارش به منوی سامانه گزارش‌ها"
                className="bg-amber-50 text-amber-800 hover:bg-amber-600 hover:text-white border border-amber-200 shadow-2xs"
              >
                {pinSubmitting ? (
                  <div className="w-4 h-4 border-2 border-amber-600 border-t-transparent rounded-full animate-spin" />
                ) : (
                  <Plus className="w-4 h-4" />
                )}
              </IconTooltipAction>
            )
          )}

          {/* Custom Report Actions: Tweak & Delete | System Report View Settings */}
          {isCustom ? (
            <>
              {canEditReport && (
                <IconTooltipAction
                  size="md"
                  onClick={() => setIsTweakOpen(true)}
                  label="سفارشی‌سازی (Tweak)"
                  className="bg-purple-50 text-purple-700 hover:bg-purple-600 hover:text-white border border-purple-200 shadow-2xs"
                >
                  <SlidersHorizontal className="w-4 h-4" />
                </IconTooltipAction>
              )}

              {canDeleteReport && (
                <IconTooltipAction
                  size="md"
                  onClick={() => setIsDeleteModalOpen(true)}
                  label="حذف گزارش"
                  ariaLabel="حذف دائمی این گزارش و داده‌های جدول آن"
                  className="bg-red-50 text-red-600 hover:bg-red-600 hover:text-white border border-red-200 shadow-2xs"
                >
                  <Trash2 className="w-4 h-4" />
                </IconTooltipAction>
              )}
            </>
          ) : (
            canEditReport &&
            reportDef && (
              <IconTooltipAction
                size="md"
                onClick={() => setIsViewSettingsOpen(true)}
                label="تنظیمات نمایش تب‌ها"
                ariaLabel="تنظیم نمایش یا عدم نمایش تب‌های گزارش"
                className="bg-purple-50 text-purple-700 hover:bg-purple-600 hover:text-white border border-purple-200 shadow-2xs"
              >
                <LayoutGrid className="w-4 h-4" />
              </IconTooltipAction>
            )
          )}

          {isSqlServer && (
            <div className="group/action relative flex items-center gap-1.5 bg-blue-50/70 border border-blue-200 rounded-xl px-2.5 h-9 text-xs text-blue-800 shadow-2xs">
              <Clock className="w-3.5 h-3.5 text-blue-600 shrink-0" />
              <select
                value={autoRefreshSeconds}
                onChange={(e) => setAutoRefreshSeconds(Number(e.target.value))}
                aria-label="بروزرسانی خودکار داده‌ها از SQL Server"
                className="bg-transparent font-bold text-blue-800 text-xs focus:outline-none cursor-pointer"
              >
                <option value={0}>خاموش</option>
                <option value={30}>هر ۳۰ ثانیه</option>
                <option value={60}>هر ۱ دقیقه</option>
                <option value={300}>هر ۵ دقیقه</option>
              </select>
              <FloatingTooltipBadge label="تازه‌سازی خودکار" showOnFocusWithin />
            </div>
          )}

          {(activeView === 'table' || activeView === 'pivot' || activeView === 'taxpayer_drilldown') && (
            <IconTooltipAction
              size="md"
              onClick={() => {
                if (activeView === 'pivot') {
                  setIsPivotFullscreen((prev) => !prev)
                } else if (activeView === 'taxpayer_drilldown') {
                  setIsDrilldownFullscreen((prev) => !prev)
                } else {
                  setIsTableFullscreen((prev) => !prev)
                }
              }}
              label={
                (activeView === 'pivot'
                  ? isPivotFullscreen
                  : activeView === 'taxpayer_drilldown'
                  ? isDrilldownFullscreen
                  : isTableFullscreen)
                  ? 'خروج از تمام‌صفحه'
                  : 'نمایش تمام‌صفحه'
              }
              ariaLabel={
                (activeView === 'pivot'
                  ? isPivotFullscreen
                  : activeView === 'taxpayer_drilldown'
                  ? isDrilldownFullscreen
                  : isTableFullscreen)
                  ? 'خروج از حالت تمام‌صفحه'
                  : 'نمایش تمام‌صفحه گزارش'
              }
              className="bg-slate-900 text-white hover:bg-slate-800 border border-slate-800 shadow-2xs"
            >
              {(activeView === 'pivot'
                ? isPivotFullscreen
                : activeView === 'taxpayer_drilldown'
                ? isDrilldownFullscreen
                : isTableFullscreen) ? (
                <Minimize2 className="w-4 h-4" />
              ) : (
                <Maximize2 className="w-4 h-4" />
              )}
            </IconTooltipAction>
          )}

          <IconTooltipAction
            size="md"
            onClick={execute}
            disabled={isLoading}
            label="تازه‌سازی"
            ariaLabel="تازه‌سازی داده‌های گزارش"
            className="border border-slate-200 bg-slate-50 hover:bg-slate-100 text-slate-700 shadow-2xs"
          >
            <RefreshCw className={`w-4 h-4 ${isLoading ? 'animate-spin text-amber-600' : ''}`} />
          </IconTooltipAction>
        </div>
      </div>

      {saveSuccess && (
        <div className="p-3 bg-emerald-50 border border-emerald-200 text-emerald-800 rounded-xl text-xs flex items-center gap-2 font-medium no-print">
          <Check className="w-4 h-4 text-emerald-600" />
          <span>{saveSuccess}</span>
        </div>
      )}

      {error && (
        <div className="p-4 bg-rose-50 border border-rose-200 text-rose-700 rounded-2xl text-xs flex items-center gap-2 no-print">
          <AlertCircle className="w-4 h-4" />
          <span>{error}</span>
        </div>
      )}

      {/* Unified View Switcher Tabs (single horizontal strip) */}
      <div className="flex items-center gap-1.5 border-b border-slate-200/90 pb-1.5 flex-nowrap overflow-x-auto no-print">
        <button
          type="button"
          onClick={() => setActiveView('table')}
          title={
            reportActorType === 'decree'
              ? 'جدول ریز داده‌های قرارها'
              : reportActorType === 'auditor'
              ? 'جدول ریز داده‌های پرونده‌های حسابرسی'
              : reportActorType === 'office'
              ? 'جدول ریز داده‌های ادارات مالیاتی'
              : isSqlServer
              ? 'جدول داده‌های زنده'
              : 'جدول ریز داده‌ها'
          }
          className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
            activeView === 'table'
              ? 'bg-slate-900 text-white shadow-xs'
              : 'bg-white text-slate-600 hover:bg-slate-100 border border-slate-200'
          }`}
        >
          <FileSpreadsheet className="w-3.5 h-3.5 shrink-0" />
          <InlineEditableText
            value={
              reportDef?.viewSettings?.customLabels?.tab_table?.trim() ||
              (reportActorType === 'decree'
                ? 'قرارها'
                : reportActorType === 'auditor'
                ? 'ریز داده‌ها'
                : reportActorType === 'office'
                ? 'ادارات مالیاتی'
                : isSqlServer
                ? 'داده‌های زنده'
                : 'ریز داده‌ها')
            }
            defaultValue={
              reportActorType === 'decree'
                ? 'قرارها'
                : reportActorType === 'auditor'
                ? 'ریز داده‌ها'
                : reportActorType === 'office'
                ? 'ادارات مالیاتی'
                : isSqlServer
                ? 'داده‌های زنده'
                : 'ریز داده‌ها'
            }
            isEditMode={isAdmin && isInlineEditMode}
            onSave={(val) => handleSaveCustomLabel('tab_table', val)}
          />
        </button>

        {showPivotTab && (
          <button
            type="button"
            onClick={() => setActiveView('pivot')}
            title="جدول محوری (Pivot) اکسل‌وار"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'pivot'
                ? 'bg-amber-600 text-white shadow-xs'
                : 'bg-amber-50 text-amber-900 hover:bg-amber-100 border border-amber-200'
            }`}
          >
            <Columns3 className={`w-3.5 h-3.5 shrink-0 ${activeView === 'pivot' ? 'text-amber-100' : 'text-amber-600'}`} />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_pivot?.trim() || 'جدول محوری'}
              defaultValue="جدول محوری"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_pivot', val)}
            />
            <span className={`text-[10px] font-extrabold px-1.5 py-0.5 rounded-full ${
              activeView === 'pivot' ? 'bg-amber-500 text-white' : 'bg-amber-200/80 text-amber-950'
            }`}>
              <InlineEditableText
                value={reportDef?.viewSettings?.customLabels?.tab_pivot_badge?.trim() || 'Pivot'}
                defaultValue="Pivot"
                isEditMode={isAdmin && isInlineEditMode}
                onSave={(val) => handleSaveCustomLabel('tab_pivot_badge', val)}
              />
            </span>
          </button>
        )}

        {showSqlSummaryTab && (
          <button
            type="button"
            onClick={() => setActiveView('sql_summary')}
            title="خلاصه آماری و نمودار (KPI)"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'sql_summary'
                ? 'bg-blue-600 text-white shadow-xs'
                : 'bg-blue-50 text-blue-800 hover:bg-blue-100 border border-blue-200'
            }`}
          >
            <BarChart3 className="w-3.5 h-3.5 shrink-0" />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_sql_summary?.trim() || 'خلاصه و نمودار'}
              defaultValue="خلاصه و نمودار"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_sql_summary', val)}
            />
          </button>
        )}

        {showPerformanceTab && (
          <button
            type="button"
            onClick={() => setActiveView('performance')}
            title={
              reportActorType === 'decree'
                ? 'ارزیابی عملکرد و کارنامه مجریان قرار'
                : reportActorType === 'office'
                ? 'ارزیابی عملکرد و کارنامه ادارات مالیاتی'
                : 'ارزیابی عملکرد و کارنامه حسابرسان'
            }
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'performance'
                ? 'bg-amber-600 text-white shadow-xs'
                : 'bg-amber-50 text-amber-900 hover:bg-amber-100 border border-amber-200'
            }`}
          >
            <Award className="w-3.5 h-3.5 text-amber-400 shrink-0" />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_performance?.trim() || 'کارنامه عملکرد'}
              defaultValue="کارنامه عملکرد"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_performance', val)}
            />
            <span className="text-[10px] font-extrabold px-1.5 py-0.5 rounded-full bg-amber-200/70 text-amber-950">
              <InlineEditableText
                value={reportDef?.viewSettings?.customLabels?.tab_performance_badge?.trim() || 'هوشمند'}
                defaultValue="هوشمند"
                isEditMode={isAdmin && isInlineEditMode}
                onSave={(val) => handleSaveCustomLabel('tab_performance_badge', val)}
              />
            </span>
          </button>
        )}

        {hasSupervisorData && (
          <button
            type="button"
            onClick={() => setActiveView('supervisor_performance')}
            title="ارزیابی عملکرد و کارنامه سرممیزان (ناظرین حسابرسان)"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'supervisor_performance'
                ? 'bg-purple-600 text-white shadow-xs'
                : 'bg-purple-50 text-purple-900 hover:bg-purple-100 border border-purple-200'
            }`}
          >
            <Award className="w-3.5 h-3.5 text-purple-400 shrink-0" />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_supervisor_performance?.trim() || 'کارنامه سرممیزان'}
              defaultValue="کارنامه سرممیزان"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_supervisor_performance', val)}
            />
            <span className="text-[10px] font-extrabold px-1.5 py-0.5 rounded-full bg-purple-200/70 text-purple-950">
              <InlineEditableText
                value={reportDef?.viewSettings?.customLabels?.tab_supervisor_performance_badge?.trim() || 'سرپرست'}
                defaultValue="سرپرست"
                isEditMode={isAdmin && isInlineEditMode}
                onSave={(val) => handleSaveCustomLabel('tab_supervisor_performance_badge', val)}
              />
            </span>
          </button>
        )}

        {showOfficePerformanceTab && (
          <button
            type="button"
            onClick={() => setActiveView('office_performance')}
            title="ارزیابی عملکرد و کارنامه ادارات مالیاتی"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'office_performance'
                ? 'bg-teal-600 text-white shadow-xs'
                : 'bg-teal-50 text-teal-900 hover:bg-teal-100 border border-teal-200'
            }`}
          >
            <Building2 className={`w-3.5 h-3.5 shrink-0 ${activeView === 'office_performance' ? 'text-teal-100' : 'text-teal-500'}`} />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_office_performance?.trim() || 'کارنامه ادارات'}
              defaultValue="کارنامه ادارات"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_office_performance', val)}
            />
            <span className="text-[10px] font-extrabold px-1.5 py-0.5 rounded-full bg-teal-200/70 text-teal-950">
              <InlineEditableText
                value={reportDef?.viewSettings?.customLabels?.tab_office_performance_badge?.trim() || 'اداره'}
                defaultValue="اداره"
                isEditMode={isAdmin && isInlineEditMode}
                onSave={(val) => handleSaveCustomLabel('tab_office_performance_badge', val)}
              />
            </span>
          </button>
        )}

        {showExecutiveKpiTab && (
          <button
            type="button"
            onClick={() => setActiveView('kpi')}
            title="داشبورد شاخص‌های کلیدی عملکرد (KPI)"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'kpi'
                ? 'bg-indigo-600 text-white shadow-xs'
                : 'bg-indigo-50 text-indigo-900 hover:bg-indigo-100 border border-indigo-200'
            }`}
          >
            <TrendingUp className="w-3.5 h-3.5 text-indigo-500 shrink-0" />
            <InlineEditableText
              value={reportDef?.viewSettings?.customLabels?.tab_kpi?.trim() || 'داشبورد KPI'}
              defaultValue="داشبورد KPI"
              isEditMode={isAdmin && isInlineEditMode}
              onSave={(val) => handleSaveCustomLabel('tab_kpi', val)}
            />
            <span className="text-[10px] font-extrabold px-1.5 py-0.5 rounded-full bg-indigo-200/70 text-indigo-950">
              <InlineEditableText
                value={reportDef?.viewSettings?.customLabels?.tab_kpi_badge?.trim() || 'مدیریتی'}
                defaultValue="مدیریتی"
                isEditMode={isAdmin && isInlineEditMode}
                onSave={(val) => handleSaveCustomLabel('tab_kpi_badge', val)}
              />
            </span>
          </button>
        )}

        {showTaxpayerDrilldownTab && (
          <button
            type="button"
            onClick={() => setActiveView('taxpayer_drilldown')}
            title="نمای تفکیک مودیان"
            className={`px-3 py-1.5 text-xs font-bold rounded-lg transition-all cursor-pointer flex items-center gap-1.5 whitespace-nowrap shrink-0 ${
              activeView === 'taxpayer_drilldown'
                ? 'bg-teal-700 text-white shadow-xs'
                : 'bg-teal-50 text-teal-900 hover:bg-teal-100 border border-teal-200'
            }`}
          >
            <GitBranch className={`w-3.5 h-3.5 shrink-0 ${activeView === 'taxpayer_drilldown' ? 'text-teal-100' : 'text-teal-600'}`} />
            <span>تفکیک مودیان</span>
            <span
              className={`text-[10px] font-extrabold px-1.5 py-0.5 rounded-full ${
                activeView === 'taxpayer_drilldown' ? 'bg-teal-600 text-white' : 'bg-teal-200/70 text-teal-950'
              }`}
            >
              سه‌مرحله‌ای
            </span>
          </button>
        )}
      </div>

      {/* Tab 1: Standard Table View */}
      {activeView === 'table' && (
        <>
          {/* Filter Parameters Bar */}
          <div className="no-print">
            {filterBarElement}
          </div>

          {/* Active Supervisor / Auditor Filter Notification Banner */}
          {filters.auditorName && (
            <div className="bg-gradient-to-r from-amber-500/10 via-amber-50 to-orange-50 border border-amber-300/80 rounded-2xl p-4 mb-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3 shadow-xs animate-in fade-in slide-in-from-top-2 no-print">
              <div className="flex items-center gap-3">
                <AuditorAvatar
                  auditorName={filters.auditorName}
                  size="md"
                  showLightbox={true}
                  className="shrink-0"
                />
                <div>
                  <div className="text-[11px] font-bold text-amber-800">
                    {reportActorType === 'decree' ? 'فیلتر فعال قرارهای مجری' : 'فیلتر فعال پرونده‌های حسابرس'}
                  </div>
                  <div className="text-sm font-extrabold text-slate-900">
                    {reportActorType === 'decree' ? 'نمایش قرارهای ارجاعی به ' : 'نمایش پرونده‌های رسیدگی‌شده توسط '}
                    <span className="text-amber-900 font-black underline decoration-amber-400">«{filters.auditorName}»</span>
                    {executionResult && (
                      <span className="text-xs font-normal text-slate-600 mr-2">
                        ({toPersianDigits(executionResult.totalRowCount.toLocaleString('fa-IR'))} {reportActorType === 'decree' ? 'فقره قرار' : 'پرونده'})
                      </span>
                    )}
                  </div>
                </div>
              </div>

              <div className="flex items-center gap-2 self-end sm:self-auto">
                <button
                  type="button"
                  onClick={() => setActiveView('performance')}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-bold rounded-xl bg-amber-600 hover:bg-amber-700 text-white transition-all cursor-pointer shadow-xs"
                >
                  <Award className="w-4 h-4 text-amber-200" />
                  <span>{reportActorType === 'decree' ? 'بازگشت به رتبه‌بندی مجریان قرار' : 'بازگشت به رتبه‌بندی حسابرسان'}</span>
                </button>

                <button
                  type="button"
                  onClick={handleClearAuditorFilter}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-semibold rounded-xl bg-white hover:bg-slate-100 text-slate-700 border border-slate-300 transition-all cursor-pointer shadow-2xs"
                  title={reportActorType === 'decree' ? 'حذف فیلتر مجری و نمایش تمامی قرارهای استان' : 'حذف فیلتر حسابرس و نمایش تمامی پرونده‌های استان'}
                >
                  <X className="w-4 h-4 text-slate-400" />
                  <span>{reportActorType === 'decree' ? 'نمایش همه قرارها' : 'نمایش همه پرونده‌ها'}</span>
                </button>
              </div>
            </div>
          )}

          {/* Active Office / Department Filter Notification Banner */}
          {filters.department && (
            <div className="bg-gradient-to-r from-indigo-500/10 via-indigo-50 to-blue-50 border border-indigo-300/80 rounded-2xl p-4 mb-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3 shadow-xs animate-in fade-in slide-in-from-top-2 no-print">
              <div className="flex items-center gap-3">
                <div className="w-10 h-10 rounded-xl bg-indigo-600/10 text-indigo-700 flex items-center justify-center shrink-0 border border-indigo-200 shadow-2xs">
                  <Building2 className="w-5 h-5" />
                </div>
                <div>
                  <div className="text-[11px] font-bold text-indigo-800">
                    {reportActorType === 'decree' ? 'فیلتر فعال قرارهای اداره امور مالیاتی' : 'فیلتر فعال پرونده‌های اداره امور مالیاتی'}
                  </div>
                  <div className="text-sm font-extrabold text-slate-900">
                    {reportActorType === 'decree' ? 'نمایش قرارهای رسیدگی مربوط به ' : 'نمایش پرونده‌های رسیدگی‌شده '}
                    <span className="text-indigo-950 font-black underline decoration-indigo-400">«{filters.department}»</span>
                    {executionResult && (
                      <span className="text-xs font-normal text-slate-600 mr-2">
                        ({toPersianDigits(executionResult.totalRowCount.toLocaleString('fa-IR'))} {reportActorType === 'decree' ? 'فقره قرار' : 'پرونده'})
                      </span>
                    )}
                  </div>
                </div>
              </div>

              <div className="flex items-center gap-2 self-end sm:self-auto">
                {showPerformanceTab && reportActorType === 'office' && (
                  <button
                    type="button"
                    onClick={() => setActiveView('performance')}
                    className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-bold rounded-xl bg-amber-600 hover:bg-amber-700 text-white transition-all cursor-pointer shadow-xs"
                  >
                    <Award className="w-4 h-4 text-amber-200" />
                    <span>بازگشت به رتبه‌بندی ادارات مالیاتی</span>
                  </button>
                )}
                {showExecutiveKpiTab && (
                  <button
                    type="button"
                    onClick={() => setActiveView('kpi')}
                    className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-bold rounded-xl bg-indigo-600 hover:bg-indigo-700 text-white transition-all cursor-pointer shadow-xs"
                  >
                    <TrendingUp className="w-4 h-4 text-indigo-200" />
                    <span>بازگشت به داشبورد شاخص‌های کلیدی (KPI)</span>
                  </button>
                )}

                <button
                  type="button"
                  onClick={handleClearDepartmentFilter}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-semibold rounded-xl bg-white hover:bg-slate-100 text-slate-700 border border-slate-300 transition-all cursor-pointer shadow-2xs"
                  title={reportActorType === 'decree' ? 'حذف فیلتر اداره و نمایش تمامی قرارهای استان' : 'حذف فیلتر اداره و نمایش تمامی پرونده‌های استان'}
                >
                  <X className="w-4 h-4 text-slate-400" />
                  <span>{reportActorType === 'decree' ? 'نمایش همه قرارها' : 'نمایش همه پرونده‌ها'}</span>
                </button>
              </div>
            </div>
          )}

          {/* Active Pivot Drill-Through Filter Banner */}
          {filters.pivotFilters && filters.pivotFilters.length > 0 && (
            <div className="bg-amber-50 border border-amber-200 rounded-2xl p-3 mb-4 flex items-center justify-between flex-wrap gap-2 text-xs no-print">
              <div className="flex items-center gap-2 flex-wrap">
                <Columns3 className="w-4 h-4 text-amber-700 shrink-0" />
                <span className="font-bold text-amber-900">فیلتر اعمال‌شده از جدول محوری:</span>
                {filters.pivotFilters.map((pf, idx) => (
                  <span key={idx} className="bg-white border border-amber-200 px-2 py-0.5 rounded-lg font-semibold text-slate-800">
                    {pf.selectedValues.join('، ')}
                  </span>
                ))}
              </div>
              <button
                type="button"
                onClick={() => setFilters((prev) => ({ ...prev, pivotFilters: undefined, pageNumber: 1 }))}
                className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg bg-white border border-amber-300 text-amber-900 hover:bg-amber-100 font-bold cursor-pointer"
              >
                <X className="w-3.5 h-3.5" />
                <span>حذف فیلتر محوری</span>
              </button>
            </div>
          )}

          {/* SQL Server Row Modification Action Bar */}
          {isSqlServer && rowEditCaps?.enabled && (rowEditCaps.canInsert || rowEditCaps.canUpdate || rowEditCaps.canDelete) && (
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-emerald-200 bg-emerald-50/60 px-4 py-2.5 text-xs no-print">
              <div className="flex items-center gap-2 text-emerald-900 font-semibold">
                <Database className="w-4 h-4 text-emerald-600 shrink-0" />
                <span>
                  حالت ویرایش زنده فعال است (
                  {[
                    rowEditCaps.canUpdate ? 'ویرایش' : null,
                    rowEditCaps.canInsert ? 'افزودن' : null,
                    rowEditCaps.canDelete ? 'حذف' : null,
                  ]
                    .filter(Boolean)
                    .join(' / ')}
                  ) — برای ویرایش یا حذف روی هر سطر کلیک کنید.
                </span>
              </div>
              {rowEditCaps.canInsert && (
                <button
                  type="button"
                  onClick={() => {
                    setInspectedRow(null)
                    setRowDrawerMode('create')
                    setIsCreateRowOpen(true)
                  }}
                  className="inline-flex items-center gap-1.5 rounded-xl bg-blue-600 px-3.5 py-1.5 text-xs font-bold text-white hover:bg-blue-700 transition-colors cursor-pointer shadow-xs"
                >
                  <Plus className="w-3.5 h-3.5" />
                  <span>افزودن سطر جدید</span>
                </button>
              )}
            </div>
          )}

          {/* Dynamic Data Table with Sticky Aggregate Footer */}
          <DynamicDataTable
            columns={executionResult?.columns || []}
            rows={executionResult?.rows || []}
            summaryAggregates={executionResult?.summaryAggregates}
            totalRowCount={executionResult?.totalRowCount || 0}
            pageNumber={filters.pageNumber}
            pageSize={filters.pageSize}
            totalPages={executionResult?.totalPages || 1}
            sortBy={filters.sortBy}
            sortDescending={filters.sortDescending}
            onSortChange={handleSortChange}
            onPageChange={(newPage) => setFilters((prev) => ({ ...prev, pageNumber: newPage }))}
            onPageSizeChange={(newSize) => setFilters((prev) => ({ ...prev, pageSize: newSize, pageNumber: 1 }))}
            onRowClick={(row, rowNumber) => {
              setIsCreateRowOpen(false)
              setRowDrawerMode('view')
              setInspectedRow({ row, rowNumber })
            }}
            canEditRows={Boolean(rowEditCaps?.canUpdate)}
            onRowEdit={(row, rowNumber) => {
              setIsCreateRowOpen(false)
              setRowDrawerMode('edit')
              setInspectedRow({ row, rowNumber })
            }}
            isLoading={isLoading}
            isFullscreen={isTableFullscreen}
            onFullscreenChange={setIsTableFullscreen}
            reportTitle={reportDef?.title || executionResult?.reportTitle}
            reportCode={reportDef?.code || code}
            fullscreenActions={fullscreenToolbarActions}
            fullscreenFilterPanel={filterBarElement}
            hasActiveFilters={hasActiveFilters}
            canExitOnEscape={!inspectedRow && !isCreateRowOpen && !isTweakOpen && !isDeleteModalOpen}
            density={effectiveVisuals.tableDensity}
            showDataBars={effectiveVisuals.showDataBars}
            semanticBadges={effectiveVisuals.semanticBadges}
            skeletonLoading={effectiveVisuals.skeletonLoading}
            rowHighlightMode={effectiveVisuals.rowHighlightMode}
            accentDataBarClass={effectiveVisuals.palette.dataBarBg}
            tableHeaderBg={effectiveVisuals.tableHeaderBg}
            tableHeaderText={effectiveVisuals.tableHeaderText}
            enableColumnFilters={true}
            pivotFilters={filters.pivotFilters || []}
            baseFilters={filters}
            onPivotFiltersChange={(nextPivotFilters) =>
              setFilters((prev) => ({
                ...prev,
                pivotFilters: nextPivotFilters.length > 0 ? nextPivotFilters : undefined,
                pageNumber: 1,
              }))
            }
            onDirectSort={(fieldName, descending) =>
              setFilters((prev) => ({
                ...prev,
                sortBy: fieldName,
                sortDescending: descending,
                pageNumber: 1,
              }))
            }
          />

          {/* Official Print Signatures Block (Print Only) */}
          <div className="print-only mt-10 pt-4 border-t border-slate-400">
            <div className="grid grid-cols-3 gap-6 text-center text-xs font-bold text-slate-800">
              <div className="space-y-10">
                <div>تهیه‌کننده گزارش:</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
              <div className="space-y-10">
                <div>تاییدکننده (رئیس امور / گروه):</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
              <div className="space-y-10">
                <div>رئیس اداره امور مالیاتی / مدیرکل:</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
            </div>
          </div>
        </>
      )}

      {/* Tab 1b: Interactive Excel-like Pivot View */}
      {activeView === 'pivot' && showPivotTab && (
        <>
          <div className="no-print">
            {filterBarElement}
          </div>

          <PivotWorkspace
            reportCode={code}
            reportDef={reportDef}
            columns={executionResult?.columns || reportDef?.columns || []}
            baseFilters={filters}
            initialPivotConfig={initialPivotPresetConfig}
            initialShowHeatmap={initialPivotHeatmap}
            savedPresets={savedPresets}
            onPresetSaved={refreshSavedPresets}
            onApplyToMainTable={(merged) => {
              setFilters(merged)
              setActiveView('table')
            }}
            fullscreenFilterPanel={filterBarElement}
            hasActiveFilters={hasActiveFilters}
            isFullscreen={isPivotFullscreen}
            onFullscreenChange={setIsPivotFullscreen}
          />

          {/* Official Print Signatures Block (Print Only) */}
          <div className="print-only mt-10 pt-4 border-t border-slate-400">
            <div className="grid grid-cols-3 gap-6 text-center text-xs font-bold text-slate-800">
              <div className="space-y-10">
                <div>تهیه‌کننده گزارش:</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
              <div className="space-y-10">
                <div>تاییدکننده (رئیس امور / گروه):</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
              <div className="space-y-10">
                <div>رئیس اداره امور مالیاتی / مدیرکل:</div>
                <div className="text-slate-400 font-normal">امضا و تاریخ</div>
              </div>
            </div>
          </div>
        </>
      )}

      {/* Tab 2: Auditor / Decree / Office Performance & Scorecards View */}
      {activeView === 'performance' && showPerformanceTab && (
        <ReportAuditorPerformanceTab 
          reportCode={code} 
          reportActorType={reportActorType || undefined}
          srsMetricsConfig={reportDef?.viewSettings?.srsMetricsConfig}
          onViewAuditorCases={handleViewAuditorCases}
          isInlineEditMode={isAdmin && isInlineEditMode}
          customLabels={reportDef?.viewSettings?.customLabels}
          onSaveCustomLabel={handleSaveCustomLabel}
        />
      )}

      {/* Tab 2b: Chief Auditor / Supervisor (سرممیز) Performance & Scorecards View */}
      {activeView === 'supervisor_performance' && hasSupervisorData && (
        <ReportAuditorPerformanceTab
          reportCode={code}
          reportActorType="supervisor"
          srsMetricsConfig={reportDef?.viewSettings?.srsMetricsConfig}
          onViewAuditorCases={handleViewSupervisorCases}
          isInlineEditMode={isAdmin && isInlineEditMode}
          customLabels={reportDef?.viewSettings?.customLabels}
          onSaveCustomLabel={handleSaveCustomLabel}
        />
      )}

      {/* Tab 2c: Tax Office (اداره) Performance & Scorecards View */}
      {activeView === 'office_performance' && showOfficePerformanceTab && (
        <ReportAuditorPerformanceTab
          reportCode={code}
          reportActorType="office"
          srsMetricsConfig={reportDef?.viewSettings?.srsMetricsConfig}
          onViewAuditorCases={handleViewOfficeCases}
          isInlineEditMode={isAdmin && isInlineEditMode}
          customLabels={reportDef?.viewSettings?.customLabels}
          onSaveCustomLabel={handleSaveCustomLabel}
        />
      )}

      {/* Tab 3: Executive KPI Dashboard View */}
      {activeView === 'kpi' && showExecutiveKpiTab && (
        <ReportExecutiveKpiTab
          reportCode={code}
          reportTitle={reportDef?.title || executionResult?.reportTitle}
          reportActorType={reportActorType === 'supervisor' ? 'auditor' : (reportActorType || undefined)}
          onViewOfficeCases={(officeName) => {
            setActiveView('table')
            setFilters((prev) => ({ ...prev, department: officeName, pageNumber: 1 }))
          }}
        />
      )}

      {/* Tab 4: SQL Server Summary KPI & Grouping Chart */}
      {activeView === 'sql_summary' && showSqlSummaryTab && (
        <SqlServerSummaryTab
          reportCode={code}
          columns={executionResult?.columns || reportDef?.columns || []}
          filters={filters}
        />
      )}

      {/* Tab 5: 3-Stage Sanim Taxpayer Drill-Down Workspace */}
      {activeView === 'taxpayer_drilldown' && showTaxpayerDrilldownTab && (
        <TaxpayerDrilldownWorkspace
          reportCode={code}
          reportDef={reportDef}
          isFullscreen={isDrilldownFullscreen}
          onFullscreenChange={setIsDrilldownFullscreen}
        />
      )}

      {/* Row Detail Inspector / Editor Drawer */}
      <RowDetailDrawer
        isOpen={!!inspectedRow || isCreateRowOpen}
        mode={isCreateRowOpen ? 'create' : rowDrawerMode}
        row={isCreateRowOpen ? null : inspectedRow?.row || null}
        rowNumber={isCreateRowOpen ? undefined : inspectedRow?.rowNumber}
        columns={executionResult?.columns || reportDef?.columns || []}
        reportTitle={reportDef?.title || executionResult?.reportTitle}
        rowEditCapabilities={rowEditCaps}
        onModeChange={(nextMode) => setRowDrawerMode(nextMode)}
        onClose={() => {
          setInspectedRow(null)
          setIsCreateRowOpen(false)
          setRowDrawerMode('view')
        }}
        onUpdateRow={async (keyValues, changes) => {
          const res = await sqlServerReportApi.updateRow(code, { keyValues, changes })
          if (res.row && inspectedRow) {
            setInspectedRow({ ...inspectedRow, row: res.row })
          }
          setSaveSuccess(res.message || 'تغییرات سطر با موفقیت ذخیره شد.')
          setTimeout(() => setSaveSuccess(null), 4000)
          await Promise.all([execute(), loadQuickFilters()])
          return res.row || undefined
        }}
        onInsertRow={async (values) => {
          const res = await sqlServerReportApi.insertRow(code, { values })
          setSaveSuccess(res.message || 'سطر جدید با موفقیت ثبت شد.')
          setTimeout(() => setSaveSuccess(null), 4000)
          await Promise.all([execute(), loadQuickFilters()])
        }}
        onDeleteRow={async (keyValues) => {
          const res = await sqlServerReportApi.deleteRow(code, { keyValues })
          setSaveSuccess(res.message || 'سطر با موفقیت حذف شد.')
          setTimeout(() => setSaveSuccess(null), 4000)
          await Promise.all([execute(), loadQuickFilters()])
        }}
      />

      {/* Tweak Studio Drawer */}
      <ReportTweakDrawer
        isOpen={isTweakOpen}
        reportCode={code}
        onClose={() => setIsTweakOpen(false)}
        onSaved={() => {
          execute()
          loadMeta()
          loadQuickFilters()
          loadRowEditCapabilities()
        }}
      />

      {/* View Settings Modal (for System Reports) */}
      <ReportViewSettingsModal
        isOpen={isViewSettingsOpen}
        report={reportDef}
        onClose={() => setIsViewSettingsOpen(false)}
        onSaved={(updated) => {
          setReportDef(updated)
        }}
      />

      {/* Delete Confirmation Modal */}
      <DeleteReportModal
        isOpen={canDeleteReport && isDeleteModalOpen}
        report={reportDef}
        onClose={() => setIsDeleteModalOpen(false)}
        onDeleted={() => {
          router.push('/reporting/standard')
        }}
      />
    </div>
  )
}

export default function StandardReportDetailPage() {
  return (
    <Suspense fallback={<div className="p-8 text-center text-xs text-slate-500">در حال بارگذاری گزارش...</div>}>
      <StandardReportDetailContent />
    </Suspense>
  )
}
