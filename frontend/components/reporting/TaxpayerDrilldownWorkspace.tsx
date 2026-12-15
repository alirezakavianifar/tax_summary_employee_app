'use client'

import React, { useCallback, useEffect, useRef, useState } from 'react'
import {
  Users,
  ClipboardList,
  CheckCircle2,
  Scale,
  FolderOpen,
  Coins,
  Receipt,
  Search,
  Download,
  Printer,
  RotateCcw,
  Loader2,
  AlertCircle,
  ArrowRight,
  Globe,
  GitBranch,
  Maximize2,
  Minimize2,
  Monitor,
} from 'lucide-react'
import { reportingApi } from '@/lib/api/reporting'
import type {
  ReportColumnMetadata,
  ReportDefinition,
  TaxpayerDetailResult,
  TaxpayerDirectoryResult,
  TaxpayerDrilldownConfig,
  TaxpayerDrilldownStats,
  TaxpayerSummaryResult,
} from '@/types/reporting'
import { normalizePersianHeader } from '@/lib/reporting/taxpayerDrilldownPresets'
import { toPersianDigits } from '@/lib/jalali'

interface TaxpayerDrilldownWorkspaceProps {
  reportCode: string
  reportDef: ReportDefinition | null
  isFullscreen?: boolean
  onFullscreenChange?: (fullscreen: boolean) => void
}

type DrilldownView = 'directory' | 'summary' | 'groupA' | 'groupB'

const PAGE_SIZE = 100

function isGroupAStatusClient(
  val: unknown,
  config: TaxpayerDrilldownConfig | null | undefined
): boolean {
  const norm = normalizePersianHeader(val == null ? '' : String(val))
  if (!norm) return false
  const kws =
    config?.groupAStatusKeywords && config.groupAStatusKeywords.length > 0
      ? config.groupAStatusKeywords
      : ['قطعی صادر شده', 'قطعی ابلاغ شده']
  return kws.some((k) => {
    const nk = normalizePersianHeader(k)
    return nk.length > 0 && norm.includes(nk)
  })
}

function formatMoneyValue(val: unknown): string {
  if (val === null || val === undefined || String(val).trim() === '') return '-'
  if (typeof val === 'number') {
    return Number.isFinite(val) ? val.toLocaleString('en-US') : '-'
  }
  const raw = String(val).trim()
  const cleaned = raw.replace(/,/g, '')
  const num = Number(cleaned)
  if (!Number.isNaN(num) && cleaned !== '') {
    return num.toLocaleString('en-US')
  }
  return raw
}

function formatStatMoney(val: number | undefined): string {
  return (val ?? 0).toLocaleString('en-US')
}

export function TaxpayerDrilldownWorkspace({
  reportCode,
  reportDef,
  isFullscreen,
  onFullscreenChange,
}: TaxpayerDrilldownWorkspaceProps) {
  const [activeView, setActiveView] = useState<DrilldownView>('directory')
  const [error, setError] = useState<string | null>(null)
  const [exportingType, setExportingType] = useState<string | null>(null)
  const [internalFullscreen, setInternalFullscreen] = useState(false)
  const [isBrowserFullscreen, setIsBrowserFullscreen] = useState(false)
  const [canUseBrowserFullscreen, setCanUseBrowserFullscreen] = useState(false)

  const isControlledFullscreen = isFullscreen !== undefined
  const effectiveFullscreen = isControlledFullscreen ? isFullscreen : internalFullscreen

  const setFullscreen = useCallback(
    (next: boolean) => {
      if (!isControlledFullscreen) {
        setInternalFullscreen(next)
      }
      onFullscreenChange?.(next)
      if (!next && typeof document !== 'undefined' && document.fullscreenElement) {
        document.exitFullscreen().catch(() => {})
      }
    },
    [isControlledFullscreen, onFullscreenChange]
  )

  useEffect(() => {
    if (typeof document === 'undefined') return
    setCanUseBrowserFullscreen(
      Boolean(document.fullscreenEnabled && document.documentElement?.requestFullscreen)
    )
    const handleFsChange = () => setIsBrowserFullscreen(Boolean(document.fullscreenElement))
    document.addEventListener('fullscreenchange', handleFsChange)
    return () => document.removeEventListener('fullscreenchange', handleFsChange)
  }, [])

  useEffect(() => {
    if (!effectiveFullscreen || typeof document === 'undefined') return
    const prevOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.body.style.overflow = prevOverflow
    }
  }, [effectiveFullscreen])

  useEffect(() => {
    if (!effectiveFullscreen || typeof document === 'undefined') return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setFullscreen(false)
      }
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [effectiveFullscreen, setFullscreen])

  const toggleBrowserFullscreen = async () => {
    if (typeof document === 'undefined') return
    try {
      if (document.fullscreenElement) {
        await document.exitFullscreen()
      } else if (document.documentElement?.requestFullscreen) {
        await document.documentElement.requestFullscreen()
      }
    } catch {
      // Ignore browser fullscreen permission errors
    }
  }

  // Directory State
  const [dirSearch, setDirSearch] = useState('')
  const [dirDebouncedSearch, setDirDebouncedSearch] = useState('')
  const [dirOffice, setDirOffice] = useState('')
  const [dirPage, setDirPage] = useState(1)
  const [dirData, setDirData] = useState<TaxpayerDirectoryResult | null>(null)
  const [dirLoading, setDirLoading] = useState(false)

  // Summary State
  const [selectedTin, setSelectedTin] = useState<string | null>(null)
  const [selectedOffice, setSelectedOffice] = useState<string | null>(null)
  const [summaryScopedToTin, setSummaryScopedToTin] = useState(false)
  const [sumSearch, setSumSearch] = useState('')
  const [sumDebouncedSearch, setSumDebouncedSearch] = useState('')
  const [sumOffice, setSumOffice] = useState('')
  const [sumSource, setSumSource] = useState('')
  const [sumYear, setSumYear] = useState('')
  const [sumStatus, setSumStatus] = useState('')
  const [sumPage, setSumPage] = useState(1)
  const [sumData, setSumData] = useState<TaxpayerSummaryResult | null>(null)
  const [sumLoading, setSumLoading] = useState(false)

  // Detail State (TIN + Source + Year)
  const [detailRequest, setDetailRequest] = useState<{
    tin: string
    office?: string
    taxSource?: string
    fiscalYear?: string
  } | null>(null)
  const [detailData, setDetailData] = useState<TaxpayerDetailResult | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)

  const dirSearchTimer = useRef<ReturnType<typeof setTimeout> | null>(null)
  const sumSearchTimer = useRef<ReturnType<typeof setTimeout> | null>(null)

  useEffect(() => {
    if (dirSearchTimer.current) clearTimeout(dirSearchTimer.current)
    dirSearchTimer.current = setTimeout(() => {
      setDirDebouncedSearch(dirSearch)
      setDirPage(1)
    }, 250)
    return () => {
      if (dirSearchTimer.current) clearTimeout(dirSearchTimer.current)
    }
  }, [dirSearch])

  useEffect(() => {
    if (sumSearchTimer.current) clearTimeout(sumSearchTimer.current)
    sumSearchTimer.current = setTimeout(() => {
      setSumDebouncedSearch(sumSearch)
      setSumPage(1)
    }, 250)
    return () => {
      if (sumSearchTimer.current) clearTimeout(sumSearchTimer.current)
    }
  }, [sumSearch])

  // Load Directory
  const loadDirectory = useCallback(async () => {
    if (!reportCode) return
    setDirLoading(true)
    setError(null)
    try {
      const res = await reportingApi.getDrilldownDirectory(reportCode, {
        searchTerm: dirDebouncedSearch || undefined,
        officeFilter: dirOffice || undefined,
        pageNumber: dirPage,
        pageSize: PAGE_SIZE,
        sortDescending: true,
      })
      setDirData(res)
    } catch (err: any) {
      setError(err?.response?.data?.error || err?.message || 'خطا در بارگذاری فهرست مودیان')
    } finally {
      setDirLoading(false)
    }
  }, [reportCode, dirDebouncedSearch, dirOffice, dirPage])

  useEffect(() => {
    if (activeView === 'directory' || !dirData) {
      loadDirectory()
    }
  }, [activeView, loadDirectory])

  // Load Summary
  const loadSummary = useCallback(async () => {
    if (!reportCode) return
    setSumLoading(true)
    setError(null)
    try {
      const res = await reportingApi.getDrilldownSummary(reportCode, {
        selectedTin: summaryScopedToTin && selectedTin ? selectedTin : undefined,
        selectedOffice: summaryScopedToTin && selectedOffice ? selectedOffice : undefined,
        searchTerm: sumDebouncedSearch || undefined,
        officeFilter: sumOffice || undefined,
        taxSourceFilter: sumSource || undefined,
        fiscalYearFilter: sumYear || undefined,
        statusFilter: sumStatus || undefined,
        pageNumber: sumPage,
        pageSize: PAGE_SIZE,
      })
      setSumData(res)
    } catch (err: any) {
      setError(err?.response?.data?.error || err?.message || 'خطا در بارگذاری گزارش خلاصه پرونده‌ها')
    } finally {
      setSumLoading(false)
    }
  }, [
    reportCode,
    summaryScopedToTin,
    selectedTin,
    selectedOffice,
    sumDebouncedSearch,
    sumOffice,
    sumSource,
    sumYear,
    sumStatus,
    sumPage,
  ])

  useEffect(() => {
    if (activeView === 'summary') {
      loadSummary()
    }
  }, [activeView, loadSummary])

  // Load Details
  const loadDetails = useCallback(
    async (req: { tin: string; office?: string; taxSource?: string; fiscalYear?: string }) => {
      if (!reportCode) return
      setDetailLoading(true)
      setError(null)
      try {
        const res = await reportingApi.getDrilldownDetails(reportCode, {
          tin: req.tin,
          office: req.office,
          taxSource: req.taxSource,
          fiscalYear: req.fiscalYear,
          pageNumber: 1,
          pageSize: 5000,
        })
        setDetailData(res)
        setActiveView(res.criteria.groupACount > 0 ? 'groupA' : 'groupB')
      } catch (err: any) {
        setError(err?.response?.data?.error || err?.message || 'خطا در دریافت جزئیات پرونده')
      } finally {
        setDetailLoading(false)
      }
    },
    [reportCode]
  )

  const openSummaryForTin = (tin: string, office: string) => {
    setSelectedTin(tin)
    setSelectedOffice(office)
    setSummaryScopedToTin(true)
    setSumSearch('')
    setSumDebouncedSearch('')
    setSumOffice('')
    setSumSource('')
    setSumYear('')
    setSumStatus('')
    setSumPage(1)
    setActiveView('summary')
  }

  const showAllSummaryRecords = () => {
    setSummaryScopedToTin(false)
    setSumPage(1)
    setActiveView('summary')
  }

  const openRowDetails = (row: Record<string, any>) => {
    const cfg = sumData?.resolvedConfig || dirData?.resolvedConfig
    const tin = cfg?.tinField ? String(row[cfg.tinField] ?? 'بدون-تین') : 'بدون-تین'
    const office = cfg?.officeField ? String(row[cfg.officeField] ?? '') : ''
    const taxSource = cfg?.taxSourceField ? String(row[cfg.taxSourceField] ?? '') : undefined
    const fiscalYear = cfg?.fiscalYearField ? String(row[cfg.fiscalYearField] ?? '') : undefined
    setSelectedTin(tin)
    const nextReq = { tin, office, taxSource, fiscalYear }
    setDetailRequest(nextReq)
    loadDetails(nextReq)
  }

  const handleExportCsv = async (viewType: 'directory' | 'summary' | 'groupA' | 'groupB') => {
    setExportingType(viewType)
    try {
      await reportingApi.exportDrilldownCsv(reportCode, {
        viewType,
        directoryQuery: {
          searchTerm: dirDebouncedSearch || undefined,
          officeFilter: dirOffice || undefined,
          pageNumber: 1,
          pageSize: 50000,
        },
        summaryQuery: {
          selectedTin: summaryScopedToTin && selectedTin ? selectedTin : undefined,
          selectedOffice: summaryScopedToTin && selectedOffice ? selectedOffice : undefined,
          searchTerm: sumDebouncedSearch || undefined,
          officeFilter: sumOffice || undefined,
          taxSourceFilter: sumSource || undefined,
          fiscalYearFilter: sumYear || undefined,
          statusFilter: sumStatus || undefined,
          pageNumber: 1,
          pageSize: 50000,
        },
        detailQuery: detailRequest || undefined,
      })
    } catch (err: any) {
      setError(err?.response?.data?.error || 'خطا در دریافت خروجی CSV')
    } finally {
      setExportingType(null)
    }
  }

  const resolvedCfg =
    detailData?.resolvedConfig ||
    sumData?.resolvedConfig ||
    dirData?.resolvedConfig ||
    reportDef?.viewSettings?.taxpayerDrilldownConfig

  const activeStats: TaxpayerDrilldownStats | undefined =
    activeView === 'groupA' || activeView === 'groupB'
      ? detailData?.stats
      : activeView === 'summary'
      ? sumData?.stats
      : dirData?.stats

  const hasDirFilter = Boolean(dirSearch.trim() || dirOffice)
  const hasSumFilter = Boolean(sumSearch.trim() || sumOffice || sumSource || sumYear || sumStatus)
  const isStatsFiltered =
    activeView === 'groupA' ||
    activeView === 'groupB' ||
    (activeView === 'summary' && (hasSumFilter || summaryScopedToTin))

  const groupALabel = resolvedCfg?.groupALabel || 'قطعی صادر / ابلاغ شده'
  const groupBLabel = resolvedCfg?.groupBLabel || 'سایر وضعیت‌ها (دادرسی)'
  const scopeTag = isStatsFiltered ? ' (انتخاب‌شده)' : ''
  const activeStageLabel =
    activeView === 'directory'
      ? '۱. فهرست مودیان'
      : activeView === 'summary'
      ? '۲. گزارش خلاصه پرونده‌ها'
      : activeView === 'groupA'
      ? `۳-الف. ${groupALabel}`
      : `۳-ب. ${groupBLabel}`

  return (
    <div
      className={
        effectiveFullscreen
          ? 'fixed inset-0 z-[45] bg-slate-50 flex flex-col print:static print:inset-auto print:h-auto print:w-auto print:p-0 print:bg-white print:overflow-visible'
          : 'space-y-4'
      }
      dir="rtl"
    >
      {effectiveFullscreen && (
        <div className="flex items-center justify-between flex-wrap gap-2 px-4 py-2.5 bg-slate-900 text-white border-b border-slate-800 shrink-0 no-print">
          <div className="flex items-center gap-2.5 min-w-0">
            <span className="inline-flex items-center justify-center w-7 h-7 rounded-lg bg-teal-500/20 text-teal-300 border border-teal-500/30 shrink-0">
              <GitBranch className="w-3.5 h-3.5" />
            </span>
            <h2 className="text-xs sm:text-sm font-black truncate">
              {reportDef?.title || 'نمای تفکیک مودیان'}
            </h2>
            {reportCode && (
              <span className="font-mono text-[11px] font-bold px-2 py-0.5 rounded-md bg-slate-800 text-teal-300 border border-slate-700 shrink-0">
                {reportCode}
              </span>
            )}
            <span className="hidden sm:inline-flex items-center text-[11px] font-semibold text-slate-200 bg-slate-800/80 px-2.5 py-0.5 rounded-md shrink-0">
              {activeStageLabel}
            </span>
          </div>

          <div className="flex items-center gap-1.5 sm:gap-2 flex-wrap shrink-0">
            <button
              type="button"
              onClick={() => window.print()}
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold bg-slate-800 text-slate-200 border border-slate-700 hover:bg-slate-700 transition-colors cursor-pointer"
              title="چاپ گزارش"
            >
              <Printer className="w-3.5 h-3.5" />
              <span className="hidden md:inline">چاپ</span>
            </button>

            {canUseBrowserFullscreen && (
              <button
                type="button"
                onClick={toggleBrowserFullscreen}
                className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                  isBrowserFullscreen
                    ? 'bg-emerald-500/20 text-emerald-300 border-emerald-400/40 hover:bg-emerald-500/30'
                    : 'bg-slate-800 text-slate-200 border-slate-700 hover:bg-slate-700'
                }`}
                title={isBrowserFullscreen ? 'خروج از تمام‌صفحه مرورگر' : 'تمام‌صفحه واقعی مرورگر (حذف نوار مرورگر)'}
              >
                <Monitor className="w-3.5 h-3.5" />
                <span className="hidden lg:inline">
                  {isBrowserFullscreen ? 'خروج از نمایشگر' : 'تمام‌صفحه مرورگر'}
                </span>
              </button>
            )}

            <button
              type="button"
              onClick={() => setFullscreen(false)}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold bg-rose-600 hover:bg-rose-500 text-white transition-colors cursor-pointer"
              title="خروج از حالت تمام‌صفحه (Esc)"
            >
              <Minimize2 className="w-3.5 h-3.5" />
              <span>خروج</span>
              <kbd className="hidden sm:inline-block text-[10px] font-mono bg-rose-700/80 px-1.5 py-0.5 rounded text-rose-100">
                Esc
              </kbd>
            </button>
          </div>
        </div>
      )}

      <div className={effectiveFullscreen ? 'flex-1 min-h-0 overflow-y-auto p-4 space-y-4 print:overflow-visible print:p-0' : 'space-y-4'}>
      {error && (
        <div className="p-3.5 bg-rose-50 border border-rose-200 text-rose-700 rounded-xl text-xs flex items-center gap-2 no-print">
          <AlertCircle className="w-4 h-4 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {/* 1. 5-Card KPI Stats Grid (mirrors main5.html statsGrid) */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
        <div className="bg-white rounded-2xl border border-slate-200/90 p-4 shadow-2xs flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-[11px] font-bold text-slate-500 mb-1">تعداد پرونده‌ها{scopeTag}</div>
            <div className="text-lg font-black text-slate-900 tabular-nums">
              {toPersianDigits((activeStats?.totalCases ?? 0).toLocaleString('fa-IR'))}{' '}
              <span className="text-xs font-semibold text-slate-500">پرونده</span>
            </div>
            <div className="text-[11px] text-slate-500 mt-0.5">
              شامل {toPersianDigits((activeStats?.uniqueTaxpayers ?? 0).toLocaleString('fa-IR'))} تین مودی یکتا
            </div>
          </div>
          <div className="w-11 h-11 rounded-xl bg-blue-50 text-blue-700 border border-blue-100 flex items-center justify-center shrink-0">
            <FolderOpen className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200/90 p-4 shadow-2xs flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-[11px] font-bold text-slate-500 mb-1 truncate" title={groupALabel}>
              {groupALabel}
              {scopeTag}
            </div>
            <div className="text-lg font-black text-teal-700 tabular-nums">
              {toPersianDigits((activeStats?.groupACount ?? 0).toLocaleString('fa-IR'))}{' '}
              <span className="text-xs font-semibold">پرونده</span>
            </div>
            <div className="text-[11px] text-slate-500 mt-0.5">صفحه اول جزئیات</div>
          </div>
          <div className="w-11 h-11 rounded-xl bg-teal-50 text-teal-700 border border-teal-100 flex items-center justify-center shrink-0">
            <CheckCircle2 className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200/90 p-4 shadow-2xs flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-[11px] font-bold text-slate-500 mb-1 truncate" title={groupBLabel}>
              {groupBLabel}
              {scopeTag}
            </div>
            <div className="text-lg font-black text-amber-700 tabular-nums">
              {toPersianDigits((activeStats?.groupBCount ?? 0).toLocaleString('fa-IR'))}{' '}
              <span className="text-xs font-semibold">پرونده</span>
            </div>
            <div className="text-[11px] text-slate-500 mt-0.5">صفحه دوم جزئیات</div>
          </div>
          <div className="w-11 h-11 rounded-xl bg-amber-50 text-amber-700 border border-amber-100 flex items-center justify-center shrink-0">
            <Scale className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200/90 p-4 shadow-2xs flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-[11px] font-bold text-slate-500 mb-1">جمع مانده از اصل{scopeTag}</div>
            <div className="text-base font-black text-indigo-800 dir-ltr text-right tabular-nums truncate">
              {formatStatMoney(activeStats?.totalPrincipalBalance)}
            </div>
            <div className="text-[11px] text-slate-500 mt-0.5">ریال</div>
          </div>
          <div className="w-11 h-11 rounded-xl bg-indigo-50 text-indigo-700 border border-indigo-100 flex items-center justify-center shrink-0">
            <Coins className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-slate-200/90 p-4 shadow-2xs flex items-center justify-between gap-3">
          <div className="min-w-0">
            <div className="text-[11px] font-bold text-slate-500 mb-1">کل مانده با ترتیب پرداخت{scopeTag}</div>
            <div className="text-base font-black text-emerald-800 dir-ltr text-right tabular-nums truncate">
              {formatStatMoney(activeStats?.totalBalanceWithOrder)}
            </div>
            <div className="text-[11px] text-slate-500 mt-0.5">ریال</div>
          </div>
          <div className="w-11 h-11 rounded-xl bg-emerald-50 text-emerald-700 border border-emerald-100 flex items-center justify-center shrink-0">
            <Receipt className="w-5 h-5" />
          </div>
        </div>
      </div>

      {/* 2. Step Breadcrumb Flow Bar */}
      <div className="flex items-center gap-2 flex-wrap bg-white/90 border border-slate-200 rounded-xl px-4 py-2 text-xs text-slate-500 no-print">
        <span className="font-bold text-slate-700 flex items-center gap-1.5">
          <GitBranch className="w-3.5 h-3.5 text-indigo-600" />
          <span>مسیر بررسی:</span>
        </span>
        <button
          type="button"
          onClick={() => setActiveView('directory')}
          className={`px-2.5 py-1 rounded-lg font-bold transition-colors cursor-pointer ${
            activeView === 'directory'
              ? 'bg-indigo-50 text-indigo-700 border border-indigo-200'
              : 'hover:bg-slate-100 text-slate-600'
          }`}
        >
          ۱. فهرست مودیان
        </button>
        <span className="text-slate-300">◀</span>
        <button
          type="button"
          onClick={() => setActiveView('summary')}
          className={`px-2.5 py-1 rounded-lg font-bold transition-colors cursor-pointer ${
            activeView === 'summary'
              ? 'bg-blue-50 text-blue-700 border border-blue-200'
              : 'hover:bg-slate-100 text-slate-600'
          }`}
        >
          ۲. گزارش خلاصه پرونده‌ها
        </button>
        <span className="text-slate-300">◀</span>
        <button
          type="button"
          disabled={!detailData}
          onClick={() => {
            if (detailData) {
              setActiveView(detailData.criteria.groupACount > 0 ? 'groupA' : 'groupB')
            }
          }}
          className={`px-2.5 py-1 rounded-lg font-bold transition-colors ${
            !detailData
              ? 'opacity-45 cursor-not-allowed'
              : activeView === 'groupA' || activeView === 'groupB'
              ? 'bg-teal-50 text-teal-700 border border-teal-200 cursor-pointer'
              : 'hover:bg-slate-100 text-slate-600 cursor-pointer'
          }`}
        >
          ۳. جزئیات ردیف انتخاب‌شده ({groupALabel} / {groupBLabel})
        </button>
      </div>

      {/* 3. Navigation Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3 bg-white p-3 rounded-2xl border border-slate-200 shadow-2xs no-print">
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setActiveView('directory')}
            className={`px-3.5 py-2 rounded-xl text-xs font-bold border transition-all cursor-pointer inline-flex items-center gap-2 ${
              activeView === 'directory'
                ? 'bg-indigo-600 text-white border-indigo-600 shadow-xs'
                : 'bg-slate-50 text-slate-700 border-slate-200 hover:bg-slate-100'
            }`}
          >
            <Users className="w-4 h-4" />
            <span>۱. فهرست مودیان</span>
            <span
              className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                activeView === 'directory' ? 'bg-black/20 text-white' : 'bg-slate-200 text-slate-700'
              }`}
            >
              {toPersianDigits((dirData?.totalCount ?? 0).toLocaleString('fa-IR'))}
            </span>
          </button>

          <button
            type="button"
            onClick={() => setActiveView('summary')}
            className={`px-3.5 py-2 rounded-xl text-xs font-bold border transition-all cursor-pointer inline-flex items-center gap-2 ${
              activeView === 'summary'
                ? 'bg-blue-600 text-white border-blue-600 shadow-xs'
                : 'bg-slate-50 text-slate-700 border-slate-200 hover:bg-slate-100'
            }`}
          >
            <ClipboardList className="w-4 h-4" />
            <span>۲. گزارش خلاصه پرونده‌ها</span>
            <span
              className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                activeView === 'summary' ? 'bg-black/20 text-white' : 'bg-slate-200 text-slate-700'
              }`}
            >
              {toPersianDigits((sumData?.totalCount ?? dirData?.stats.totalCases ?? 0).toLocaleString('fa-IR'))}
            </span>
          </button>

          {detailData && (
            <>
              <button
                type="button"
                onClick={() => setActiveView('groupA')}
                className={`px-3.5 py-2 rounded-xl text-xs font-bold border transition-all cursor-pointer inline-flex items-center gap-2 ${
                  activeView === 'groupA'
                    ? 'bg-teal-700 text-white border-teal-700 shadow-xs'
                    : 'bg-teal-50 text-teal-800 border-teal-200 hover:bg-teal-100'
                }`}
              >
                <CheckCircle2 className="w-4 h-4" />
                <span>۳-الف. {groupALabel}</span>
                <span
                  className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                    activeView === 'groupA' ? 'bg-black/20 text-white' : 'bg-teal-200/70 text-teal-950'
                  }`}
                >
                  {toPersianDigits(detailData.criteria.groupACount.toLocaleString('fa-IR'))}
                </span>
              </button>

              <button
                type="button"
                onClick={() => setActiveView('groupB')}
                className={`px-3.5 py-2 rounded-xl text-xs font-bold border transition-all cursor-pointer inline-flex items-center gap-2 ${
                  activeView === 'groupB'
                    ? 'bg-amber-700 text-white border-amber-700 shadow-xs'
                    : 'bg-amber-50 text-amber-900 border-amber-200 hover:bg-amber-100'
                }`}
              >
                <Scale className="w-4 h-4" />
                <span>۳-ب. {groupBLabel}</span>
                <span
                  className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                    activeView === 'groupB' ? 'bg-black/20 text-white' : 'bg-amber-200/70 text-amber-950'
                  }`}
                >
                  {toPersianDigits(detailData.criteria.groupBCount.toLocaleString('fa-IR'))}
                </span>
              </button>
            </>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {activeView === 'summary' && summaryScopedToTin && selectedTin && (
            <button
              type="button"
              onClick={showAllSummaryRecords}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold cursor-pointer"
            >
              <Globe className="w-3.5 h-3.5 text-blue-600" />
              <span>نمایش کل پرونده‌ها در خلاصه</span>
            </button>
          )}
          {(activeView === 'groupA' || activeView === 'groupB') && (
            <button
              type="button"
              onClick={() => setActiveView('summary')}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold cursor-pointer"
            >
              <ArrowRight className="w-3.5 h-3.5" />
              <span>بازگشت به صفحه خلاصه</span>
            </button>
          )}
          {activeView !== 'directory' && (
            <button
              type="button"
              onClick={() => setActiveView('directory')}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold cursor-pointer"
            >
              <Users className="w-3.5 h-3.5 text-indigo-600" />
              <span>بازگشت به فهرست مودیان</span>
            </button>
          )}
          <button
            type="button"
            onClick={() => window.print()}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold cursor-pointer"
          >
            <Printer className="w-3.5 h-3.5" />
            <span>چاپ گزارش</span>
          </button>
          {!effectiveFullscreen && (
            <button
              type="button"
              onClick={() => setFullscreen(true)}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-slate-900 text-white hover:bg-slate-800 text-xs font-bold cursor-pointer shadow-2xs"
              title="نمایش تمام‌صفحه نمای تفکیک مودیان"
            >
              <Maximize2 className="w-3.5 h-3.5" />
              <span>تمام‌صفحه</span>
            </button>
          )}
        </div>
      </div>

      {/* 4. Context Banner (TIN-scoped Summary OR Detail Criteria) */}
      {activeView === 'summary' && summaryScopedToTin && sumData?.taxpayerBanner && (
        <div className="rounded-2xl border border-blue-200 border-r-4 border-r-blue-600 bg-gradient-to-l from-blue-50/70 to-white p-4 shadow-2xs flex flex-wrap items-center justify-between gap-4">
          <div className="space-y-2">
            <div className="flex items-center gap-2.5 flex-wrap">
              <span className="bg-blue-600 text-white px-2.5 py-0.5 rounded-lg text-[11px] font-bold">
                مودی انتخاب‌شده در صفحه خلاصه
              </span>
              <h3 className="text-sm font-black text-slate-900">{sumData.taxpayerBanner.taxpayerName}</h3>
            </div>
            <div className="flex flex-wrap gap-2 text-xs text-slate-600">
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                تین سنیم مودی: <strong className="dir-ltr inline-block text-slate-900">{sumData.taxpayerBanner.tin}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                اداره سنیم: <strong className="text-slate-900">{sumData.taxpayerBanner.office}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                کل ردیف‌های این مودی:{' '}
                <strong className="text-slate-900">{toPersianDigits(sumData.taxpayerBanner.totalCount.toLocaleString('fa-IR'))}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                {groupALabel}:{' '}
                <strong className="text-teal-700">{toPersianDigits(sumData.taxpayerBanner.groupACount.toLocaleString('fa-IR'))}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                {groupBLabel}:{' '}
                <strong className="text-amber-700">{toPersianDigits(sumData.taxpayerBanner.groupBCount.toLocaleString('fa-IR'))}</strong>
              </span>
            </div>
          </div>
          <div className="flex items-center gap-2 flex-wrap no-print">
            <button
              type="button"
              onClick={showAllSummaryRecords}
              className="px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 text-xs font-bold cursor-pointer"
            >
              نمایش همه مودیان در خلاصه
            </button>
            <button
              type="button"
              onClick={() => setActiveView('directory')}
              className="px-3 py-1.5 rounded-xl bg-blue-600 text-white hover:bg-blue-700 text-xs font-bold cursor-pointer"
            >
              بازگشت به فهرست مودیان
            </button>
          </div>
        </div>
      )}

      {(activeView === 'groupA' || activeView === 'groupB') && detailData && (
        <div className="rounded-2xl border border-blue-200 border-r-4 border-r-blue-600 bg-gradient-to-l from-blue-50/70 to-white p-4 shadow-2xs flex flex-wrap items-center justify-between gap-4">
          <div className="space-y-2">
            <div className="flex items-center gap-2.5 flex-wrap">
              <span className="bg-blue-600 text-white px-2.5 py-0.5 rounded-lg text-[11px] font-bold">
                جزئیات ردیف انتخاب‌شده
              </span>
              <h3 className="text-sm font-black text-slate-900">{detailData.criteria.taxpayerName}</h3>
            </div>
            <div className="flex flex-wrap gap-2 text-xs text-slate-600">
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                تین سنیم مودی: <strong className="dir-ltr inline-block text-slate-900">{detailData.criteria.tin || '-'}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                منبع مالیاتی: <strong className="text-blue-700">{detailData.criteria.taxSource || '-'}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                سال عملکرد: <strong className="text-blue-700">{detailData.criteria.fiscalYear || '-'}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                اداره سنیم: <strong className="text-slate-900">{detailData.criteria.office || '-'}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                تعداد رکورد منطبق:{' '}
                <strong className="text-slate-900">{toPersianDigits(detailData.criteria.totalMatched.toLocaleString('fa-IR'))}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                {groupALabel}:{' '}
                <strong className="text-teal-700">{toPersianDigits(detailData.criteria.groupACount.toLocaleString('fa-IR'))}</strong>
              </span>
              <span className="bg-white px-2.5 py-1 rounded-lg border border-slate-200">
                {groupBLabel}:{' '}
                <strong className="text-amber-700">{toPersianDigits(detailData.criteria.groupBCount.toLocaleString('fa-IR'))}</strong>
              </span>
            </div>
          </div>
          <div className="flex items-center gap-2 flex-wrap no-print">
            <button
              type="button"
              onClick={() => setActiveView('groupA')}
              className="px-3 py-1.5 rounded-xl border border-teal-300 bg-teal-50 text-teal-800 hover:bg-teal-100 text-xs font-bold cursor-pointer"
            >
              صفحه {groupALabel}
            </button>
            <button
              type="button"
              onClick={() => setActiveView('groupB')}
              className="px-3 py-1.5 rounded-xl border border-amber-300 bg-amber-50 text-amber-800 hover:bg-amber-100 text-xs font-bold cursor-pointer"
            >
              صفحه {groupBLabel}
            </button>
            <button
              type="button"
              onClick={() => setActiveView('summary')}
              className="px-3 py-1.5 rounded-xl bg-blue-600 text-white hover:bg-blue-700 text-xs font-bold cursor-pointer"
            >
              بازگشت به صفحه خلاصه
            </button>
          </div>
        </div>
      )}

      {/* =====================================================================
          VIEW 0: TAXPAYER DIRECTORY LIST
          ===================================================================== */}
      {activeView === 'directory' && (
        <div className="space-y-4">
          <div className="bg-white rounded-2xl border border-slate-200 p-4 shadow-2xs no-print space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="text-xs font-bold text-slate-700 flex items-center gap-1.5">
                <Search className="w-4 h-4 text-indigo-600" />
                <span>جستجو و فیلتر در فهرست مودیان</span>
              </div>
              <div className="flex items-center gap-2 flex-wrap">
                {hasDirFilter && (
                  <button
                    type="button"
                    onClick={() => {
                      setDirSearch('')
                      setDirOffice('')
                      setDirPage(1)
                    }}
                    className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl border border-rose-200 bg-rose-50 text-rose-700 hover:bg-rose-100 text-xs font-bold cursor-pointer"
                  >
                    <RotateCcw className="w-3.5 h-3.5" />
                    <span>پاک کردن فیلترها</span>
                  </button>
                )}
                <button
                  type="button"
                  disabled={exportingType === 'directory'}
                  onClick={() => handleExportCsv('directory')}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-bold shadow-2xs cursor-pointer disabled:opacity-50"
                >
                  {exportingType === 'directory' ? (
                    <Loader2 className="w-3.5 h-3.5 animate-spin" />
                  ) : (
                    <Download className="w-3.5 h-3.5" />
                  )}
                  <span>خروجی CSV فهرست مودیان</span>
                </button>
              </div>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
              <div className="md:col-span-2 space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">
                  جستجو بر اساس نام مودی، تین سنیم یا نام اداره
                </label>
                <input
                  type="text"
                  value={dirSearch}
                  onChange={(e) => setDirSearch(e.target.value)}
                  placeholder="نام مودی یا تین سنیم را وارد کنید..."
                  className={`w-full rounded-xl border px-3 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    dirSearch ? 'border-indigo-500 bg-indigo-50/30' : 'border-slate-300 bg-white'
                  }`}
                />
              </div>

              <div className="space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">فیلتر بر اساس نام اداره سنیم</label>
                <select
                  value={dirOffice}
                  onChange={(e) => {
                    setDirOffice(e.target.value)
                    setDirPage(1)
                  }}
                  className={`w-full rounded-xl border px-3 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    dirOffice ? 'border-indigo-500 bg-indigo-50/30' : 'border-slate-300 bg-white'
                  }`}
                >
                  <option value="">
                    همه ادارات سنیم ({toPersianDigits((dirData?.availableOffices.length ?? 0).toLocaleString('fa-IR'))})
                  </option>
                  {(dirData?.availableOffices || []).map((o) => (
                    <option key={o} value={o}>
                      {o}
                    </option>
                  ))}
                </select>
              </div>
            </div>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            <div className="px-5 py-3.5 border-b border-slate-200 flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-black text-slate-800 flex items-center gap-2 flex-wrap">
                <span>فهرست مودیان</span>
                <span className="text-[11px] font-medium text-slate-500">
                  (برای ورود به صفحه خلاصه پرونده‌های هر مودی، روی «تین سنیم مودی» کلیک کنید)
                </span>
              </h3>
              {dirData && (
                <span className="text-xs font-semibold text-slate-500">
                  نمایش{' '}
                  {toPersianDigits(
                    (dirData.totalCount === 0 ? 0 : (dirData.pageNumber - 1) * dirData.pageSize + 1).toLocaleString('fa-IR')
                  )}{' '}
                  تا{' '}
                  {toPersianDigits(
                    Math.min(dirData.pageNumber * dirData.pageSize, dirData.totalCount).toLocaleString('fa-IR')
                  )}{' '}
                  از {toPersianDigits(dirData.totalCount.toLocaleString('fa-IR'))} مودی
                </span>
              )}
            </div>

            <div className="overflow-x-auto max-h-[65vh]">
              <table className="w-full text-right text-xs whitespace-nowrap border-separate border-spacing-0">
                <thead className="sticky top-0 z-10 bg-indigo-50 text-indigo-950">
                  <tr>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200 w-16">ردیف</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">نام اداره سنیم</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">نام مودی</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">تین سنیم مودی (کلیک کنید)</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">تعداد کل پرونده‌ها</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">{groupALabel}</th>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-indigo-200">{groupBLabel}</th>
                  </tr>
                </thead>
                <tbody>
                  {dirLoading ? (
                    <tr>
                      <td colSpan={7} className="py-12 text-center text-slate-500">
                        <Loader2 className="w-5 h-5 animate-spin inline-block ml-2 text-indigo-600" />
                        در حال بارگذاری فهرست مودیان...
                      </td>
                    </tr>
                  ) : !dirData || dirData.items.length === 0 ? (
                    <tr>
                      <td colSpan={7} className="py-12 text-center text-slate-500">
                        هیچ مودی‌ای با مشخصات جستجوشده یافت نشد.
                      </td>
                    </tr>
                  ) : (
                    dirData.items.map((item, idx) => {
                      const rowNo = (dirData.pageNumber - 1) * dirData.pageSize + idx + 1
                      return (
                        <tr
                          key={`${item.tin}_${item.office}_${idx}`}
                          className="even:bg-slate-50/50 hover:bg-indigo-50/40 transition-colors"
                        >
                          <td className="px-3.5 py-2.5 border-b border-slate-100 text-slate-500 font-semibold">
                            {toPersianDigits(rowNo.toLocaleString('fa-IR'))}
                          </td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100 text-slate-700">{item.office}</td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100 font-bold text-slate-900">
                            {item.taxpayerName}
                          </td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100">
                            <button
                              type="button"
                              onClick={() => openSummaryForTin(item.tin, item.office)}
                              title="کلیک برای ورود به صفحه خلاصه پرونده‌های این مودی"
                              className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-50 border border-indigo-200 text-indigo-700 hover:bg-indigo-600 hover:text-white px-2.5 py-1 text-xs font-bold dir-ltr transition-all cursor-pointer"
                            >
                              <ClipboardList className="w-3.5 h-3.5" />
                              <span>{item.tin}</span>
                            </button>
                          </td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100">
                            <span className="inline-block rounded-full bg-slate-100 border border-slate-300 text-slate-900 px-2.5 py-0.5 text-[11px] font-bold">
                              {toPersianDigits(item.totalCount.toLocaleString('fa-IR'))} پرونده
                            </span>
                          </td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100">
                            <span className="inline-block rounded-full bg-emerald-100 border border-emerald-200 text-emerald-800 px-2.5 py-0.5 text-[11px] font-bold">
                              {toPersianDigits(item.groupACount.toLocaleString('fa-IR'))} قطعی
                            </span>
                          </td>
                          <td className="px-3.5 py-2.5 border-b border-slate-100">
                            <span className="inline-block rounded-full bg-amber-100 border border-amber-200 text-amber-800 px-2.5 py-0.5 text-[11px] font-bold">
                              {toPersianDigits(item.groupBCount.toLocaleString('fa-IR'))} سایر
                            </span>
                          </td>
                        </tr>
                      )
                    })
                  )}
                </tbody>
              </table>
            </div>

            {dirData && dirData.totalCount > 0 && (
              <PaginationBar
                page={dirData.pageNumber}
                totalPages={dirData.totalPages}
                onPageChange={setDirPage}
              />
            )}
          </div>
        </div>
      )}

      {/* =====================================================================
          VIEW 1: SUMMARY TABLE
          ===================================================================== */}
      {activeView === 'summary' && (
        <div className="space-y-4">
          <div className="bg-white rounded-2xl border border-slate-200 p-4 shadow-2xs no-print space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="text-xs font-bold text-slate-700 flex items-center gap-1.5">
                <Search className="w-4 h-4 text-blue-600" />
                <span>فیلترها و جستجوی پیشرفته در صفحه خلاصه</span>
              </div>
              <div className="flex items-center gap-2 flex-wrap">
                {hasSumFilter && (
                  <button
                    type="button"
                    onClick={() => {
                      setSumSearch('')
                      setSumOffice('')
                      setSumSource('')
                      setSumYear('')
                      setSumStatus('')
                      setSumPage(1)
                    }}
                    className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl border border-rose-200 bg-rose-50 text-rose-700 hover:bg-rose-100 text-xs font-bold cursor-pointer"
                  >
                    <RotateCcw className="w-3.5 h-3.5" />
                    <span>پاک کردن فیلترها</span>
                  </button>
                )}
                <button
                  type="button"
                  disabled={exportingType === 'summary'}
                  onClick={() => handleExportCsv('summary')}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-bold shadow-2xs cursor-pointer disabled:opacity-50"
                >
                  {exportingType === 'summary' ? (
                    <Loader2 className="w-3.5 h-3.5 animate-spin" />
                  ) : (
                    <Download className="w-3.5 h-3.5" />
                  )}
                  <span>خروجی CSV (مطابق فیلتر)</span>
                </button>
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-6 gap-2.5">
              <div className="lg:col-span-2 space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">جستجوی سریع</label>
                <input
                  type="text"
                  value={sumSearch}
                  onChange={(e) => setSumSearch(e.target.value)}
                  placeholder="تین مودی، نام مودی، اداره، منبع..."
                  className={`w-full rounded-xl border px-3 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    sumSearch ? 'border-blue-500 bg-blue-50/30' : 'border-slate-300 bg-white'
                  }`}
                />
              </div>

              <div className="space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">نام اداره سنیم</label>
                <select
                  value={sumOffice}
                  onChange={(e) => {
                    setSumOffice(e.target.value)
                    setSumPage(1)
                  }}
                  className={`w-full rounded-xl border px-2.5 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    sumOffice ? 'border-blue-500 bg-blue-50/30' : 'border-slate-300 bg-white'
                  }`}
                >
                  <option value="">
                    همه ادارات ({toPersianDigits((sumData?.filterOptions.offices.length ?? 0).toLocaleString('fa-IR'))})
                  </option>
                  {(sumData?.filterOptions.offices || []).map((o) => (
                    <option key={o} value={o}>
                      {o}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">منبع مالیاتی</label>
                <select
                  value={sumSource}
                  onChange={(e) => {
                    setSumSource(e.target.value)
                    setSumPage(1)
                  }}
                  className={`w-full rounded-xl border px-2.5 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    sumSource ? 'border-blue-500 bg-blue-50/30' : 'border-slate-300 bg-white'
                  }`}
                >
                  <option value="">
                    همه منابع ({toPersianDigits((sumData?.filterOptions.taxSources.length ?? 0).toLocaleString('fa-IR'))})
                  </option>
                  {(sumData?.filterOptions.taxSources || []).map((s) => (
                    <option key={s} value={s}>
                      {s}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">سال عملکرد</label>
                <select
                  value={sumYear}
                  onChange={(e) => {
                    setSumYear(e.target.value)
                    setSumPage(1)
                  }}
                  className={`w-full rounded-xl border px-2.5 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    sumYear ? 'border-blue-500 bg-blue-50/30' : 'border-slate-300 bg-white'
                  }`}
                >
                  <option value="">
                    همه سال‌ها ({toPersianDigits((sumData?.filterOptions.fiscalYears.length ?? 0).toLocaleString('fa-IR'))})
                  </option>
                  {(sumData?.filterOptions.fiscalYears || []).map((y) => (
                    <option key={y} value={y}>
                      {y}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1">
                <label className="block text-[11px] font-bold text-slate-500">وضعیت فعلی</label>
                <select
                  value={sumStatus}
                  onChange={(e) => {
                    setSumStatus(e.target.value)
                    setSumPage(1)
                  }}
                  className={`w-full rounded-xl border px-2.5 py-2 text-xs text-slate-800 focus:outline-hidden ${
                    sumStatus ? 'border-blue-500 bg-blue-50/30' : 'border-slate-300 bg-white'
                  }`}
                >
                  <option value="">همه وضعیت‌های فعلی</option>
                  <option value="__GROUP_A__">گروه اول: {groupALabel}</option>
                  <option value="__GROUP_B__">گروه دوم: {groupBLabel}</option>
                  <optgroup label="وضعیت‌های دقیق موجود">
                    {(sumData?.filterOptions.statuses || []).map((st) => (
                      <option key={st} value={st}>
                        {st}
                      </option>
                    ))}
                  </optgroup>
                </select>
              </div>
            </div>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            <div className="px-5 py-3.5 border-b border-slate-200 flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-black text-slate-800 flex items-center gap-2 flex-wrap">
                <span>جدول خلاصه پرونده‌ها</span>
                <span className="text-[11px] font-medium text-slate-500">
                  (برای نمایش جزئیات دقیق همان ردیف بر اساس تین سنیم، منبع و سال عملکرد، روی ردیف یا تین کلیک کنید)
                </span>
              </h3>
              {sumData && (
                <span className="text-xs font-semibold text-slate-500">
                  نمایش{' '}
                  {toPersianDigits(
                    (sumData.totalCount === 0 ? 0 : (sumData.pageNumber - 1) * sumData.pageSize + 1).toLocaleString('fa-IR')
                  )}{' '}
                  تا{' '}
                  {toPersianDigits(
                    Math.min(sumData.pageNumber * sumData.pageSize, sumData.totalCount).toLocaleString('fa-IR')
                  )}{' '}
                  از {toPersianDigits(sumData.totalCount.toLocaleString('fa-IR'))} رکورد
                </span>
              )}
            </div>

            <div className="overflow-x-auto max-h-[65vh]">
              <table className="w-full text-right text-xs whitespace-nowrap border-separate border-spacing-0">
                <thead className="sticky top-0 z-10 bg-slate-100 text-slate-800">
                  <tr>
                    <th className="px-3.5 py-3 font-bold border-b-2 border-slate-300 w-14">ردیف</th>
                    {(sumData?.columns || []).map((col) => (
                      <th key={col.fieldName} className="px-3.5 py-3 font-bold border-b-2 border-slate-300">
                        {col.persianLabel}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {sumLoading || detailLoading ? (
                    <tr>
                      <td colSpan={(sumData?.columns.length || 9) + 1} className="py-12 text-center text-slate-500">
                        <Loader2 className="w-5 h-5 animate-spin inline-block ml-2 text-blue-600" />
                        {detailLoading ? 'در حال بارگذاری جزئیات ردیف...' : 'در حال بارگذاری جدول خلاصه...'}
                      </td>
                    </tr>
                  ) : !sumData || sumData.rows.length === 0 ? (
                    <tr>
                      <td colSpan={(sumData?.columns.length || 9) + 1} className="py-12 text-center text-slate-500">
                        هیچ پرونده‌ای با فیلترهای انتخاب‌شده یافت نشد.
                      </td>
                    </tr>
                  ) : (
                    sumData.rows.map((row, idx) => {
                      const rowNo = (sumData.pageNumber - 1) * sumData.pageSize + idx + 1
                      return (
                        <tr
                          key={idx}
                          onClick={() => openRowDetails(row)}
                          title="کلیک روی ردیف برای نمایش جزئیات همین تین، منبع و سال عملکرد"
                          className="even:bg-slate-50/50 hover:bg-blue-50/60 transition-colors cursor-pointer"
                        >
                          <td className="px-3.5 py-2.5 border-b border-slate-100 text-slate-500 font-semibold">
                            {toPersianDigits(rowNo.toLocaleString('fa-IR'))}
                          </td>
                          {sumData.columns.map((col) =>
                            renderCell(
                              col,
                              row[col.fieldName],
                              resolvedCfg,
                              col.fieldName === resolvedCfg?.tinField
                                ? () => openRowDetails(row)
                                : undefined
                            )
                          )}
                        </tr>
                      )
                    })
                  )}
                </tbody>
              </table>
            </div>

            {sumData && sumData.totalCount > 0 && (
              <PaginationBar
                page={sumData.pageNumber}
                totalPages={sumData.totalPages}
                onPageChange={setSumPage}
              />
            )}
          </div>
        </div>
      )}

      {/* =====================================================================
          VIEW 2 & 3: DETAIL GROUP A (QATI) & DETAIL GROUP B (OTHER)
          ===================================================================== */}
      {(activeView === 'groupA' || activeView === 'groupB') && detailData && (
        <DetailTableCard
          title={
            activeView === 'groupA'
              ? `صفحه اول جزئیات: پرونده‌های دارای وضعیت «${detailData.groupALabel}»`
              : `صفحه دوم جزئیات: پرونده‌های «${detailData.groupBLabel}»`
          }
          variant={activeView === 'groupA' ? 'teal' : 'amber'}
          columns={activeView === 'groupA' ? detailData.groupAColumns : detailData.groupBColumns}
          rows={activeView === 'groupA' ? detailData.groupARows : detailData.groupBRows}
          resolvedConfig={detailData.resolvedConfig}
          emptyMessage={
            activeView === 'groupA'
              ? `هیچ پرونده‌ای در گروه «${detailData.groupALabel}» برای این تین، منبع و سال عملکرد یافت نشد.`
              : `هیچ پرونده‌ای در گروه «${detailData.groupBLabel}» برای این تین، منبع و سال عملکرد یافت نشد.`
          }
          isExporting={exportingType === activeView}
          onExportCsv={() => handleExportCsv(activeView)}
        />
      )}
      </div>
    </div>
  )
}

function renderCell(
  col: ReportColumnMetadata,
  val: unknown,
  cfg: TaxpayerDrilldownConfig | null | undefined,
  onTinClick?: () => void
) {
  const strVal = val === null || val === undefined || String(val).trim() === '' ? '-' : String(val).trim()

  if (cfg?.tinField && col.fieldName === cfg.tinField && onTinClick) {
    return (
      <td key={col.fieldName} className="px-3.5 py-2.5 border-b border-slate-100">
        <button
          type="button"
          onClick={(e) => {
            e.stopPropagation()
            onTinClick()
          }}
          className="inline-flex items-center gap-1.5 rounded-lg bg-blue-50 border border-blue-200 text-blue-700 hover:bg-blue-600 hover:text-white px-2.5 py-1 text-xs font-bold dir-ltr transition-all cursor-pointer"
        >
          <Search className="w-3 h-3" />
          <span>{strVal}</span>
        </button>
      </td>
    )
  }

  if (cfg?.statusField && col.fieldName === cfg.statusField) {
    const isA = isGroupAStatusClient(val, cfg)
    return (
      <td key={col.fieldName} className="px-3.5 py-2.5 border-b border-slate-100">
        <span
          className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-bold border ${
            isA
              ? 'bg-emerald-100 text-emerald-800 border-emerald-200'
              : 'bg-amber-100 text-amber-800 border-amber-200'
          }`}
        >
          {strVal}
        </span>
      </td>
    )
  }

  if (cfg?.taxSourceField && col.fieldName === cfg.taxSourceField) {
    return (
      <td key={col.fieldName} className="px-3.5 py-2.5 border-b border-slate-100">
        <span className="inline-block rounded-md bg-slate-100 border border-slate-200 text-slate-700 px-2 py-0.5 text-[11px] font-medium">
          {strVal}
        </span>
      </td>
    )
  }

  if (
    col.dataType === 'currency' ||
    col.fieldName === cfg?.principalBalanceField ||
    col.fieldName === cfg?.totalBalanceField
  ) {
    return (
      <td
        key={col.fieldName}
        className="px-3.5 py-2.5 border-b border-slate-100 dir-ltr text-right tabular-nums font-mono text-slate-800"
      >
        {formatMoneyValue(val)}
      </td>
    )
  }

  if (col.dataType === 'id' || col.fieldName === cfg?.tinField) {
    return (
      <td
        key={col.fieldName}
        className="px-3.5 py-2.5 border-b border-slate-100 dir-ltr text-right tabular-nums font-mono text-slate-700"
      >
        {strVal}
      </td>
    )
  }

  return (
    <td key={col.fieldName} className="px-3.5 py-2.5 border-b border-slate-100 text-slate-700">
      {col.fieldName === cfg?.taxpayerNameField ? (
        <strong className="text-slate-900">{strVal}</strong>
      ) : (
        strVal
      )}
    </td>
  )
}

function DetailTableCard({
  title,
  variant,
  columns,
  rows,
  resolvedConfig,
  emptyMessage,
  isExporting,
  onExportCsv,
}: {
  title: string
  variant: 'teal' | 'amber'
  columns: ReportColumnMetadata[]
  rows: Record<string, any>[]
  resolvedConfig: TaxpayerDrilldownConfig
  emptyMessage: string
  isExporting: boolean
  onExportCsv: () => void
}) {
  const headerGradient =
    variant === 'teal'
      ? 'bg-gradient-to-l from-teal-50 to-white text-teal-900'
      : 'bg-gradient-to-l from-amber-50 to-white text-amber-900'
  const theadStyle =
    variant === 'teal'
      ? 'bg-teal-50 text-teal-950 border-teal-200'
      : 'bg-amber-100/80 text-amber-950 border-amber-200'

  return (
    <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
      <div className={`px-5 py-3.5 border-b border-slate-200 flex flex-wrap items-center justify-between gap-2 ${headerGradient}`}>
        <h3 className="text-sm font-black flex items-center gap-2">
          {variant === 'teal' ? <CheckCircle2 className="w-4 h-4 text-teal-700" /> : <Scale className="w-4 h-4 text-amber-700" />}
          <span>{title}</span>
        </h3>
        <button
          type="button"
          disabled={isExporting}
          onClick={onExportCsv}
          className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-bold shadow-2xs cursor-pointer disabled:opacity-50 no-print"
        >
          {isExporting ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Download className="w-3.5 h-3.5" />}
          <span>خروجی CSV این صفحه</span>
        </button>
      </div>

      <div className="overflow-x-auto max-h-[65vh]">
        <table className="w-full text-right text-xs whitespace-nowrap border-separate border-spacing-0">
          <thead className={`sticky top-0 z-10 ${theadStyle}`}>
            <tr>
              <th className="px-3.5 py-3 font-bold border-b-2 border-current/20 w-14">ردیف</th>
              {columns.map((col) => (
                <th key={col.fieldName} className="px-3.5 py-3 font-bold border-b-2 border-current/20">
                  {col.persianLabel}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 ? (
              <tr>
                <td colSpan={columns.length + 1} className="py-12 text-center text-slate-500">
                  {emptyMessage}
                </td>
              </tr>
            ) : (
              rows.map((row, idx) => (
                <tr key={idx} className="even:bg-slate-50/50 hover:bg-blue-50/40 transition-colors">
                  <td className="px-3.5 py-2.5 border-b border-slate-100 text-slate-500 font-semibold">
                    {toPersianDigits((idx + 1).toLocaleString('fa-IR'))}
                  </td>
                  {columns.map((col) => renderCell(col, row[col.fieldName], resolvedConfig))}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function PaginationBar({
  page,
  totalPages,
  onPageChange,
}: {
  page: number
  totalPages: number
  onPageChange: (nextPage: number) => void
}) {
  return (
    <div className="px-5 py-3 border-t border-slate-200 bg-slate-50/70 flex flex-wrap items-center justify-between gap-2 text-xs text-slate-600 no-print">
      <div>
        صفحه <strong>{toPersianDigits(page.toLocaleString('fa-IR'))}</strong> از{' '}
        <strong>{toPersianDigits(totalPages.toLocaleString('fa-IR'))}</strong>
      </div>
      <div className="flex items-center gap-1.5">
        <button
          type="button"
          disabled={page <= 1}
          onClick={() => onPageChange(1)}
          className="px-2.5 py-1 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed font-semibold"
        >
          ابتدا
        </button>
        <button
          type="button"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          className="px-2.5 py-1 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed font-semibold"
        >
          قبلی
        </button>
        <button
          type="button"
          disabled={page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          className="px-2.5 py-1 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed font-semibold"
        >
          بعدی
        </button>
        <button
          type="button"
          disabled={page >= totalPages}
          onClick={() => onPageChange(totalPages)}
          className="px-2.5 py-1 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed font-semibold"
        >
          انتها
        </button>
      </div>
    </div>
  )
}
