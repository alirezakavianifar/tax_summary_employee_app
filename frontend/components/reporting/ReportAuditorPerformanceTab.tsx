'use client'

import React, { useState, useEffect, useMemo } from 'react'
import {
  Award,
  TrendingUp,
  ShieldCheck,
  Clock,
  Briefcase,
  Search,
  Filter,
  RefreshCw,
  Sparkles,
  ChevronDown,
  ChevronUp,
  ChevronLeft,
  ChevronRight,
  ChevronsLeft,
  ChevronsRight,
  ArrowUp,
  ArrowDown,
  ArrowUpDown,
  Building2,
  AlertCircle,
  HelpCircle,
  BarChart3,
  CheckCircle2,
  FileSpreadsheet,
  Scale,
  Users,
  Layers,
  Sliders,
  Calendar,
  X,
} from 'lucide-react'
import { auditorMetricsApi } from '@/lib/api/auditorMetrics'
import {
  AuditorPerformanceMetric,
  AuditorScorecard,
} from '@/types/auditorMetrics'
import { AvailableAuditPeriod, SrsEmployeeScorecard } from '@/types/srsAuditorMetrics'
import type { ReportSrsMetricsConfig } from '@/types/reporting'
import { AuditorScorecardDrawer } from '@/components/reporting/AuditorScorecardDrawer'
import { SrsScorecardMatrixModal } from '@/components/reporting/SrsScorecardMatrixModal'
import { AuditorAvatar } from '@/components/reporting/AuditorAvatar'
import { InlineEditableText } from '@/components/reporting/InlineEditableText'
import { PERSIAN_MONTH_NAMES, toPersianDigits } from '@/lib/jalali'

interface ReportAuditorPerformanceTabProps {
  reportCode: string
  reportActorType?: 'auditor' | 'decree' | 'office' | 'supervisor'
  srsMetricsConfig?: ReportSrsMetricsConfig | null
  onViewAuditorCases?: (auditorName: string) => void
  isInlineEditMode?: boolean
  customLabels?: Record<string, string> | null
  onSaveCustomLabel?: (key: string, nextValue: string) => Promise<void> | void
}

export function ReportAuditorPerformanceTab({
  reportCode,
  reportActorType,
  srsMetricsConfig,
  onViewAuditorCases,
  isInlineEditMode = false,
  customLabels,
  onSaveCustomLabel,
}: ReportAuditorPerformanceTabProps) {
  const labelText = (key: string, fallback: string) => customLabels?.[key]?.trim() || fallback
  const saveLabel = (key: string) => (nextVal: string) => onSaveCustomLabel?.(key, nextVal)
  const isDecree = reportActorType === 'decree' || (reportCode ? reportCode.toUpperCase().includes('REP_2') : false)
  const isOffice = reportActorType === 'office'
  const isSupervisor = reportActorType === 'supervisor'
  const groupByParam = isSupervisor
    ? ('supervisor' as const)
    : isOffice
    ? ('office' as const)
    : undefined
  const entitySingular = isSupervisor ? 'سرممیز' : isDecree ? 'مجری قرار' : isOffice ? 'اداره مالیاتی' : 'حسابرس'
  const entityPlural = isSupervisor ? 'سرممیزان' : isDecree ? 'مجریان قرار' : isOffice ? 'ادارات مالیاتی' : 'حسابرسان'
  const entityUnit = isOffice ? 'اداره' : 'نفر'
  const [evaluationModel, setEvaluationModel] = useState<'srs' | 'legacy'>('srs')
  const [modelConfig, setModelConfig] = useState<{
    enableSrs: boolean
    enableLegacy: boolean
    defaultModel: 'srs' | 'legacy'
  }>({
    enableSrs: true,
    enableLegacy: true,
    defaultModel: 'srs',
  })
  const [scorecards, setScorecards] = useState<AuditorScorecard[]>([])
  const [srsScorecards, setSrsScorecards] = useState<SrsEmployeeScorecard[]>([])
  const [selectedSrsScorecard, setSelectedSrsScorecard] = useState<SrsEmployeeScorecard | null>(null)
  const [metrics, setMetrics] = useState<AuditorPerformanceMetric[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [searchTerm, setSearchTerm] = useState('')
  const [selectedOffice, setSelectedOffice] = useState('all')
  const [selectedAuditorForDrawer, setSelectedAuditorForDrawer] = useState<string | null>(null)
  const [isInsightsExpanded, setIsInsightsExpanded] = useState<boolean>(false)
  const [isExportingVerification, setIsExportingVerification] = useState(false)
  const [availableYears, setAvailableYears] = useState<number[]>([])
  const [availablePeriods, setAvailablePeriods] = useState<AvailableAuditPeriod[]>([])
  const [selectedShamsiYear, setSelectedShamsiYear] = useState<number | 'all'>('all')
  const [selectedShamsiMonth, setSelectedShamsiMonth] = useState<number | 'all'>('all')

  const shamsiYearParam = selectedShamsiYear === 'all' ? undefined : selectedShamsiYear
  const shamsiMonthParam = selectedShamsiMonth === 'all' ? undefined : selectedShamsiMonth

  const activePeriodLabel = useMemo(() => {
    if (selectedShamsiYear !== 'all' && selectedShamsiMonth !== 'all') {
      return `${PERSIAN_MONTH_NAMES[selectedShamsiMonth - 1]} ${toPersianDigits(selectedShamsiYear)}`
    }
    if (selectedShamsiYear !== 'all') {
      return `سال ${toPersianDigits(selectedShamsiYear)}`
    }
    if (selectedShamsiMonth !== 'all') {
      return `${PERSIAN_MONTH_NAMES[selectedShamsiMonth - 1]} (همه سال‌ها)`
    }
    return 'کل دوره'
  }, [selectedShamsiYear, selectedShamsiMonth])

  const periodLookup = useMemo(() => {
    const map = new Map<string, AvailableAuditPeriod>()
    availablePeriods.forEach((p) => {
      map.set(`${p.shamsiYear}-${p.shamsiMonth}`, p)
    })
    return map
  }, [availablePeriods])

  const sortedPeriodsAsc = useMemo(() => {
    return [...availablePeriods].sort((a, b) =>
      a.shamsiYear !== b.shamsiYear ? a.shamsiYear - b.shamsiYear : a.shamsiMonth - b.shamsiMonth
    )
  }, [availablePeriods])

  const currentPeriodIdx = useMemo(() => {
    if (selectedShamsiYear === 'all' || selectedShamsiMonth === 'all') return -1
    return sortedPeriodsAsc.findIndex(
      (p) => p.shamsiYear === selectedShamsiYear && p.shamsiMonth === selectedShamsiMonth
    )
  }, [sortedPeriodsAsc, selectedShamsiYear, selectedShamsiMonth])

  const handleStepPeriod = (delta: -1 | 1) => {
    if (sortedPeriodsAsc.length === 0) return
    if (currentPeriodIdx === -1) {
      const target = delta === -1 ? sortedPeriodsAsc[sortedPeriodsAsc.length - 1] : sortedPeriodsAsc[0]
      setSelectedShamsiYear(target.shamsiYear)
      setSelectedShamsiMonth(target.shamsiMonth)
      return
    }
    const nextIdx = currentPeriodIdx + delta
    if (nextIdx >= 0 && nextIdx < sortedPeriodsAsc.length) {
      const target = sortedPeriodsAsc[nextIdx]
      setSelectedShamsiYear(target.shamsiYear)
      setSelectedShamsiMonth(target.shamsiMonth)
    }
  }

  const handleExportVerificationExcel = async () => {
    try {
      setIsExportingVerification(true)
      await auditorMetricsApi.exportSrsVerificationExcel({
        reportCode: reportCode,
        officeName: selectedOffice === 'all' ? undefined : selectedOffice,
        groupBy: groupByParam,
        shamsiYear: shamsiYearParam,
        shamsiMonth: shamsiMonthParam,
      })
    } catch (err: any) {
      let errorMsg = err?.message || 'خطا در دریافت فایل اکسل راستی‌آزمایی'
      if (err?.response?.data instanceof Blob) {
        try {
          const text = await err.response.data.text()
          const json = JSON.parse(text)
          if (json.error) errorMsg = json.error
        } catch {}
      } else if (err?.response?.data?.error) {
        errorMsg = err.response.data.error
      }
      alert(errorMsg)
    } finally {
      setIsExportingVerification(false)
    }
  }

  // Restore user's insights panel preference from storage
  useEffect(() => {
    try {
      const saved = window.localStorage.getItem('reporting_auditor_insights_expanded')
      if (saved !== null) {
        setIsInsightsExpanded(saved === 'true')
      }
    } catch {
      // Ignore storage access errors
    }
  }, [])

  const toggleInsights = () => {
    setIsInsightsExpanded((prev) => {
      const next = !prev
      try {
        window.localStorage.setItem('reporting_auditor_insights_expanded', String(next))
      } catch {
        // Ignore storage access errors
      }
      return next
    })
  }

  // Pagination & Sorting State
  const [currentPage, setCurrentPage] = useState<number>(1)
  const [pageSize, setPageSize] = useState<number>(15) // 0 indicates 'All'
  const [sortColumn, setSortColumn] = useState<string>('rank')
  const [sortDirection, setSortDirection] = useState<'asc' | 'desc'>('asc')
  const [jumpPageInput, setJumpPageInput] = useState<string>('')

  // Reset to first page when filtering or page size changes
  useEffect(() => {
    setCurrentPage(1)
  }, [searchTerm, selectedOffice, pageSize, evaluationModel, selectedShamsiYear, selectedShamsiMonth])

  // Load available Iranian (Shamsi) year-months and SRS model configuration once per report
  useEffect(() => {
    if (!reportCode) return
    let cancelled = false

    auditorMetricsApi
      .getAvailablePeriods({ reportCode, groupBy: groupByParam })
      .then((res) => {
        if (cancelled || !res) return
        setAvailableYears(res.availableYears || [])
        setAvailablePeriods(res.periods || [])
      })
      .catch((err) => {
        console.warn('Failed to load available Iranian periods:', err)
      })

    auditorMetricsApi
      .getSrsRules()
      .then((rulesData) => {
        if (cancelled || !rulesData) return
        const enableSrs = rulesData.enableSrsModel !== false
        const enableLegacy = rulesData.enableLegacySanimModel !== false
        const configuredDefault = (rulesData.defaultEvaluationModel as 'srs' | 'legacy') || 'srs'
        const effectiveDefault = enableSrs && enableLegacy ? configuredDefault : enableSrs ? 'srs' : 'legacy'

        setModelConfig({
          enableSrs,
          enableLegacy,
          defaultModel: effectiveDefault,
        })
        setEvaluationModel(effectiveDefault)
      })
      .catch((err) => {
        console.warn('Failed to load SRS rule configuration:', err)
      })

    return () => {
      cancelled = true
    }
  }, [reportCode, groupByParam])

  const loadData = async () => {
    try {
      setLoading(true)
      setError(null)
      const [cardsData, metricsData, srsCardsData] = await Promise.all([
        auditorMetricsApi.evaluateAuditors({
          reportCode,
          groupBy: groupByParam,
          shamsiYear: shamsiYearParam,
          shamsiMonth: shamsiMonthParam,
        }),
        auditorMetricsApi.getMetrics(false),
        auditorMetricsApi
          .evaluateAuditorsSrs({
            reportCode,
            groupBy: groupByParam,
            shamsiYear: shamsiYearParam,
            shamsiMonth: shamsiMonthParam,
          })
          .catch((err) => {
            console.warn('SRS evaluation not available for this report:', err)
            return []
          }),
      ])
      setScorecards(cardsData || [])
      setMetrics(metricsData || [])
      setSrsScorecards(srsCardsData || [])
    } catch (err: any) {
      console.error('Failed to load performance data for report:', err)
      setError(
        err?.response?.data?.error ||
          err.message ||
          `خطا در محاسبه شاخص‌های ارزیابی عملکرد ${entityPlural}`
      )
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    if (reportCode) {
      loadData()
    }
  }, [reportCode, groupByParam, selectedShamsiYear, selectedShamsiMonth])

  // Extract distinct offices
  const officeOptions = useMemo(() => {
    const set = new Set<string>()
    scorecards.forEach((s) => {
      if (s.officeName && s.officeName.trim()) set.add(s.officeName.trim())
    })
    srsScorecards.forEach((s) => {
      if (s.officeName && s.officeName.trim()) set.add(s.officeName.trim())
    })
    return Array.from(set).sort()
  }, [scorecards, srsScorecards])

  // Filtered scorecards
  const filteredScorecards = useMemo(() => {
    return scorecards.filter((s) => {
      const matchSearch =
        !searchTerm.trim() ||
        s.auditorName.toLowerCase().includes(searchTerm.toLowerCase().trim()) ||
        (s.auditorNationalId && s.auditorNationalId.includes(searchTerm.trim()))

      const matchOffice =
        selectedOffice === 'all' || s.officeName?.trim() === selectedOffice

      return matchSearch && matchOffice
    })
  }, [scorecards, searchTerm, selectedOffice])

  // Filtered & Sorted SRS scorecards
  const filteredSrsScorecards = useMemo(() => {
    return srsScorecards.filter((s) => {
      const matchSearch =
        !searchTerm.trim() ||
        s.auditorName.toLowerCase().includes(searchTerm.toLowerCase().trim()) ||
        (s.auditorNationalId && s.auditorNationalId.includes(searchTerm.trim()))

      const matchOffice =
        selectedOffice === 'all' || s.officeName?.trim() === selectedOffice

      return matchSearch && matchOffice
    })
  }, [srsScorecards, searchTerm, selectedOffice])

  const sortedSrsScorecards = useMemo(() => {
    return [...filteredSrsScorecards].sort((a, b) => {
      let valA: any = a.provincialRank
      let valB: any = b.provincialRank

      if (sortColumn === 'name') {
        valA = a.auditorName || ''
        valB = b.auditorName || ''
        return sortDirection === 'asc'
          ? valA.localeCompare(valB, 'fa')
          : valB.localeCompare(valA, 'fa')
      } else if (sortColumn === 'cases') {
        valA = a.totalCases || 0
        valB = b.totalCases || 0
      } else if (sortColumn === 'positive') {
        valA = a.totalPositivePoints || 0
        valB = b.totalPositivePoints || 0
      } else if (sortColumn === 'deductions') {
        valA = a.totalNegativeDeductions || 0
        valB = b.totalNegativeDeductions || 0
      } else if (sortColumn === 'score') {
        valA = a.totalScore || 0
        valB = b.totalScore || 0
      } else {
        valA = a.provincialRank || 0
        valB = b.provincialRank || 0
      }

      if (typeof valA === 'number' && typeof valB === 'number') {
        return sortDirection === 'asc' ? valA - valB : valB - valA
      }
      return sortDirection === 'asc' ? (valA > valB ? 1 : -1) : (valA < valB ? 1 : -1)
    })
  }, [filteredSrsScorecards, sortColumn, sortDirection])

  // Sorted scorecards (Legacy model)
  const sortedScorecards = useMemo(() => {
    return [...filteredScorecards].sort((a, b) => {
      let valA: any = a.provincialRank
      let valB: any = b.provincialRank

      if (sortColumn === 'name') {
        valA = a.auditorName || ''
        valB = b.auditorName || ''
        return sortDirection === 'asc'
          ? valA.localeCompare(valB, 'fa')
          : valB.localeCompare(valA, 'fa')
      } else if (sortColumn === 'cases') {
        valA = a.totalAssignedCases || 0
        valB = b.totalAssignedCases || 0
      } else if (sortColumn === 'assessed') {
        valA = a.totalAssessedAmount || 0
        valB = b.totalAssessedAmount || 0
      } else if (sortColumn === 'final') {
        valA = a.totalFinalAmount || 0
        valB = b.totalFinalAmount || 0
      } else if (sortColumn === 'score') {
        valA = a.compositeScore || 0
        valB = b.compositeScore || 0
      } else {
        // default rank
        valA = a.provincialRank || 0
        valB = b.provincialRank || 0
      }

      if (typeof valA === 'number' && typeof valB === 'number') {
        return sortDirection === 'asc' ? valA - valB : valB - valA
      }
      return sortDirection === 'asc' ? (valA > valB ? 1 : -1) : (valA < valB ? 1 : -1)
    })
  }, [filteredScorecards, sortColumn, sortDirection])

  // Pagination calculations
  const totalRowCount = evaluationModel === 'srs' ? sortedSrsScorecards.length : sortedScorecards.length
  const effectivePageSize = pageSize > 0 ? pageSize : totalRowCount || 1
  const totalPages = pageSize > 0 ? Math.max(1, Math.ceil(totalRowCount / pageSize)) : 1
  const safePage = Math.min(Math.max(1, currentPage), totalPages)

  const paginatedScorecards = useMemo(() => {
    if (pageSize <= 0) return sortedScorecards
    const start = (safePage - 1) * pageSize
    return sortedScorecards.slice(start, start + pageSize)
  }, [sortedScorecards, safePage, pageSize])

  const paginatedSrsScorecards = useMemo(() => {
    if (pageSize <= 0) return sortedSrsScorecards
    const start = (safePage - 1) * pageSize
    return sortedSrsScorecards.slice(start, start + pageSize)
  }, [sortedSrsScorecards, safePage, pageSize])

  const startRow = totalRowCount > 0 ? (safePage - 1) * effectivePageSize + 1 : 0
  const endRow = Math.min(safePage * effectivePageSize, totalRowCount)

  const getPageNumbers = () => {
    const delta = 2
    const range: (number | 'ellipsis')[] = []
    for (let i = 1; i <= totalPages; i++) {
      if (i === 1 || i === totalPages || (i >= safePage - delta && i <= safePage + delta)) {
        range.push(i)
      } else if (range[range.length - 1] !== 'ellipsis') {
        range.push('ellipsis')
      }
    }
    return range
  }

  const handleJumpPage = (e: React.FormEvent) => {
    e.preventDefault()
    const pageNum = parseInt(
      jumpPageInput.replace(/[۰-۹]/g, (d) => String.fromCharCode(d.charCodeAt(0) - 1728)),
      10
    )
    if (!isNaN(pageNum) && pageNum >= 1 && pageNum <= totalPages) {
      setCurrentPage(pageNum)
      setJumpPageInput('')
    }
  }

  type SortColumnType = 'rank' | 'name' | 'cases' | 'assessed' | 'final' | 'score' | 'positive' | 'deductions'

  const handleSort = (column: SortColumnType) => {
    if (sortColumn === column) {
      setSortDirection((prev) => (prev === 'asc' ? 'desc' : 'asc'))
    } else {
      setSortColumn(column)
      setSortDirection(column === 'rank' || column === 'name' ? 'asc' : 'desc')
    }
    setCurrentPage(1)
  }

  const renderSortIcon = (column: SortColumnType) => {
    if (sortColumn !== column) {
      return (
        <ArrowUpDown className="w-3 h-3 text-slate-300 group-hover/th:text-slate-500 transition-colors inline-block" />
      )
    }
    return sortDirection === 'asc' ? (
      <ArrowUp className="w-3.5 h-3.5 text-amber-600 inline-block" />
    ) : (
      <ArrowDown className="w-3.5 h-3.5 text-amber-600 inline-block" />
    )
  }

  // Aggregated Statistics for Top KPI Cards
  const stats = useMemo(() => {
    if (scorecards.length === 0) {
      return {
        totalAuditors: 0,
        totalAssigned: 0,
        totalCompleted: 0,
        totalDeclared: 0,
        totalAssessed: 0,
        totalFinal: 0,
        avgScore: 0,
        tierA: 0,
        tierB: 0,
        tierC: 0,
        tierD: 0,
      }
    }

    const totalAuditors = scorecards.length
    const totalAssigned = scorecards.reduce((sum, s) => sum + s.totalAssignedCases, 0)
    const totalCompleted = scorecards.reduce((sum, s) => sum + s.completedCases, 0)
    const totalDeclared = scorecards.reduce((sum, s) => sum + s.totalDeclaredAmount, 0)
    const totalAssessed = scorecards.reduce((sum, s) => sum + s.totalAssessedAmount, 0)
    const totalFinal = scorecards.reduce((sum, s) => sum + s.totalFinalAmount, 0)
    const avgScore = scorecards.reduce((sum, s) => sum + s.compositeScore, 0) / totalAuditors

    const tierA = scorecards.filter((s) => s.performanceTier === 'A').length
    const tierB = scorecards.filter((s) => s.performanceTier === 'B').length
    const tierC = scorecards.filter((s) => s.performanceTier === 'C').length
    const tierD = scorecards.filter((s) => s.performanceTier === 'D').length

    return {
      totalAuditors,
      totalAssigned,
      totalCompleted,
      totalDeclared,
      totalAssessed,
      totalFinal,
      avgScore: Math.round(avgScore * 10) / 10,
      tierA,
      tierB,
      tierC,
      tierD,
    }
  }, [scorecards])

  const formatRials = (amount: number) => {
    if (Math.abs(amount) >= 1_000_000_000_000) {
      return `${toPersianDigits((amount / 1_000_000_000_000).toFixed(2))} همت`
    }
    if (Math.abs(amount) >= 1_000_000_000) {
      return `${toPersianDigits((amount / 1_000_000_000).toFixed(1))} میلیارد`
    }
    if (Math.abs(amount) >= 1_000_000) {
      return `${toPersianDigits((amount / 1_000_000).toFixed(0))} میلیون`
    }
    return `${toPersianDigits(amount.toLocaleString())} ریال`
  }

  const getMetricIcon = (code: string) => {
    switch (code) {
      case 'AUD_SPEED_NOTICE':
      case 'METRIC_SPEED_NOTICE':
        return <Clock className="w-5 h-5 text-sky-600" />
      case 'AUD_GAP_DISCOVERY':
      case 'METRIC_TAX_GAP_DISCOVERY':
        return <TrendingUp className="w-5 h-5 text-emerald-600" />
      case 'AUD_NOTICE_STABILITY':
      case 'METRIC_DEFENSIBILITY':
        return <ShieldCheck className="w-5 h-5 text-indigo-600" />
      case 'AUD_FINALITY_RATE':
      case 'METRIC_FINALITY_RATE':
        return <CheckCircle2 className="w-5 h-5 text-teal-600" />
      case 'AUD_HIGH_RISK_SHARE':
      case 'METRIC_RISK_COMPLEXITY':
        return <Sparkles className="w-5 h-5 text-amber-600" />
      case 'AUD_THROUGHPUT':
      case 'METRIC_THROUGHPUT':
      default:
        return <Briefcase className="w-5 h-5 text-purple-600" />
    }
  }

  const getTierBadge = (tier: 'A' | 'B' | 'C' | 'D', titleFa: string) => {
    switch (tier) {
      case 'A':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-extrabold bg-emerald-100 text-emerald-800 border border-emerald-300">
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-500 animate-pulse"></span>
            رتبه A • {titleFa}
          </span>
        )
      case 'B':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-bold bg-blue-100 text-blue-800 border border-blue-300">
            رتبه B • {titleFa}
          </span>
        )
      case 'C':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-bold bg-amber-100 text-amber-800 border border-amber-300">
            رتبه C • {titleFa}
          </span>
        )
      case 'D':
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-bold bg-rose-100 text-rose-800 border border-rose-300">
            رتبه D • {titleFa}
          </span>
        )
    }
  }

  const getRankBadge = (rank: number) => {
    if (rank === 1) {
      return (
        <span className="inline-flex items-center justify-center w-7 h-7 rounded-full bg-amber-400 text-slate-900 font-black text-xs shadow-xs border border-amber-500">
          🥇 ۱
        </span>
      )
    }
    if (rank === 2) {
      return (
        <span className="inline-flex items-center justify-center w-7 h-7 rounded-full bg-slate-300 text-slate-900 font-black text-xs shadow-xs border border-slate-400">
          🥈 ۲
        </span>
      )
    }
    if (rank === 3) {
      return (
        <span className="inline-flex items-center justify-center w-7 h-7 rounded-full bg-amber-700 text-white font-black text-xs shadow-xs border border-amber-800">
          🥉 ۳
        </span>
      )
    }
    return (
      <span className="font-mono text-xs font-bold text-slate-500">
        {toPersianDigits(rank)}
      </span>
    )
  }

  const getDecreeMetricOverrides = (code: string) => {
    switch (code) {
      case 'METRIC_DEFENSIBILITY':
      case 'AUD_NOTICE_STABILITY':
        return {
          title: 'نرخ تایید و استحکام گزارش‌های قرار',
          categoryTitle: 'کیفیت گزارش قرار',
        }
      case 'METRIC_FINALITY_RATE':
      case 'AUD_FINALITY_RATE':
        return {
          title: 'درصد قرارهای تکمیل و ثبت گزارش شده',
          categoryTitle: 'نرخ تکمیل قرار',
        }
      case 'METRIC_TAX_GAP_DISCOVERY':
      case 'AUD_GAP_DISCOVERY':
        return {
          title: 'مجموع اصل مالیات مورد دادرسی',
          categoryTitle: 'ارزش مالیاتی قرارها',
        }
      case 'METRIC_SPEED_NOTICE':
      case 'AUD_SPEED_NOTICE':
        return {
          title: 'میانگین روزهای اجرای قرار (تخصیص تا ثبت)',
          categoryTitle: 'سرعت اجرای قرار',
        }
      case 'METRIC_THROUGHPUT':
      case 'AUD_THROUGHPUT':
        return {
          title: 'حجم قرارهای رسیدگی‌شده توسط مجری',
          categoryTitle: 'بازدهی و ظرفیت',
        }
      case 'METRIC_RISK_COMPLEXITY':
      case 'AUD_HIGH_RISK_SHARE':
        return {
          title: 'سهم قرارهای مراحل تجدیدنظر و هم‌عرض',
          categoryTitle: 'پیچیدگی مرحله اعتراض',
        }
      default:
        return null
    }
  }

  if (loading) {
    return (
      <div className="bg-white rounded-2xl border border-slate-200/90 p-12 text-center shadow-xs space-y-4">
        <RefreshCw className="w-8 h-8 text-amber-600 animate-spin mx-auto" />
        <p className="text-sm font-bold text-slate-700">
          {`در حال پردازش هوشمند ریزداده‌ها و محاسبه کارنامه عملکرد ${entityPlural}...`}
        </p>
        <p className="text-xs text-slate-400">
          {isDecree
            ? 'نگاشت خودکار ۱۰,۳۰۰+ فقره قرار دادرسی و تطبیق با ۵ شاخص تخصصی اجرای قرار'
            : isOffice
            ? 'نگاشت خودکار پرونده‌ها به تفکیک ادارات امور مالیاتی و محاسبه شاخص‌های مصوب'
            : 'نگاشت خودکار ۲۹,۰۰۰+ پرونده و تطبیق با ۵ شاخص ارزیابی مصوب سازمانی'}
        </p>
      </div>
    )
  }

  if (error) {
    return (
      <div className="bg-rose-50 border border-rose-200 rounded-2xl p-6 text-center space-y-3">
        <AlertCircle className="w-8 h-8 text-rose-600 mx-auto" />
        <p className="text-sm font-bold text-rose-800">{error}</p>
        <button
          onClick={loadData}
          className="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-semibold rounded-xl bg-white text-rose-700 border border-rose-300 hover:bg-rose-100 transition-all cursor-pointer shadow-2xs"
        >
          <RefreshCw className="w-3.5 h-3.5" />
          <span>تلاش مجدد</span>
        </button>
      </div>
    )
  }

  return (
    <div className="space-y-4">
      {/* Collapsible Executive Insights Tray */}
      <div className="bg-white border border-slate-200/90 rounded-2xl shadow-xs overflow-hidden transition-all">
        {/* Toggle Ribbon Header */}
        <div className="p-3 sm:px-4 sm:py-2.5 flex flex-col md:flex-row md:items-center justify-between gap-2.5 bg-gradient-to-r from-amber-500/5 via-slate-50/60 to-white">
          <div className="flex items-center gap-2.5 flex-wrap">
            <button
              type="button"
              onClick={toggleInsights}
              className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-black transition-all cursor-pointer shadow-2xs ${
                isInsightsExpanded
                  ? 'bg-amber-600 text-white hover:bg-amber-700'
                  : 'bg-amber-500/10 hover:bg-amber-500/20 text-amber-900 border border-amber-300/70'
              }`}
              title={isInsightsExpanded ? 'بستن پنل شاخص‌ها و سکوی افتخار' : 'نمایش کامل شاخص‌ها و سکوی افتخار'}
            >
              <Award className={`w-3.5 h-3.5 ${isInsightsExpanded ? 'text-amber-200' : 'text-amber-600'}`} />
              <InlineEditableText
                value={labelText(
                  'perf_kpi_banner',
                  isDecree
                    ? 'داشبورد شاخص‌های کلیدی و سکوی افتخار مجریان (KPI)'
                    : isOffice
                    ? 'داشبورد شاخص‌های کلیدی و سکوی افتخار ادارات مالیاتی (KPI)'
                    : 'داشبورد شاخص‌های کلیدی و سکوی افتخار حسابرسان (KPI)'
                )}
                defaultValue={
                  isDecree
                    ? 'داشبورد شاخص‌های کلیدی و سکوی افتخار مجریان (KPI)'
                    : isOffice
                    ? 'داشبورد شاخص‌های کلیدی و سکوی افتخار ادارات مالیاتی (KPI)'
                    : 'داشبورد شاخص‌های کلیدی و سکوی افتخار حسابرسان (KPI)'
                }
                isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                onSave={saveLabel('perf_kpi_banner')}
              />
              {isInsightsExpanded ? (
                <ChevronUp className="w-3.5 h-3.5 mr-0.5" />
              ) : (
                <ChevronDown className="w-3.5 h-3.5 mr-0.5" />
              )}
            </button>

            {/* Micro-metrics pills (always visible in ribbon) */}
            <div className="flex items-center gap-1.5 flex-wrap text-[11px] font-bold">
              <span className="px-2 py-0.5 rounded-lg bg-slate-100 text-slate-700 border border-slate-200/60 font-mono">
                {`${toPersianDigits(scorecards.length)} ${isDecree ? 'مجری' : entityUnit === 'اداره' ? 'اداره' : 'حسابرس'}`}
              </span>
              <span className="px-2 py-0.5 rounded-lg bg-slate-100 text-slate-700 border border-slate-200/60 font-mono">
                {isDecree
                  ? `${toPersianDigits(stats.totalAssigned.toLocaleString())} فقره قرار`
                  : `${toPersianDigits(stats.totalAssigned.toLocaleString())} پرونده`}
              </span>
              <span className="hidden sm:inline-flex items-center gap-1 px-2 py-0.5 rounded-lg bg-emerald-50 text-emerald-800 border border-emerald-200/70 font-mono">
                <span>رتبه A:</span>
                <span>{toPersianDigits(stats.tierA)} {entityUnit}</span>
              </span>
              <span className="hidden sm:inline-flex items-center gap-1 px-2 py-0.5 rounded-lg bg-blue-50 text-blue-800 border border-blue-200/70 font-mono">
                <span>رتبه B:</span>
                <span>{toPersianDigits(stats.tierB)} {entityUnit}</span>
              </span>
              {stats.totalAssessed > 0 && (
                <span className="hidden md:inline-flex items-center gap-1 px-2 py-0.5 rounded-lg bg-amber-50 text-amber-900 border border-amber-200/70 font-mono">
                  <span>تثبیت:</span>
                  <span>{toPersianDigits(((stats.totalFinal / stats.totalAssessed) * 100).toFixed(1))}٪</span>
                </span>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2 self-end md:self-auto shrink-0">
            <button
              type="button"
              onClick={loadData}
              disabled={loading}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-xl bg-white text-slate-700 border border-slate-200 hover:bg-slate-50 transition-all cursor-pointer shadow-2xs"
              title="محاسبه مجدد شاخص‌های ارزیابی ۳۶۰ درجه"
            >
              <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin text-amber-600' : ''}`} />
              <span className="hidden sm:inline">محاسبه مجدد</span>
            </button>
          </div>
        </div>

        {/* Collapsible Content: 6 KPI Cards + Tiers + Podium (+ Decree if applicable) */}
        {isInsightsExpanded && (
          <div className="p-4 sm:p-5 border-t border-slate-200/80 space-y-5 bg-slate-50/40 animate-in fade-in slide-in-from-top-1 duration-200">
            {/* Active KPI Cards Grid */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-3.5">
        {metrics.map((metric) => {
          // Average / aggregate value of this metric across all auditors/supervisors
          let avgVal = 0
          if (scorecards.length > 0) {
            if (metric.metricCode === 'METRIC_DEFENSIBILITY' || metric.metricCode === 'AUD_NOTICE_STABILITY') {
              const totalFinal = scorecards.reduce((sum, s) => sum + s.totalFinalAmount, 0)
              const totalAssessed = scorecards.reduce((sum, s) => sum + s.totalAssessedAmount, 0)
              avgVal = totalAssessed > 0 ? (totalFinal / totalAssessed) * 100 : 0
            } else if (metric.metricCode === 'METRIC_FINALITY_RATE' || metric.metricCode === 'AUD_FINALITY_RATE') {
              const totalFinalized = scorecards.reduce((sum, s) => sum + (s.finalizedCasesCount || 0), 0)
              const totalCases = scorecards.reduce((sum, s) => sum + s.totalAssignedCases, 0)
              avgVal = totalCases > 0 ? (totalFinalized / totalCases) * 100 : 0
            } else {
              const vals = scorecards
                .map((s) => s.metricValues.find((m) => m.metricCode === metric.metricCode)?.rawValue)
                .filter((v): v is number => typeof v === 'number')

              if (vals.length > 0) {
                avgVal = vals.reduce((a, b) => a + b, 0) / vals.length
              }
            }
          }

          const decreeOverride = isDecree ? getDecreeMetricOverrides(metric.metricCode) : null
          const displayTitle = decreeOverride?.title || metric.title
          const displayCategory = decreeOverride?.categoryTitle || metric.categoryTitle

          return (
            <div
              key={metric.id}
              className="bg-white p-4 rounded-2xl border border-slate-200/80 shadow-xs hover:border-amber-300 transition-all"
            >
              <div className="flex items-center justify-between mb-2">
                <span className="text-[11px] font-bold text-slate-500">
                  {displayCategory}
                </span>
                <div className="p-1.5 rounded-lg bg-slate-50 border border-slate-100">
                  {getMetricIcon(metric.metricCode)}
                </div>
              </div>

              <div className="text-xs font-extrabold text-slate-800 line-clamp-1 mb-2">
                {displayTitle}
              </div>

              <div className="flex items-baseline justify-between mb-1">
                <span className="text-lg font-black text-slate-900 font-mono">
                  {metric.unit === 'ریال'
                    ? formatRials(avgVal)
                    : `${toPersianDigits(avgVal.toFixed(1))} ${metric.unit}`}
                </span>
                <span className="text-[10px] font-bold text-slate-400">
                  میانگین استانی
                </span>
              </div>

              <div className="flex items-center justify-between text-[10px] text-slate-500 pt-2 border-t border-slate-100 mt-2">
                <span>وزن: {toPersianDigits(metric.weightPercentage)}٪</span>
                <span>هدف: {toPersianDigits(metric.targetValue)} {metric.unit}</span>
              </div>
            </div>
          )
        })}
      </div>

      {/* Summary Scorecard Tier Distribution */}
      <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 bg-white p-4 rounded-2xl border border-slate-200/80 shadow-xs">
        <div className="flex items-center gap-3 p-3 rounded-xl bg-emerald-50/60 border border-emerald-100">
          <div className="w-9 h-9 rounded-xl bg-emerald-500 text-white flex items-center justify-center font-black text-sm">
            A
          </div>
          <div>
            <div className="text-xs font-bold text-emerald-900">
              {`${entityPlural} ممتاز`}
            </div>
            <div className="text-lg font-black text-emerald-700 font-mono">
              {toPersianDigits(stats.tierA)} <span className="text-xs font-normal">{entityUnit}</span>
            </div>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-xl bg-blue-50/60 border border-blue-100">
          <div className="w-9 h-9 rounded-xl bg-blue-500 text-white flex items-center justify-center font-black text-sm">
            B
          </div>
          <div>
            <div className="text-xs font-bold text-blue-900">عملکرد مطلوب</div>
            <div className="text-lg font-black text-blue-700 font-mono">
              {toPersianDigits(stats.tierB)} <span className="text-xs font-normal">{entityUnit}</span>
            </div>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-xl bg-amber-50/60 border border-amber-100">
          <div className="w-9 h-9 rounded-xl bg-amber-500 text-white flex items-center justify-center font-black text-sm">
            C
          </div>
          <div>
            <div className="text-xs font-bold text-amber-900">عملکرد متوسط</div>
            <div className="text-lg font-black text-amber-700 font-mono">
              {toPersianDigits(stats.tierC)} <span className="text-xs font-normal">{entityUnit}</span>
            </div>
          </div>
        </div>

        <div className="flex items-center gap-3 p-3 rounded-xl bg-rose-50/60 border border-rose-100">
          <div className="w-9 h-9 rounded-xl bg-rose-500 text-white flex items-center justify-center font-black text-sm">
            D
          </div>
          <div>
            <div className="text-xs font-bold text-rose-900">
              {isDecree ? 'نیازمند تسریع و پیگیری' : 'نیازمند بهبود'}
            </div>
            <div className="text-lg font-black text-rose-700 font-mono">
              {toPersianDigits(stats.tierD)} <span className="text-xs font-normal">{entityUnit}</span>
            </div>
          </div>
        </div>
      </div>

      {/* Top 3 Provincial Champions Podium Spotlight */}
      {scorecards.length >= 3 && !searchTerm && selectedOffice === 'all' && (
        <div className="bg-gradient-to-br from-slate-900 via-slate-800 to-amber-950/40 p-5 rounded-3xl border border-slate-700/60 shadow-xl text-white relative overflow-hidden">
          <div className="flex items-center justify-between mb-4 relative z-10 flex-wrap gap-2">
            <div className="flex items-center gap-2.5">
              <div className="w-8 h-8 rounded-xl bg-amber-400/20 border border-amber-400/30 flex items-center justify-center text-amber-300">
                <Award className="w-4 h-4" />
              </div>
              <div>
                <h4 className="text-sm font-black text-amber-200">
                  {isDecree
                    ? 'پیشتازان برتر اجرای قرار و دادرسی مالیاتی استان خوزستان'
                    : isOffice
                    ? 'ادارات مالیاتی پیشتاز استان خوزستان'
                    : 'پیشتازان برتر رسیدگی و ارزیابی استان خوزستان'}
                </h4>
                <p className="text-[11px] text-slate-400">
                  {isDecree
                    ? 'مجریان و سرپرستان حائز بالاترین امتیاز تراز شده در اجرای قرارهای دادرسی سنیم'
                    : isOffice
                    ? 'ادارات امور مالیاتی حائز بالاترین امتیاز عملکرد در رسیدگی به پرونده‌های مالیاتی'
                    : 'حسابرسان حائز بالاترین امتیاز تراز شده در سامانه یکپارچه سنیم'}
                </p>
              </div>
            </div>
            <span className="text-xs px-2.5 py-1 rounded-full bg-amber-400/10 text-amber-300 border border-amber-400/20 font-bold">
              {isDecree ? 'سکوی افتخار مجریان قرار' : isOffice ? 'سکوی افتخار ادارات مالیاتی' : 'سکوی افتخار حسابرسی'}
            </span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 relative z-10">
            {(evaluationModel === 'srs' && srsScorecards.length >= 3 ? srsScorecards : scorecards).slice(0, 3).map((top: any, idx) => {
              const rank = idx + 1
              const rankColor =
                rank === 1
                  ? 'border-amber-400/40 bg-gradient-to-b from-amber-500/10 to-transparent'
                  : rank === 2
                  ? 'border-slate-400/40 bg-gradient-to-b from-slate-400/10 to-transparent'
                  : 'border-amber-700/40 bg-gradient-to-b from-amber-700/10 to-transparent'

              const scoreDisplay = evaluationModel === 'srs'
                ? `${toPersianDigits((top.totalScore || 0).toFixed(1))} امتیاز`
                : toPersianDigits(top.compositeScore.toFixed(1))

              return (
                <div
                  key={top.auditorName}
                  onClick={() => {
                    if (evaluationModel === 'srs') {
                      setSelectedSrsScorecard(top)
                    } else {
                      setSelectedAuditorForDrawer(top.auditorName)
                    }
                  }}
                  className={`p-3.5 rounded-2xl border ${rankColor} backdrop-blur-xs flex items-center gap-3.5 hover:bg-white/5 transition-all cursor-pointer group`}
                >
                  <AuditorAvatar
                    auditorName={top.auditorName}
                    nationalId={top.auditorNationalId}
                    photoUrl={top.photoUrl}
                    size="lg"
                    rank={rank}
                    tier={top.performanceTier}
                    showLightbox={true}
                    className="group-hover:scale-105 transition-transform"
                  />
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center justify-between gap-1">
                      <span className="font-extrabold text-sm text-white group-hover:text-amber-300 transition-colors truncate">
                        {top.auditorName}
                      </span>
                      <span className="font-mono font-black text-xs text-amber-400">
                        {scoreDisplay}
                      </span>
                    </div>
                    <div className="text-[11px] text-slate-300 truncate mt-0.5">
                      {top.officeName || 'اداره کل'}
                    </div>
                    <div className="flex items-center gap-2 text-[10px] text-slate-400 mt-1 font-mono">
                      <span>
                        {toPersianDigits(evaluationModel === 'srs' ? top.totalCases : top.totalAssignedCases)} {isDecree ? 'قرار' : 'پرونده'}
                      </span>
                      {evaluationModel === 'srs' ? (
                        <>
                          <span>•</span>
                          <span className="text-emerald-400">
                            +{toPersianDigits((top.totalPositivePoints || 0).toFixed(1))}
                          </span>
                          <span>•</span>
                          <span className="text-rose-400">
                            -{toPersianDigits((top.totalNegativeDeductions || 0).toFixed(1))}
                          </span>
                        </>
                      ) : (
                        <>
                          <span>•</span>
                          <span className="text-emerald-400">
                            {toPersianDigits(top.completedCases)} {isDecree ? 'ثبت گزارش' : 'مختومه'}
                          </span>
                        </>
                      )}
                    </div>
                  </div>
                </div>
              )
            })}
          </div>
        </div>
      )}

      {/* Dispute Resolution Board Composition Widget (Only for Decrees) */}
      {isDecree && (
        <div className="bg-white p-5 rounded-3xl border border-slate-200/80 shadow-xs space-y-3">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 border-b border-slate-100 pb-3">
            <div className="flex items-center gap-2.5">
              <div className="p-2 rounded-xl bg-indigo-50 border border-indigo-100 text-indigo-700">
                <Scale className="w-5 h-5" />
              </div>
              <div>
                <h4 className="text-sm font-black text-slate-800">
                  ترکیب اعضای هیات‌های حل اختلاف مالیاتی صادرکننده قرار
                </h4>
                <p className="text-[11px] text-slate-500">
                  توزیع قرارهای صادره در مراجع دادرسی مالیاتی استان خوزستان بر اساس بندهای سه‌گانه ماده ۲۴۴ قانون مالیات‌های مستقیم
                </p>
              </div>
            </div>
            <span className="text-xs font-bold px-3 py-1 rounded-full bg-slate-100 text-slate-700 font-mono">
              ماده ۲۴۴ ق.م.م
            </span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 pt-1">
            <div className="p-3.5 rounded-2xl bg-gradient-to-br from-indigo-50/70 to-indigo-100/30 border border-indigo-200/70 flex items-center justify-between">
              <div className="flex items-center gap-3">
                <div className="w-9 h-9 rounded-xl bg-indigo-600 text-white flex items-center justify-center shadow-xs">
                  <Scale className="w-4 h-4" />
                </div>
                <div>
                  <div className="text-xs font-black text-indigo-950">بند ۱ - قضات دادگستری</div>
                  <div className="text-[11px] text-indigo-700">نمایندگان محترم قوه قضائیه</div>
                </div>
              </div>
              <div className="text-right font-mono">
                <div className="text-base font-black text-indigo-900">{toPersianDigits(35)}</div>
                <div className="text-[10px] text-indigo-600">قاضی صادرکننده</div>
              </div>
            </div>

            <div className="p-3.5 rounded-2xl bg-gradient-to-br from-teal-50/70 to-teal-100/30 border border-teal-200/70 flex items-center justify-between">
              <div className="flex items-center gap-3">
                <div className="w-9 h-9 rounded-xl bg-teal-600 text-white flex items-center justify-center shadow-xs">
                  <Building2 className="w-4 h-4" />
                </div>
                <div>
                  <div className="text-xs font-black text-teal-950">بند ۲ - سازمان امور مالیاتی</div>
                  <div className="text-[11px] text-teal-700">نمایندگان امور مالیاتی استان</div>
                </div>
              </div>
              <div className="text-right font-mono">
                <div className="text-base font-black text-teal-900">{toPersianDigits(76)}</div>
                <div className="text-[10px] text-teal-600">نماینده اداری</div>
              </div>
            </div>

            <div className="p-3.5 rounded-2xl bg-gradient-to-br from-amber-50/70 to-amber-100/30 border border-amber-200/70 flex items-center justify-between">
              <div className="flex items-center gap-3">
                <div className="w-9 h-9 rounded-xl bg-amber-600 text-white flex items-center justify-center shadow-xs">
                  <Users className="w-4 h-4" />
                </div>
                <div>
                  <div className="text-xs font-black text-amber-950">بند ۳ - اتاق‌ها و مجامع</div>
                  <div className="text-[11px] text-amber-700">اتاق بازرگانی، اصناف و جامعه حسابداران</div>
                </div>
              </div>
              <div className="text-right font-mono">
                <div className="text-base font-black text-amber-900">{toPersianDigits(110)}</div>
                <div className="text-[10px] text-amber-600">نماینده اصناف و تشکل‌ها</div>
              </div>
            </div>
          </div>
        </div>
      )}
          </div>
        )}
      </div>

      {/* Leaderboard Section Header & Filters */}
      <div className="bg-white p-5 rounded-2xl border border-slate-200/80 shadow-xs space-y-4">
        {/* Model Indicator / Switcher */}
        {modelConfig.enableSrs && modelConfig.enableLegacy ? (
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-slate-50 p-2.5 rounded-xl border border-slate-200">
            <div className="flex items-center gap-1.5 p-1 bg-white rounded-lg border border-slate-200 shadow-2xs w-fit">
              <button
                type="button"
                onClick={() => {
                  setEvaluationModel('srs')
                  setCurrentPage(1)
                }}
                className={`flex items-center gap-1.5 px-3 py-1.5 rounded-md text-xs font-bold transition-all cursor-pointer ${
                  evaluationModel === 'srs'
                    ? 'bg-indigo-600 text-white shadow-xs'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                <Layers className="w-3.5 h-3.5" />
                <InlineEditableText
                  value={labelText('perf_model_srs', 'دستورالعمل مصوب ارزیابی عملکرد (SRS)')}
                  defaultValue="دستورالعمل مصوب ارزیابی عملکرد (SRS)"
                  isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                  onSave={saveLabel('perf_model_srs')}
                />
                <span className="px-1.5 py-0.2 rounded-md bg-white/20 text-[10px] font-mono">
                  <InlineEditableText
                    value={labelText('perf_model_srs_badge', 'ماتریس ۸×۷')}
                    defaultValue="ماتریس ۸×۷"
                    isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                    onSave={saveLabel('perf_model_srs_badge')}
                  />
                </span>
              </button>

              <button
                type="button"
                onClick={() => {
                  setEvaluationModel('legacy')
                  setCurrentPage(1)
                }}
                className={`flex items-center gap-1.5 px-3 py-1.5 rounded-md text-xs font-bold transition-all cursor-pointer ${
                  evaluationModel === 'legacy'
                    ? 'bg-slate-900 text-white shadow-xs'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                <Sliders className="w-3.5 h-3.5" />
                <InlineEditableText
                  value={labelText('perf_model_legacy', 'الگوی شاخص‌های ترکیبی سنیم')}
                  defaultValue="الگوی شاخص‌های ترکیبی سنیم"
                  isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                  onSave={saveLabel('perf_model_legacy')}
                />
                <span className="px-1.5 py-0.2 rounded-md bg-white/20 text-[10px] font-mono">
                  <InlineEditableText
                    value={labelText('perf_model_legacy_badge', 'تراز ۱۰۰')}
                    defaultValue="تراز ۱۰۰"
                    isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                    onSave={saveLabel('perf_model_legacy_badge')}
                  />
                </span>
              </button>
            </div>

            <div className="text-xs text-slate-500 font-medium px-1">
              {evaluationModel === 'srs' ? (
                <InlineEditableText
                  value={labelText(
                    'perf_model_srs_subtitle',
                    'محاسبه کارنامه امتیازی بر مبنای ۸ شاخص مصوب و ۷ دسته‌بندی موضوعی پرونده‌ها'
                  )}
                  defaultValue="محاسبه کارنامه امتیازی بر مبنای ۸ شاخص مصوب و ۷ دسته‌بندی موضوعی پرونده‌ها"
                  isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                  onSave={saveLabel('perf_model_srs_subtitle')}
                />
              ) : (
                <InlineEditableText
                  value={labelText(
                    'perf_model_legacy_subtitle',
                    'محاسبه نمره کل بر مبنای اوزان و نسبت‌های ۶ شاخص سنیم'
                  )}
                  defaultValue="محاسبه نمره کل بر مبنای اوزان و نسبت‌های ۶ شاخص سنیم"
                  isEditMode={isInlineEditMode && Boolean(onSaveCustomLabel)}
                  onSave={saveLabel('perf_model_legacy_subtitle')}
                />
              )}
            </div>
          </div>
        ) : (
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-slate-50 p-2.5 rounded-xl border border-slate-200">
            <div className="flex items-center gap-2 text-xs font-bold text-slate-700 px-1">
              <span className="w-2.5 h-2.5 rounded-full bg-emerald-500 inline-block"></span>
              <span>الگوی ارزیابی فعال:</span>
              <span className="text-indigo-900 font-extrabold">
                {evaluationModel === 'srs'
                  ? 'دستورالعمل مصوب ارزیابی عملکرد (SRS) - ماتریس ۸×۷'
                  : 'الگوی شاخص‌های ترکیبی سنیم - تراز ۱۰۰'}
              </span>
              {evaluationModel === 'srs' && srsMetricsConfig?.enabled && (
                <span className="inline-flex items-center gap-1 rounded-full border border-indigo-200 bg-indigo-50 px-2 py-0.5 text-[10px] font-bold text-indigo-700">
                  معیارهای اختصاصی گزارش
                  {srsMetricsConfig.enabledIndicators.length > 0 &&
                    ` (${toPersianDigits(srsMetricsConfig.enabledIndicators.length)} از ۸ شاخص)`}
                </span>
              )}
            </div>
            <div className="text-xs text-slate-500 font-medium px-1">
              {evaluationModel === 'srs'
                ? 'محاسبه کارنامه امتیازی بر مبنای ۸ شاخص مصوب و ۷ دسته‌بندی موضوعی پرونده‌ها'
                : 'محاسبه نمره کل بر مبنای اوزان و نسبت‌های ۶ شاخص سنیم'}
            </div>
          </div>
        )}

        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div>
            <h3 className="text-sm font-extrabold text-slate-800 flex items-center gap-2">
              <BarChart3 className="w-4 h-4 text-amber-600" />
              <span>
                {evaluationModel === 'srs'
                  ? `جدول رتبه‌بندی امتیازی ${entityPlural} بر اساس دستورالعمل مصوب (SRS)`
                  : isDecree
                  ? 'جدول رتبه‌بندی عملکرد مجریان قرار دادرسی این مجموعه داده'
                  : isOffice
                  ? 'جدول رتبه‌بندی عملکرد ادارات امور مالیاتی این مجموعه داده'
                  : 'جدول رتبه‌بندی عملکرد حسابرسان این مجموعه داده'}
              </span>
              <span className="text-xs font-bold text-slate-400">
                ({toPersianDigits(evaluationModel === 'srs' ? filteredSrsScorecards.length : filteredScorecards.length)} {entitySingular})
              </span>
              {(selectedShamsiYear !== 'all' || selectedShamsiMonth !== 'all') && (
                <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-indigo-50 border border-indigo-200 text-indigo-700 text-[11px] font-bold">
                  <Calendar className="w-3 h-3" />
                  <span>{activePeriodLabel}</span>
                </span>
              )}
            </h3>
            <p className="text-xs text-slate-500 mt-0.5">
              {evaluationModel === 'srs'
                ? `ترتیب رتبه‌ها بر اساس مجموع امتیازات مکتسبه از ۸ شاخص و ۷ دسته‌بندی پرونده‌ها محاسبه شده است. جهت مشاهده ماتریس کارنامه روی نام ${entitySingular} کلیک فرمایید.`
                : isDecree
                ? 'ترتیب رتبه‌ها بر اساس امتیاز وزنی کل از ۱۰۰ محاسبه شده است. جهت مشاهده جزئیات قرارها روی نام مجری کلیک فرمایید.'
                : `ترتیب رتبه‌ها بر اساس امتیاز وزنی کل از ۱۰۰ محاسبه شده است. جهت مشاهده جزئیات پرونده‌ها روی نام ${entitySingular} کلیک فرمایید.`}
            </p>
          </div>

          <div className="flex items-center gap-2.5 flex-wrap">
            {/* Search Input */}
            <div className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute right-3 top-2.5" />
              <input
                type="text"
                placeholder={
                  isDecree
                    ? 'جستجوی نام یا کدملی مجری قرار...'
                    : isOffice
                    ? 'جستجوی نام اداره مالیاتی...'
                    : 'جستجوی نام یا کدملی حسابرس...'
                }
                value={searchTerm}
                onChange={(e) => setSearchTerm(e.target.value)}
                className="pl-3 pr-9 py-1.5 text-xs rounded-xl border border-slate-200 bg-slate-50 focus:bg-white focus:outline-none focus:ring-2 focus:ring-amber-500/30 focus:border-amber-500 w-56"
              />
            </div>

            {/* Office Filter */}
            {officeOptions.length > 0 && (
              <select
                value={selectedOffice}
                onChange={(e) => setSelectedOffice(e.target.value)}
                className="px-3 py-1.5 text-xs rounded-xl border border-slate-200 bg-slate-50 text-slate-700 focus:outline-none focus:ring-2 focus:ring-amber-500/30 focus:border-amber-500"
              >
                <option value="all">همه ادارات ({toPersianDigits(officeOptions.length)} اداره)</option>
                {officeOptions.map((off) => (
                  <option key={off} value={off}>
                    {off}
                  </option>
                ))}
              </select>
            )}

            {/* Export Verification Excel Button */}
            <button
              type="button"
              onClick={handleExportVerificationExcel}
              disabled={isExportingVerification}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-bold rounded-xl border border-emerald-200 bg-emerald-50 hover:bg-emerald-100 text-emerald-800 transition-all cursor-pointer shadow-2xs disabled:opacity-50"
              title="دانلود فایل اکسل دوبرگه‌ای راستی‌آزمایی (داده‌های خام سنیم + فرمول‌های رتبه‌بندی)"
            >
              <FileSpreadsheet className={`w-3.5 h-3.5 text-emerald-600 ${isExportingVerification ? 'animate-bounce' : ''}`} />
              <span>{isExportingVerification ? 'در حال آماده‌سازی...' : 'خروجی اکسل با فرمول‌ها'}</span>
            </button>
          </div>
        </div>

        {/* Iranian (Shamsi/Jalali) Monthly Filter Bar */}
        {availablePeriods.length > 0 && (
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-2.5 bg-indigo-50/40 border border-indigo-100 rounded-xl px-3.5 py-2.5">
            <div className="flex items-center gap-2 flex-wrap">
              <div className="flex items-center gap-1.5 text-xs font-extrabold text-indigo-900 ml-1">
                <Calendar className="w-4 h-4 text-indigo-600" />
                <span>دوره ماهانه شمسی:</span>
              </div>

              {/* Prev Month (RTL right arrow -> older month) */}
              <button
                type="button"
                onClick={() => handleStepPeriod(-1)}
                disabled={currentPeriodIdx === 0}
                className="p-1 rounded-lg border border-indigo-200 bg-white hover:bg-indigo-50 text-indigo-700 disabled:opacity-35 disabled:cursor-not-allowed transition-colors cursor-pointer"
                title="ماه شمسی قبل"
              >
                <ChevronRight className="w-3.5 h-3.5" />
              </button>

              {/* Shamsi Year Select */}
              <select
                value={selectedShamsiYear}
                onChange={(e) => {
                  const val = e.target.value
                  setSelectedShamsiYear(val === 'all' ? 'all' : Number(val))
                }}
                className="px-2.5 py-1 text-xs font-bold rounded-lg border border-indigo-200 bg-white text-slate-800 focus:outline-none focus:ring-2 focus:ring-indigo-500/30 cursor-pointer"
                aria-label="انتخاب سال شمسی"
              >
                <option value="all">همه سال‌ها</option>
                {availableYears.map((y) => (
                  <option key={y} value={y}>
                    سال {toPersianDigits(y)}
                  </option>
                ))}
              </select>

              {/* Iranian Month Select */}
              <select
                value={selectedShamsiMonth}
                onChange={(e) => {
                  const val = e.target.value
                  setSelectedShamsiMonth(val === 'all' ? 'all' : Number(val))
                }}
                className="px-2.5 py-1 text-xs font-bold rounded-lg border border-indigo-200 bg-white text-slate-800 focus:outline-none focus:ring-2 focus:ring-indigo-500/30 cursor-pointer"
                aria-label="انتخاب ماه شمسی"
              >
                <option value="all">همه ماه‌ها</option>
                {PERSIAN_MONTH_NAMES.map((name, idx) => {
                  const m = idx + 1
                  const countInfo =
                    selectedShamsiYear !== 'all'
                      ? periodLookup.get(`${selectedShamsiYear}-${m}`)
                      : availablePeriods.filter((p) => p.shamsiMonth === m).reduce(
                          (acc, p) => ({
                            issuedCount: acc.issuedCount + p.issuedCount,
                            finalizedCount: acc.finalizedCount + p.finalizedCount,
                            activeCaseCount: acc.activeCaseCount + p.activeCaseCount,
                          }),
                          { issuedCount: 0, finalizedCount: 0, activeCaseCount: 0 }
                        )
                  const count = countInfo?.activeCaseCount ?? 0
                  return (
                    <option key={m} value={m} disabled={count === 0}>
                      {name}
                    </option>
                  )
                })}
              </select>

              {/* Next Month (RTL left arrow -> newer month) */}
              <button
                type="button"
                onClick={() => handleStepPeriod(1)}
                disabled={currentPeriodIdx === -1 || currentPeriodIdx >= sortedPeriodsAsc.length - 1}
                className="p-1 rounded-lg border border-indigo-200 bg-white hover:bg-indigo-50 text-indigo-700 disabled:opacity-35 disabled:cursor-not-allowed transition-colors cursor-pointer"
                title="ماه شمسی بعد"
              >
                <ChevronLeft className="w-3.5 h-3.5" />
              </button>

              {(selectedShamsiYear !== 'all' || selectedShamsiMonth !== 'all') && (
                <button
                  type="button"
                  onClick={() => {
                    setSelectedShamsiYear('all')
                    setSelectedShamsiMonth('all')
                  }}
                  className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-bold rounded-lg bg-white hover:bg-rose-50 text-slate-600 hover:text-rose-700 border border-slate-200 hover:border-rose-200 transition-colors cursor-pointer"
                  title="حذف فیلتر ماهانه و نمایش کل دوره"
                >
                  <X className="w-3 h-3" />
                  <span>کل دوره</span>
                </button>
              )}
            </div>

            <div className="flex items-center gap-1.5 text-[11px] text-indigo-800/80 font-medium">
              <HelpCircle className="w-3.5 h-3.5 text-indigo-500 shrink-0" />
              <span>
                <span className="font-bold text-sky-700">تاریخ صدور تشخیص:</span> FR-01، FR-05، FR-07
                <span className="mx-1.5 text-indigo-300">|</span>
                <span className="font-bold text-violet-700">تاریخ صدور قطعی:</span> FR-02، FR-03، FR-04، FR-06، FR-08
              </span>
            </div>
          </div>
        )}

        {/* Leaderboard Table */}
        <div className="overflow-x-auto rounded-xl border border-slate-200">
          {evaluationModel === 'srs' ? (
            <table className="w-full text-right text-xs">
              <thead className="bg-slate-900 text-white font-extrabold select-none">
                <tr>
                  <th
                    onClick={() => handleSort('rank')}
                    className="py-3 px-3 w-16 text-center cursor-pointer hover:bg-slate-800 transition-colors"
                    title="مرتب‌سازی بر اساس رتبه"
                  >
                    <div className="flex items-center justify-center gap-1">
                      <span>رتبه</span>
                      {renderSortIcon('rank')}
                    </div>
                  </th>
                  <th
                    onClick={() => handleSort('name')}
                    className="py-3 px-4 cursor-pointer hover:bg-slate-800 transition-colors"
                    title="مرتب‌سازی بر اساس نام"
                  >
                    <div className="flex items-center gap-1.5">
                      <span>{`نام و مشخصات ${entitySingular}`}</span>
                      {renderSortIcon('name')}
                    </div>
                  </th>
                  <th className="py-3 px-4">اداره امور مالیاتی</th>
                  <th
                    onClick={() => handleSort('cases')}
                    className="py-3 px-3 text-center cursor-pointer hover:bg-slate-800 transition-colors"
                    title="مرتب‌سازی بر اساس تعداد"
                  >
                    <div className="flex items-center justify-center gap-1">
                      <span>کل پرونده‌ها</span>
                      {renderSortIcon('cases')}
                    </div>
                  </th>
                  <th
                    onClick={() => handleSort('positive')}
                    className="py-3 px-3 text-center cursor-pointer hover:bg-slate-800 transition-colors text-emerald-400"
                    title="مرتب‌سازی بر اساس امتیاز مثبت"
                  >
                    <div className="flex items-center justify-center gap-1">
                      <span>+ امتیاز مثبت</span>
                      {renderSortIcon('positive')}
                    </div>
                  </th>
                  <th
                    onClick={() => handleSort('deductions')}
                    className="py-3 px-3 text-center cursor-pointer hover:bg-slate-800 transition-colors text-rose-400"
                    title="مرتب‌سازی بر اساس کسورات"
                  >
                    <div className="flex items-center justify-center gap-1">
                      <span>- کسورات و جریمه</span>
                      {renderSortIcon('deductions')}
                    </div>
                  </th>
                  <th className="py-3 px-3 text-center">گرید عملکرد</th>
                  <th
                    onClick={() => handleSort('score')}
                    className="py-3 px-4 text-center cursor-pointer hover:bg-slate-800 transition-colors"
                    title="مرتب‌سازی بر اساس امتیاز کل"
                  >
                    <div className="flex items-center justify-center gap-1">
                      <span>امتیاز کل (SRS)</span>
                      {renderSortIcon('score')}
                    </div>
                  </th>
                  <th className="py-3 px-3 text-center">اقدام</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {paginatedSrsScorecards.length === 0 ? (
                  <tr>
                    <td colSpan={9} className="py-12 text-center text-slate-400">
                      {`${entitySingular} مطابق با فیلترها یافت نشد.`}
                    </td>
                  </tr>
                ) : (
                  paginatedSrsScorecards.map((row) => {
                    const isTop = row.provincialRank <= 3

                    return (
                      <tr
                        key={row.auditorName}
                        className="hover:bg-indigo-50/40 transition-colors odd:bg-white even:bg-slate-50/50"
                      >
                        <td className="py-2.5 px-3 text-center font-mono font-bold text-xs">
                          {isTop ? (
                            <span className="inline-flex items-center justify-center w-6 h-6 rounded-full bg-amber-500 text-slate-900 font-black shadow-xs">
                              {toPersianDigits(row.provincialRank)}
                            </span>
                          ) : (
                            <span className="text-slate-500">#{toPersianDigits(row.provincialRank)}</span>
                          )}
                        </td>

                        <td className="py-2.5 px-4 font-bold text-slate-800">
                          <button
                            type="button"
                            onClick={() => setSelectedSrsScorecard(row)}
                            className="text-indigo-700 hover:text-indigo-900 hover:underline cursor-pointer flex items-center gap-2"
                            title="مشاهده کارنامه ماتریسی و جزئیات ارزیابی"
                          >
                            <AuditorAvatar
                              auditorName={row.auditorName}
                              nationalId={row.auditorNationalId}
                              photoUrl={row.photoUrl}
                              size="sm"
                              rank={row.provincialRank}
                              tier={row.performanceTier}
                              showLightbox={false}
                            />
                            <span>{row.auditorName}</span>
                          </button>
                        </td>

                        <td className="py-2.5 px-4 text-slate-600 text-[11px]">{row.officeName || 'اداره کل'}</td>

                        <td
                          className="py-2.5 px-3 text-center font-mono text-slate-700 font-bold"
                          title={
                            selectedShamsiYear !== 'all' || selectedShamsiMonth !== 'all'
                              ? `تشخیص صادره در دوره: ${toPersianDigits(row.issuedCasesInPeriod ?? 0)} | قطعی صادره در دوره: ${toPersianDigits(row.finalizedCasesInPeriod ?? 0)}`
                              : undefined
                          }
                        >
                          <div>{toPersianDigits(row.totalCases)}</div>
                          {(selectedShamsiYear !== 'all' || selectedShamsiMonth !== 'all') && (
                            <div className="text-[9px] font-normal text-slate-400 whitespace-nowrap">
                              {toPersianDigits(row.issuedCasesInPeriod ?? 0)} تش / {toPersianDigits(row.finalizedCasesInPeriod ?? 0)} قط
                            </div>
                          )}
                        </td>

                        <td className="py-2.5 px-3 text-center font-mono font-bold text-emerald-700 bg-emerald-50/40">
                          +{toPersianDigits(row.totalPositivePoints.toFixed(1))}
                        </td>

                        <td className="py-2.5 px-3 text-center font-mono font-bold text-rose-700 bg-rose-50/40">
                          -{toPersianDigits(row.totalNegativeDeductions.toFixed(1))}
                        </td>

                        <td className="py-2.5 px-3 text-center">
                          <span
                            className={`inline-block px-2.5 py-0.5 text-[10px] font-bold rounded-lg border ${
                              row.performanceTier === 'A'
                                ? 'bg-amber-50 text-amber-700 border-amber-300'
                                : row.performanceTier === 'B'
                                ? 'bg-emerald-50 text-emerald-700 border-emerald-300'
                                : row.performanceTier === 'C'
                                ? 'bg-sky-50 text-sky-700 border-sky-300'
                                : 'bg-rose-50 text-rose-700 border-rose-300'
                            }`}
                          >
                            {row.tierTitleFa}
                          </span>
                        </td>

                        <td className="py-2.5 px-4 text-center">
                          <span className="font-mono font-black text-xs text-indigo-900 bg-indigo-50 border border-indigo-200 px-2.5 py-1 rounded-md">
                            {toPersianDigits(row.totalScore.toFixed(1))}
                          </span>
                        </td>

                        <td className="py-2.5 px-3 text-center">
                          <div className="flex items-center justify-center gap-1.5">
                            {onViewAuditorCases && (
                              <button
                                type="button"
                                onClick={() => onViewAuditorCases(row.auditorName)}
                                className="px-2 py-1 rounded-lg bg-sky-50 hover:bg-sky-100 text-sky-700 text-[11px] font-bold border border-sky-200 transition-colors cursor-pointer"
                                title="مشاهده پرونده‌ها در جدول"
                              >
                                پرونده‌ها
                              </button>
                            )}
                            <button
                              type="button"
                              onClick={() => setSelectedSrsScorecard(row)}
                              className="px-2.5 py-1 rounded-lg bg-indigo-50 hover:bg-indigo-100 text-indigo-700 text-[11px] font-bold border border-indigo-200 transition-colors cursor-pointer"
                            >
                              کارنامه ۸×۷
                            </button>
                          </div>
                        </td>
                      </tr>
                    )
                  })
                )}
              </tbody>
            </table>
          ) : (
          <table className="w-full text-right text-xs">
            <thead className="bg-slate-50 border-b border-slate-200 text-slate-600 font-extrabold select-none">
              <tr>
                <th
                  onClick={() => handleSort('rank')}
                  className="py-3 px-3 w-16 text-center cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس رتبه"
                >
                  <div className="flex items-center justify-center gap-1">
                    <span>رتبه</span>
                    {renderSortIcon('rank')}
                  </div>
                </th>
                <th
                  onClick={() => handleSort('name')}
                  className="py-3 px-4 cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس نام"
                >
                  <div className="flex items-center gap-1.5">
                    <span>
                      {isDecree
                        ? 'نام و مشخصات مجری / سرپرست قرار'
                        : isOffice
                        ? 'نام اداره امور مالیاتی'
                        : 'نام و مشخصات حسابرس'}
                    </span>
                    {renderSortIcon('name')}
                  </div>
                </th>
                <th className="py-3 px-4">اداره امور مالیاتی</th>
                <th
                  onClick={() => handleSort('cases')}
                  className="py-3 px-3 text-center cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس تعداد"
                >
                  <div className="flex items-center justify-center gap-1">
                    <span>{isDecree ? 'تعداد قرار' : 'تعداد پرونده'}</span>
                    {renderSortIcon('cases')}
                  </div>
                </th>
                <th
                  onClick={() => handleSort('assessed')}
                  className="py-3 px-4 text-left cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس مبالغ تشخیصی / مأخذ"
                >
                  <div className="flex items-center justify-end gap-1">
                    <span>{isDecree ? 'درآمد (مأخذ) مشمول' : 'مجموع مالیات تشخیصی'}</span>
                    {renderSortIcon('assessed')}
                  </div>
                </th>
                <th
                  onClick={() => handleSort('final')}
                  className="py-3 px-4 text-left cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس مبالغ قطعی / اصل مالیات"
                >
                  <div className="flex items-center justify-end gap-1">
                    <span>{isDecree ? 'مجموع اصل مالیات' : 'مجموع مالیات قطعی'}</span>
                    {renderSortIcon('final')}
                  </div>
                </th>
                <th
                  onClick={() => handleSort('score')}
                  className="py-3 px-3 text-center cursor-pointer hover:bg-slate-100 transition-colors group/th"
                  title="مرتب‌سازی بر اساس امتیاز کل"
                >
                  <div className="flex items-center justify-center gap-1">
                    <span>امتیاز کل (۱۰۰)</span>
                    {renderSortIcon('score')}
                  </div>
                </th>
                <th className="py-3 px-3 text-center">طبقه عملکردی</th>
                <th className="py-3 px-3 text-center">اقدام</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {paginatedScorecards.length === 0 ? (
                <tr>
                  <td colSpan={9} className="py-8 text-center text-slate-400">
                    {`${entitySingular} منطبق با فیلترهای انتخابی یافت نشد.`}
                  </td>
                </tr>
              ) : (
                paginatedScorecards.map((row) => {
                  return (
                    <tr
                      key={row.auditorName}
                      className="hover:bg-amber-50/40 transition-colors group"
                    >
                      <td className="py-3 px-3 text-center">
                        {getRankBadge(row.provincialRank)}
                      </td>

                      <td className="py-3 px-4">
                        <button
                          type="button"
                          onClick={() => setSelectedAuditorForDrawer(row.auditorName)}
                          className="flex items-center gap-3 text-right group-hover:text-amber-800 transition-colors cursor-pointer"
                        >
                          <AuditorAvatar
                            auditorName={row.auditorName}
                            nationalId={row.auditorNationalId}
                            photoUrl={row.photoUrl}
                            size="md"
                            rank={row.provincialRank}
                            tier={row.performanceTier}
                            showLightbox={false}
                          />
                          <div>
                            <div className="font-extrabold text-slate-800 flex items-center gap-1.5">
                              <span>{row.auditorName}</span>
                            </div>
                            {row.auditorNationalId && (
                              <div className="text-[10px] text-slate-400 font-mono mt-0.5">
                                کد ملی: {toPersianDigits(row.auditorNationalId)}
                              </div>
                            )}
                          </div>
                        </button>
                      </td>

                      <td className="py-3 px-4 text-slate-600">
                        <div className="flex items-center gap-1.5">
                          <Building2 className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                          <span className="truncate max-w-[180px]">
                            {row.officeName || 'نامشخص'}
                          </span>
                        </div>
                      </td>

                      <td className="py-3 px-3 text-center">
                        {onViewAuditorCases ? (
                          <button
                            type="button"
                            onClick={() => onViewAuditorCases(row.auditorName)}
                            className="inline-flex flex-col items-center justify-center p-1 rounded-xl hover:bg-amber-100/70 transition-all cursor-pointer group/pill"
                            title={`مشاهده ${toPersianDigits(row.totalAssignedCases)} ${isDecree ? 'قرار' : 'پرونده'} در جدول داده‌ها`}
                          >
                            <span className="font-extrabold text-slate-800 group-hover/pill:text-amber-900 font-mono text-sm underline decoration-amber-400 decoration-2 underline-offset-2">
                              {toPersianDigits(row.totalAssignedCases)}
                            </span>
                            <div className="text-[10px] text-slate-500 group-hover/pill:text-amber-800">
                              {toPersianDigits(row.completedCases)} {isDecree ? 'ثبت گزارش' : 'مختومه'}
                            </div>
                            {row.finalityRate !== undefined && (
                              <div className="text-[10px] font-bold text-teal-700 font-mono">
                                ٪{toPersianDigits(row.finalityRate.toFixed(1))} {isDecree ? 'تایید شده' : 'قطعی'}
                              </div>
                            )}
                          </button>
                        ) : (
                          <>
                            <span className="font-bold text-slate-800 font-mono">
                              {toPersianDigits(row.totalAssignedCases)}
                            </span>
                            <div className="text-[10px] text-slate-400">
                              {toPersianDigits(row.completedCases)} {isDecree ? 'ثبت گزارش' : 'مختومه'}
                            </div>
                            {row.finalityRate !== undefined && (
                              <div className="text-[10px] font-bold text-teal-700 font-mono">
                                ٪{toPersianDigits(row.finalityRate.toFixed(1))} {isDecree ? 'تایید شده' : 'قطعی'}
                              </div>
                            )}
                          </>
                        )}
                      </td>

                      <td className="py-3 px-4 text-left font-mono font-bold text-slate-800">
                        {formatRials(row.totalAssessedAmount)}
                      </td>

                      <td className="py-3 px-4 text-left font-mono font-bold text-slate-800">
                        {formatRials(row.totalFinalAmount)}
                      </td>

                      <td className="py-3 px-3 text-center">
                        <div className="inline-flex items-center justify-center px-2.5 py-1 rounded-xl bg-slate-900 text-white font-mono font-black text-xs shadow-2xs">
                          {toPersianDigits(row.compositeScore.toFixed(1))}
                        </div>
                      </td>

                      <td className="py-3 px-3 text-center">
                        {getTierBadge(row.performanceTier, row.tierTitleFa)}
                      </td>

                      <td className="py-3 px-3 text-center">
                        <div className="flex items-center justify-center gap-1.5">
                          {onViewAuditorCases && (
                            <button
                              type="button"
                              onClick={() => onViewAuditorCases(row.auditorName)}
                              className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-semibold rounded-lg bg-sky-50 text-sky-800 hover:bg-sky-600 hover:text-white border border-sky-200 transition-all cursor-pointer shadow-2xs"
                              title={`مشاهده ریز ${isDecree ? 'قرارهای' : 'پرونده‌های'} ${row.auditorName} در جدول داده‌ها`}
                            >
                              <FileSpreadsheet className="w-3 h-3" />
                              <span>{isDecree ? 'قرارها' : 'پرونده‌ها'}</span>
                            </button>
                          )}
                          <button
                            type="button"
                            onClick={() => setSelectedAuditorForDrawer(row.auditorName)}
                            className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-semibold rounded-lg bg-amber-50 text-amber-800 hover:bg-amber-600 hover:text-white border border-amber-200 transition-all cursor-pointer shadow-2xs"
                          >
                            <span>کارنامه</span>
                            <ChevronLeft className="w-3 h-3" />
                          </button>
                        </div>
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
          )}
        </div>

        {/* Pagination Controls */}
        <div className="pt-2 flex flex-col md:flex-row items-center justify-between gap-3 text-xs text-slate-600 border-t border-slate-100">
          {/* Left: Range Summary & Page Size Selector */}
          <div className="flex items-center gap-4 flex-wrap w-full md:w-auto justify-between md:justify-start">
            <span className="text-slate-500 font-medium">
              نمایش ردیف‌های <span className="font-bold text-slate-800 font-mono">{toPersianDigits(startRow)}</span> تا{' '}
              <span className="font-bold text-slate-800 font-mono">{toPersianDigits(endRow)}</span> از مجموع{' '}
              <span className="font-extrabold text-amber-700 font-mono">{toPersianDigits(totalRowCount)}</span>{' '}
              {entitySingular}
            </span>

            <div className="flex items-center gap-1.5 text-slate-500">
              <span>تعداد در صفحه:</span>
              <select
                value={pageSize}
                onChange={(e) => {
                  setPageSize(Number(e.target.value))
                  setCurrentPage(1)
                }}
                className="py-1 px-2.5 rounded-lg border border-slate-200 bg-slate-50 text-slate-800 font-bold focus:outline-none focus:ring-2 focus:ring-amber-500/30 cursor-pointer"
              >
                <option value={10}>۱۰</option>
                <option value={15}>۱۵</option>
                <option value={25}>۲۵</option>
                <option value={50}>۵۰</option>
                <option value={100}>۱۰۰</option>
                <option value={0}>همه ({toPersianDigits(totalRowCount)})</option>
              </select>
            </div>
          </div>

          {/* Right: Page Navigation Buttons & Quick Jump */}
          {pageSize > 0 && totalPages > 1 && (
            <div className="flex items-center gap-2 flex-wrap justify-center">
              {/* Pagination Button Group */}
              <div className="flex items-center gap-1 bg-slate-50 p-1 rounded-xl border border-slate-200">
                {/* First Page */}
                <button
                  type="button"
                  onClick={() => setCurrentPage(1)}
                  disabled={safePage === 1}
                  className="p-1.5 rounded-lg hover:bg-white text-slate-600 hover:text-amber-700 disabled:opacity-30 disabled:hover:bg-transparent disabled:cursor-not-allowed transition-all cursor-pointer"
                  title="صفحه اول"
                >
                  <ChevronsRight className="w-4 h-4" />
                </button>

                {/* Previous Page */}
                <button
                  type="button"
                  onClick={() => setCurrentPage((p) => Math.max(1, p - 1))}
                  disabled={safePage === 1}
                  className="p-1.5 rounded-lg hover:bg-white text-slate-600 hover:text-amber-700 disabled:opacity-30 disabled:hover:bg-transparent disabled:cursor-not-allowed transition-all cursor-pointer"
                  title="صفحه قبل"
                >
                  <ChevronRight className="w-4 h-4" />
                </button>

                {/* Numbered Page Buttons with Ellipsis */}
                <div className="flex items-center gap-1 px-1">
                  {getPageNumbers().map((item, idx) => {
                    if (item === 'ellipsis') {
                      return (
                        <span key={`ellipsis-${idx}`} className="px-1.5 text-slate-400 select-none">
                          …
                        </span>
                      )
                    }
                    const isCurrent = item === safePage
                    return (
                      <button
                        key={item}
                        type="button"
                        onClick={() => setCurrentPage(item)}
                        className={`w-7 h-7 text-xs font-bold rounded-lg font-mono transition-all cursor-pointer ${
                          isCurrent
                            ? 'bg-amber-600 text-white shadow-xs'
                            : 'text-slate-700 hover:bg-white hover:text-amber-700'
                        }`}
                      >
                        {toPersianDigits(item)}
                      </button>
                    )
                  })}
                </div>

                {/* Next Page */}
                <button
                  type="button"
                  onClick={() => setCurrentPage((p) => Math.min(totalPages, p + 1))}
                  disabled={safePage === totalPages}
                  className="p-1.5 rounded-lg hover:bg-white text-slate-600 hover:text-amber-700 disabled:opacity-30 disabled:hover:bg-transparent disabled:cursor-not-allowed transition-all cursor-pointer"
                  title="صفحه بعد"
                >
                  <ChevronLeft className="w-4 h-4" />
                </button>

                {/* Last Page */}
                <button
                  type="button"
                  onClick={() => setCurrentPage(totalPages)}
                  disabled={safePage === totalPages}
                  className="p-1.5 rounded-lg hover:bg-white text-slate-600 hover:text-amber-700 disabled:opacity-30 disabled:hover:bg-transparent disabled:cursor-not-allowed transition-all cursor-pointer"
                  title="صفحه آخر"
                >
                  <ChevronsLeft className="w-4 h-4" />
                </button>
              </div>

              {/* Jump to Page Form */}
              <form onSubmit={handleJumpPage} className="flex items-center gap-1.5 mr-2">
                <span className="text-[11px] text-slate-500">برو به:</span>
                <input
                  type="text"
                  value={jumpPageInput}
                  onChange={(e) => setJumpPageInput(e.target.value)}
                  placeholder={toPersianDigits(safePage)}
                  className="w-12 py-1 px-1 text-center font-mono font-bold text-xs rounded-lg border border-slate-200 bg-slate-50 focus:bg-white focus:outline-none focus:ring-2 focus:ring-amber-500/30"
                />
                <button
                  type="submit"
                  disabled={!jumpPageInput.trim()}
                  className="px-2 py-1 text-xs font-bold rounded-lg bg-amber-50 text-amber-800 hover:bg-amber-600 hover:text-white border border-amber-200 transition-all disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer"
                >
                  تأیید
                </button>
              </form>
            </div>
          )}
        </div>
      </div>

      {/* 360 Degree Profile Drawer (Legacy Model) */}
      <AuditorScorecardDrawer
        auditorName={selectedAuditorForDrawer}
        reportCode={reportCode}
        reportActorType={reportActorType}
        shamsiYear={shamsiYearParam}
        shamsiMonth={shamsiMonthParam}
        onClose={() => setSelectedAuditorForDrawer(null)}
        onViewCases={(name) => {
          setSelectedAuditorForDrawer(null)
          onViewAuditorCases?.(name)
        }}
      />

      {/* SRS Scorecard Matrix Modal (8x7 Matrix Model) */}
      {selectedSrsScorecard && (
        <SrsScorecardMatrixModal
          scorecard={selectedSrsScorecard}
          onClose={() => setSelectedSrsScorecard(null)}
        />
      )}
    </div>
  )
}
