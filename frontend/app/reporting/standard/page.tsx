'use client'

import React, { useEffect, useState } from 'react'
import Link from 'next/link'
import { useRouter } from 'next/navigation'
import { reportingApi } from '@/lib/api/reporting'
import { ReportDefinition, DOMAIN_SOURCE_NAMES_FA, CATEGORY_NAMES_FA } from '@/types/reporting'
import {
  FileSpreadsheet,
  Search,
  ArrowLeft,
  Columns,
  Layers,
  UploadCloud,
  SlidersHorizontal,
  Trash2,
  Archive,
  RotateCcw,
  Calendar,
  Clock,
  CheckCircle2,
  Eye,
  Plus,
  BookmarkCheck,
  X,
  Check,
  AlertTriangle,
  FolderKanban,
  ChevronUp,
  ChevronDown,
  ArrowUpDown,
  Pencil,
  Database,
  LayoutGrid,
  Pin,
  PinOff,
  GripVertical,
  ListRestart,
  Users,
  Wallet,
  Receipt,
  Combine,
  ShieldCheck,
  Code2,
  BellRing,
  RefreshCw,
  Settings,
  EyeOff,
} from 'lucide-react'
import { reportCategoriesApi, ReportCategoryItem } from '@/lib/api/reportCategories'
import { IconTooltipAction, FloatingTooltipBadge } from '@/components/reporting/IconTooltipAction'
import { InlineCategoryPillsBar } from '@/components/reporting/InlineCategoryPillsBar'
import { ExcelReportUploadModal } from '@/components/reporting/ExcelReportUploadModal'
import { ReportQuickPreviewModal } from '@/components/reporting/ReportQuickPreviewModal'
import { SqlServerReportModal } from '@/components/reporting/SqlServerReportModal'
import { ReportTweakDrawer } from '@/components/reporting/ReportTweakDrawer'
import { ReportViewSettingsModal } from '@/components/reporting/ReportViewSettingsModal'
import { DeleteReportModal } from '@/components/reporting/DeleteReportModal'
import { ExcelDatasetUpdateModal } from '@/components/reporting/ExcelDatasetUpdateModal'
import { ReportFreshnessPolicyModal } from '@/components/reporting/ReportFreshnessPolicyModal'
import { toPersianDigits, formatIsoToJalali } from '@/lib/jalali'
import { useAuth } from '@/contexts/AuthContext'
import { useBranding } from '@/contexts/BrandingContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { useReportAlerts } from '@/contexts/ReportAlertsContext'
import { menuSettingsApi } from '@/lib/api/menuSettings'
import { resolveEffectiveReportVisuals } from '@/lib/constants/reportVisuals'
import { resolveMenuIcon } from '@/lib/icons/menuIcons'

function isExpiringSoon(expiresAt?: string | null): boolean {
  if (!expiresAt) return false
  const diffMs = new Date(expiresAt).getTime() - Date.now()
  const diffDays = diffMs / (1000 * 60 * 60 * 24)
  return diffDays > 0 && diffDays <= 3
}

function formatRemainingTtl(expiresAt?: string | null): string {
  if (!expiresAt) return ''
  const diffMs = new Date(expiresAt).getTime() - Date.now()
  const diffDays = Math.ceil(diffMs / (1000 * 60 * 60 * 24))
  if (diffDays <= 0) return 'منقضی شده'
  if (diffDays === 1) return 'امروز پایان مهلت'
  return `${toPersianDigits(diffDays)} روز تا بایگانی`
}

const CATALOG_HEADER_STORAGE_KEY = 'reporting_standard_catalog_header_expanded'
const DEFAULT_CATALOG_TITLE = 'کاتالوگ گزارش‌های مصوب و پایگاه‌های داده'
const DEFAULT_CATALOG_SUBTITLE =
  'مجموعه گزارش‌های استاندارد سازمانی، داده‌های اکسل و گزارش‌های زنده SQL Server با امکان فیلتر، سفارشی‌سازی و مدیریت چرخه عمر'

const DOMAIN_FALLBACK_ICONS: Record<number, React.ComponentType<{ className?: string }>> = {
  1: Users,
  2: Wallet,
  3: Receipt,
  4: Combine,
  5: ShieldCheck,
  6: Layers,
}

export default function StandardReportsCatalogPage() {
  const router = useRouter()
  const { user, isAuthenticated, isLoading: authLoading } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const { branding, updateReportingCatalogHeader, reportVisualPolicy, prefersReducedMotion } = useBranding()
  const { refreshAlerts } = useReportAlerts()

  const catalogTitle = branding.reportingCatalogTitle?.trim() || DEFAULT_CATALOG_TITLE
  const catalogSubtitle = branding.reportingCatalogSubtitle ?? DEFAULT_CATALOG_SUBTITLE

  const [isEditingHeader, setIsEditingHeader] = useState(false)
  const [headerTitleDraft, setHeaderTitleDraft] = useState('')
  const [headerSubtitleDraft, setHeaderSubtitleDraft] = useState('')
  const [savingHeader, setSavingHeader] = useState(false)
  const [headerEditError, setHeaderEditError] = useState<string | null>(null)

  const handleStartEditHeader = () => {
    setHeaderTitleDraft(catalogTitle)
    setHeaderSubtitleDraft(catalogSubtitle)
    setHeaderEditError(null)
    setIsEditingHeader(true)
  }

  const handleCancelEditHeader = () => {
    setIsEditingHeader(false)
    setHeaderEditError(null)
  }

  const handleResetHeaderDraft = () => {
    setHeaderTitleDraft(DEFAULT_CATALOG_TITLE)
    setHeaderSubtitleDraft(DEFAULT_CATALOG_SUBTITLE)
    setHeaderEditError(null)
  }

  const handleSaveHeader = async (e: React.FormEvent) => {
    e.preventDefault()
    const trimmedTitle = headerTitleDraft.trim()
    const trimmedSubtitle = headerSubtitleDraft.trim()
    if (!trimmedTitle) {
      setHeaderEditError('وارد کردن عنوان صفحه الزامی است.')
      return
    }
    try {
      setSavingHeader(true)
      setHeaderEditError(null)
      await updateReportingCatalogHeader(trimmedTitle, trimmedSubtitle)
      setIsEditingHeader(false)
    } catch (err: any) {
      setHeaderEditError(err?.message || 'خطا در ذخیره عنوان و توضیحات صفحه')
    } finally {
      setSavingHeader(false)
    }
  }

  const [reports, setReports] = useState<ReportDefinition[]>([])
  const [categories, setCategories] = useState<ReportCategoryItem[]>([])
  const [selectedSource, setSelectedSource] = useState<number | undefined>(undefined)
  const [previewReport, setPreviewReport] = useState<ReportDefinition | null>(null)
  const [searchTerm, setSearchTerm] = useState<string>('')
  const [sortBy, setSortBy] = useState<'default' | 'newest' | 'oldest' | 'oldest_refresh' | 'title'>('default')
  const [isLoading, setIsLoading] = useState<boolean>(true)
  const [isHeaderExpanded, setIsHeaderExpanded] = useState<boolean>(true)
  const [isAlertBannerDismissed, setIsAlertBannerDismissed] = useState<boolean>(false)
  const [isPolicyModalOpen, setIsPolicyModalOpen] = useState<boolean>(false)
  const [excelUpdateReport, setExcelUpdateReport] = useState<ReportDefinition | null>(null)
  const [freshnessBusyCode, setFreshnessBusyCode] = useState<string | null>(null)

  useEffect(() => {
    try {
      const saved = window.localStorage.getItem(CATALOG_HEADER_STORAGE_KEY)
      if (saved !== null) {
        setIsHeaderExpanded(saved === 'true')
      }
    } catch {
      // Ignore storage access errors
    }
  }, [])

  const toggleHeaderExpanded = () => {
    setIsHeaderExpanded((prev) => {
      const next = !prev
      try {
        window.localStorage.setItem(CATALOG_HEADER_STORAGE_KEY, String(next))
      } catch {
        // Ignore storage access errors
      }
      return next
    })
  }

  // Modals & Drawers
  const [isUploadModalOpen, setIsUploadModalOpen] = useState(false)
  const [isSqlModalOpen, setIsSqlModalOpen] = useState(false)
  const [tweakReportCode, setTweakReportCode] = useState<string | null>(null)
  const [viewSettingsReport, setViewSettingsReport] = useState<ReportDefinition | null>(null)
  const [deleteTargetReport, setDeleteTargetReport] = useState<ReportDefinition | null>(null)

  // Menu Settings Integration for Report Assignment
  const { settings, refreshSettings, isActionVisible } = useMenuSettings()
  const canCreateReport = isActionVisible('action_reporting_create_custom_dataset', 'module_reporting')
  const canCreateSqlReport = isActionVisible('action_reporting_create_sql_report', 'module_reporting')
  const canEditReport = isActionVisible('action_reporting_edit_custom_dataset', 'module_reporting')
  const canDeleteReport = isActionVisible('action_reporting_delete_custom_dataset', 'module_reporting')
  const canPreviewReport = isAdmin || isActionVisible('action_reporting_preview_report', 'module_reporting')
  const [pinTargetReport, setPinTargetReport] = useState<ReportDefinition | null>(null)
  const [pinTitle, setPinTitle] = useState('')
  const [pinSubmitting, setPinSubmitting] = useState(false)
  const [pinFeedback, setPinFeedback] = useState<{ type: 'success' | 'error'; message: string } | null>(null)
  const [togglingPinCode, setTogglingPinCode] = useState<string | null>(null)
  const [pinErrorMessage, setPinErrorMessage] = useState<string | null>(null)
  const [categoryMoveToast, setCategoryMoveToast] = useState<string | null>(null)
  const [draggingCode, setDraggingCode] = useState<string | null>(null)
  const [dragOverCode, setDragOverCode] = useState<string | null>(null)
  const draggingCodeRef = React.useRef<string | null>(null)
  const dragFrameRef = React.useRef<number | null>(null)
  const [savingOrder, setSavingOrder] = useState<boolean>(false)
  const [resettingOrder, setResettingOrder] = useState<boolean>(false)

  useEffect(() => {
    return () => {
      if (dragFrameRef.current != null) {
        cancelAnimationFrame(dragFrameRef.current)
      }
    }
  }, [])

  const isReportInMenu = (code: string) => {
    const norm = code.toLowerCase()
    return settings.some(
      (s) =>
        (s.reportCode && s.reportCode.toLowerCase() === norm) ||
        (s.route && s.route.toLowerCase().replace(/\/+$/, '') === `/reporting/standard/${norm}`)
    )
  }

  const handleOpenPinModal = (r: ReportDefinition) => {
    setPinTargetReport(r)
    setPinTitle(r.title)
    setPinFeedback(null)
  }

  const handleConfirmPin = async () => {
    if (!pinTargetReport) return
    const trimmed = pinTitle.trim()
    if (!trimmed) return
    try {
      setPinSubmitting(true)
      await menuSettingsApi.createMenuSetting({
        parentKey: 'module_reporting',
        title: trimmed,
        route: `/reporting/standard/${pinTargetReport.code}`,
        reportCode: pinTargetReport.code,
        iconName: 'FileSpreadsheet',
        description: pinTargetReport.description || null,
        isVisible: true,
        adminOnly: false,
      })
      await refreshSettings()
      setPinFeedback({
        type: 'success',
        message: `گزارش «${trimmed}» با موفقیت به منوی گزارش‌ها افزوده شد.`,
      })
      setTimeout(() => {
        setPinTargetReport(null)
        setPinFeedback(null)
      }, 1500)
    } catch (err: any) {
      setPinFeedback({
        type: 'error',
        message: err?.response?.data?.error || 'خطا در افزودن گزارش به منو',
      })
    } finally {
      setPinSubmitting(false)
    }
  }

  const handleTogglePinReport = async (report: ReportDefinition) => {
    try {
      setPinErrorMessage(null)
      setTogglingPinCode(report.code)
      const updated = await reportingApi.toggleReportPin(report.code)
      setReports((prev) =>
        prev.map((r) =>
          r.code === updated.code
            ? { ...r, isPinned: updated.isPinned, pinnedAt: updated.pinnedAt, displayOrder: updated.displayOrder }
            : r
        )
      )
    } catch (err: any) {
      console.error('Failed to toggle report pin status:', err)
      setPinErrorMessage(err?.response?.data?.error || 'خطا در تغییر وضعیت سنجاق گزارش')
    } finally {
      setTogglingPinCode(null)
    }
  }

  const hasCustomOrder = reports.some((r) => r.displayOrder != null)

  const compareReportsInDefaultOrder = (a: ReportDefinition, b: ReportDefinition) => {
    const pinDiff = Number(Boolean(b.isPinned)) - Number(Boolean(a.isPinned))
    if (pinDiff !== 0) return pinDiff

    const hasOrderA = a.displayOrder != null
    const hasOrderB = b.displayOrder != null
    if (hasOrderA !== hasOrderB) return hasOrderA ? 1 : -1
    if (hasOrderA && hasOrderB && a.displayOrder !== b.displayOrder) {
      return (a.displayOrder ?? 0) - (b.displayOrder ?? 0)
    }

    if (a.isPinned && b.isPinned) {
      const pinTimeA = a.pinnedAt ? new Date(a.pinnedAt).getTime() : 0
      const pinTimeB = b.pinnedAt ? new Date(b.pinnedAt).getTime() : 0
      if (pinTimeB !== pinTimeA) return pinTimeB - pinTimeA
    }

    const diff = getEffectiveTimestamp(b) - getEffectiveTimestamp(a)
    if (diff !== 0) return diff
    const createdDiff =
      (b.createdAt ? new Date(b.createdAt).getTime() : 0) -
      (a.createdAt ? new Date(a.createdAt).getTime() : 0)
    if (createdDiff !== 0) return createdDiff
    return a.title.localeCompare(b.title, 'fa')
  }

  const handleCardDragStart = (e: React.DragEvent<HTMLDivElement>, report: ReportDefinition) => {
    if (!isAdmin || !report.isActive || searchTerm.trim()) {
      e.preventDefault()
      return
    }
    const cardEl = e.currentTarget.closest('[data-report-card]') as HTMLElement | null
    if (cardEl && e.dataTransfer.setDragImage) {
      try {
        const rect = cardEl.getBoundingClientRect()
        const offsetX = Math.max(0, Math.min(rect.width, e.clientX - rect.left))
        const offsetY = Math.max(0, Math.min(rect.height, e.clientY - rect.top))
        e.dataTransfer.setDragImage(cardEl, offsetX, offsetY)
      } catch {
        // Ignore browsers that restrict custom drag image
      }
    }
    draggingCodeRef.current = report.code
    e.dataTransfer.effectAllowed = 'move'
    e.dataTransfer.setData('text/plain', report.code)
    if (dragFrameRef.current != null) {
      cancelAnimationFrame(dragFrameRef.current)
    }
    dragFrameRef.current = requestAnimationFrame(() => {
      dragFrameRef.current = null
      setDraggingCode(report.code)
    })
  }

  const handleCardDragOver = (e: React.DragEvent<HTMLDivElement>, targetReport: ReportDefinition) => {
    const sourceCode = draggingCodeRef.current || draggingCode
    if (!sourceCode || sourceCode === targetReport.code || searchTerm.trim()) return
    const draggedReport = reports.find((r) => r.code === sourceCode)
    if (!draggedReport || Boolean(draggedReport.isPinned) !== Boolean(targetReport.isPinned)) {
      e.dataTransfer.dropEffect = 'none'
      if (dragOverCode === targetReport.code) setDragOverCode(null)
      return
    }
    e.preventDefault()
    e.dataTransfer.dropEffect = 'move'
    if (dragOverCode !== targetReport.code) {
      setDragOverCode(targetReport.code)
    }
  }

  const handleCardDragLeave = (e: React.DragEvent<HTMLDivElement>, targetReport: ReportDefinition) => {
    const related = e.relatedTarget as Node | null
    if (related && e.currentTarget.contains(related)) return
    if (dragOverCode === targetReport.code) {
      setDragOverCode(null)
    }
  }

  const handleCardDrop = async (e: React.DragEvent<HTMLDivElement>, targetReport: ReportDefinition) => {
    e.preventDefault()
    if (dragFrameRef.current != null) {
      cancelAnimationFrame(dragFrameRef.current)
      dragFrameRef.current = null
    }
    const sourceCode = draggingCodeRef.current || draggingCode || e.dataTransfer.getData('text/plain')
    draggingCodeRef.current = null
    setDraggingCode(null)
    setDragOverCode(null)

    if (!isAdmin || !sourceCode || sourceCode === targetReport.code || searchTerm.trim()) return

    // Respect current visual order when a non-default sort is active so the card lands where dropped
    const activePool = [...reports]
      .filter((r) => r.isActive)
      .sort(sortBy === 'default' ? compareReportsInDefaultOrder : compareReportsByCurrentSort)

    const sourceReport = activePool.find((r) => r.code === sourceCode)
    const destReport = activePool.find((r) => r.code === targetReport.code)
    if (!sourceReport || !destReport) return
    if (Boolean(sourceReport.isPinned) !== Boolean(destReport.isPinned)) {
      setPinErrorMessage('گزارش‌های سنجاق‌شده همیشه در بالای فهرست باقی می‌مانند؛ امکان جابجایی بین بخش سنجاق‌شده و عادی وجود ندارد.')
      return
    }

    const fromIndex = activePool.findIndex((r) => r.code === sourceCode)
    const toIndex = activePool.findIndex((r) => r.code === targetReport.code)
    if (fromIndex < 0 || toIndex < 0 || fromIndex === toIndex) return

    const reorderedActive = [...activePool]
    const [moved] = reorderedActive.splice(fromIndex, 1)
    reorderedActive.splice(toIndex, 0, moved)

    const payload = reorderedActive.map((item, idx) => ({
      code: item.code,
      displayOrder: idx + 1,
    }))
    const orderMap = new Map(payload.map((p) => [p.code, p.displayOrder]))

    const previousReports = reports
    setPinErrorMessage(null)
    setSortBy('default')
    setReports((prev) =>
      prev.map((r) => (orderMap.has(r.code) ? { ...r, displayOrder: orderMap.get(r.code)! } : r))
    )

    try {
      setSavingOrder(true)
      const updatedCatalog = await reportingApi.reorderReports(payload)
      setReports(updatedCatalog)
    } catch (err: any) {
      console.error('Failed to save custom report order:', err)
      setReports(previousReports)
      setPinErrorMessage(err?.response?.data?.error || 'خطا در ذخیره ترتیب سفارشی گزارش‌ها')
    } finally {
      setSavingOrder(false)
    }
  }

  const handleCardDragEnd = () => {
    if (dragFrameRef.current != null) {
      cancelAnimationFrame(dragFrameRef.current)
      dragFrameRef.current = null
    }
    draggingCodeRef.current = null
    setDraggingCode(null)
    setDragOverCode(null)
  }

  const handleResetCustomOrder = async () => {
    try {
      setPinErrorMessage(null)
      setResettingOrder(true)
      await reportingApi.resetReportsOrder()
      setReports((prev) => prev.map((r) => ({ ...r, displayOrder: null })))
      setSortBy('default')
    } catch (err: any) {
      console.error('Failed to reset report order:', err)
      setPinErrorMessage(err?.response?.data?.error || 'خطا در بازگردانی ترتیب پیش‌فرض گزارش‌ها')
    } finally {
      setResettingOrder(false)
    }
  }

  const handleDropReportToCategory = async (reportCode: string, targetCategoryId: number) => {
    if (dragFrameRef.current != null) {
      cancelAnimationFrame(dragFrameRef.current)
      dragFrameRef.current = null
    }
    draggingCodeRef.current = null
    setDraggingCode(null)
    setDragOverCode(null)
    const report = reports.find((r) => r.code === reportCode)
    if (!report || report.domainSource === targetCategoryId) return

    const previousReports = reports
    const targetTitle = categoriesMap[targetCategoryId]?.title || 'دسته‌بندی مقصد'
    setPinErrorMessage(null)
    setReports((prev) =>
      prev.map((r) => (r.code === reportCode ? { ...r, domainSource: targetCategoryId as any } : r))
    )

    try {
      await reportingApi.updateReportCategory(reportCode, targetCategoryId)
      const freshCats = await reportCategoriesApi.getActive().catch(() => categories)
      setCategories(freshCats || [])
      setCategoryMoveToast(`گزارش «${report.title}» با موفقیت به حوزه «${targetTitle}» منتقل شد.`)
      setTimeout(() => setCategoryMoveToast(null), 3500)
    } catch (err: any) {
      setReports(previousReports)
      setPinErrorMessage(err?.response?.data?.error || 'خطا در انتقال گزارش به دسته‌بندی جدید')
    }
  }

  const handleCategoriesChanged = async () => {
    await loadCatalog()
  }

  const loadCatalog = async () => {
    try {
      setIsLoading(true)
      const isArchivedTab = selectedSource === -1
      const querySource = isAdmin || isArchivedTab ? undefined : selectedSource
      // Admins load all including inactive to allow archiving management
      const [data, cats] = await Promise.all([
        reportingApi.getCatalog(querySource, isAdmin),
        reportCategoriesApi.getActive().catch(() => [] as ReportCategoryItem[]),
      ])
      setReports(data)
      setCategories(cats || [])
    } catch (err) {
      console.error('Failed to load standard catalog:', err)
    } finally {
      setIsLoading(false)
    }
  }

  useEffect(() => {
    if (authLoading || !isAuthenticated) return
    loadCatalog()
  }, [selectedSource, isAdmin, isAuthenticated, authLoading])

  useEffect(() => {
    if (typeof window !== 'undefined') {
      const params = new URLSearchParams(window.location.search)
      if (params.get('modal') === 'upload' && canCreateReport) {
        setIsUploadModalOpen(true)
      } else if (params.get('modal') === 'sql-server' && canCreateSqlReport) {
        setIsSqlModalOpen(true)
      }
      if (params.get('filter') === 'needs-update' && isAdmin) {
        setSelectedSource(-2)
        setSortBy('oldest_refresh')
      }
      const highlightParam = params.get('highlight')
      if (highlightParam) {
        setSearchTerm(highlightParam)
      }
    }
  }, [canCreateReport, canCreateSqlReport, isAdmin])

  const activeCount = reports.filter((r) => r.isActive).length
  const inactiveCount = reports.filter((r) => !r.isActive).length
  const needsUpdateCount = reports.filter((r) => r.isActive && r.freshness?.needsAttention).length

  const handleQuickMarkRefreshed = async (report: ReportDefinition) => {
    try {
      setFreshnessBusyCode(report.code)
      const updated = await reportingApi.markReportRefreshed(report.code)
      setReports((prev) => prev.map((r) => (r.code === updated.code ? updated : r)))
      await refreshAlerts(true)
      setCategoryMoveToast(`گزارش «${report.title}» به عنوان بروزرسانی‌شده تایید شد.`)
      setTimeout(() => setCategoryMoveToast(null), 3000)
    } catch (err: any) {
      setPinErrorMessage(err?.response?.data?.error || 'خطا در تایید بروزرسانی گزارش')
    } finally {
      setFreshnessBusyCode(null)
    }
  }

  const handleQuickExemptReport = async (report: ReportDefinition) => {
    try {
      setFreshnessBusyCode(report.code)
      const updated = await reportingApi.updateReportFreshnessSettings(report.code, {
        refreshIntervalDays: 0,
      })
      setReports((prev) => prev.map((r) => (r.code === updated.code ? updated : r)))
      await refreshAlerts(true)
      setCategoryMoveToast(`گزارش «${report.title}» از هشدار قدیمی‌شدن معاف شد.`)
      setTimeout(() => setCategoryMoveToast(null), 3000)
    } catch (err: any) {
      setPinErrorMessage(err?.response?.data?.error || 'خطا در معاف‌سازی گزارش')
    } finally {
      setFreshnessBusyCode(null)
    }
  }

  const unseenReportsCount = reports.filter((r) => r.isActive && r.isUnseen).length

  const filteredReports = reports.filter((r) => {
    // Tab filter
    if (selectedSource === -1) {
      if (r.isActive) return false
    } else if (selectedSource === -2) {
      if (!r.isActive || !r.freshness?.needsAttention) return false
    } else if (selectedSource === -3) {
      if (!r.isActive || !r.isUnseen) return false
    } else {
      if (!r.isActive) return false
      if (selectedSource !== undefined && r.domainSource !== selectedSource) return false
    }

    // Search term filter
    if (!searchTerm) return true
    const term = searchTerm.toLowerCase()
    return (
      r.title.toLowerCase().includes(term) ||
      r.code.toLowerCase().includes(term) ||
      r.description?.toLowerCase().includes(term)
    )
  })

  const getEffectiveTimestamp = (r: ReportDefinition) => {
    const iso = r.updatedAt || r.createdAt
    if (!iso) return 0
    const ms = new Date(iso).getTime()
    return Number.isNaN(ms) ? 0 : ms
  }

  const getFreshnessReferenceTimestamp = (r: ReportDefinition) => {
    const iso = r.freshness?.effectiveReferenceDate || r.updatedAt || r.createdAt
    if (!iso) return 0
    const ms = new Date(iso).getTime()
    return Number.isNaN(ms) ? 0 : ms
  }

  const compareReportsByCurrentSort = (a: ReportDefinition, b: ReportDefinition) => {
    if (sortBy === 'default') {
      return compareReportsInDefaultOrder(a, b)
    }

    // Pinned reports always appear on top regardless of the selected sort mode
    const pinDiff = Number(Boolean(b.isPinned)) - Number(Boolean(a.isPinned))
    if (pinDiff !== 0) return pinDiff

    if (a.isPinned && b.isPinned) {
      const pinTimeA = a.pinnedAt ? new Date(a.pinnedAt).getTime() : 0
      const pinTimeB = b.pinnedAt ? new Date(b.pinnedAt).getTime() : 0
      if (pinTimeB !== pinTimeA) return pinTimeB - pinTimeA
    }

    if (sortBy === 'newest') {
      const diff = getEffectiveTimestamp(b) - getEffectiveTimestamp(a)
      if (diff !== 0) return diff
      const createdDiff =
        (b.createdAt ? new Date(b.createdAt).getTime() : 0) -
        (a.createdAt ? new Date(a.createdAt).getTime() : 0)
      if (createdDiff !== 0) return createdDiff
      return a.title.localeCompare(b.title, 'fa')
    }
    if (sortBy === 'oldest') {
      const diff = getEffectiveTimestamp(a) - getEffectiveTimestamp(b)
      if (diff !== 0) return diff
      return a.title.localeCompare(b.title, 'fa')
    }
    if (sortBy === 'oldest_refresh') {
      const attentionDiff =
        Number(Boolean(b.freshness?.needsAttention)) - Number(Boolean(a.freshness?.needsAttention))
      if (attentionDiff !== 0) return attentionDiff
      const diff = getFreshnessReferenceTimestamp(a) - getFreshnessReferenceTimestamp(b)
      if (diff !== 0) return diff
      return a.title.localeCompare(b.title, 'fa')
    }
    return a.title.localeCompare(b.title, 'fa')
  }

  const sortedReports = [...filteredReports].sort(compareReportsByCurrentSort)

  const categoriesMap = React.useMemo(() => {
    return Object.fromEntries(categories.map((c) => [c.id, c]))
  }, [categories])

  const sourceTabs = React.useMemo(() => {
    const tabs: { label: string; source: number | undefined }[] = [
      { label: 'تمام حوزه‌ها', source: undefined },
    ]

    const sortedCats = [...categories].sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id)
    sortedCats.forEach((cat) => {
      tabs.push({ label: cat.title, source: cat.id })
    })

    if (isAdmin) {
      tabs.push({
        label: `بایگانی / غیرفعال (${toPersianDigits(inactiveCount)})`,
        source: -1,
      })
    }

    return tabs
  }, [categories, isAdmin, inactiveCount])

  return (
    <div className="space-y-3" dir="rtl">
      {/* Page Header (Collapsible) */}
      {isHeaderExpanded ? (
        <div className="bg-white px-4 py-2.5 rounded-xl border border-slate-200/90 shadow-2xs flex flex-col lg:flex-row lg:items-center justify-between gap-2.5">
          {isEditingHeader && isAdmin ? (
            <form onSubmit={handleSaveHeader} className="flex-1 min-w-0 space-y-2.5">
              <div className="flex items-center gap-2">
                <FileSpreadsheet className="w-5 h-5 text-amber-600 shrink-0" />
                <input
                  type="text"
                  value={headerTitleDraft}
                  onChange={(e) => setHeaderTitleDraft(e.target.value)}
                  maxLength={250}
                  placeholder="عنوان کاتالوگ گزارش‌ها..."
                  aria-label="عنوان کاتالوگ گزارش‌ها"
                  autoFocus
                  className="w-full text-sm sm:text-base font-extrabold text-slate-800 px-3 py-1.5 rounded-xl border border-amber-300 bg-amber-50/30 focus:outline-none focus:ring-2 focus:ring-amber-500/25 focus:border-amber-500"
                />
              </div>

              <textarea
                rows={2}
                value={headerSubtitleDraft}
                onChange={(e) => setHeaderSubtitleDraft(e.target.value)}
                maxLength={500}
                placeholder="توضیحات زیرعنوان (اختیاری - برای مخفی‌سازی خالی بگذارید)..."
                aria-label="توضیحات کاتالوگ گزارش‌ها"
                className="w-full text-xs text-slate-600 px-3 py-1.5 rounded-xl border border-slate-200 bg-white focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 resize-none"
              />

              {headerEditError && (
                <div className="text-[11px] font-medium text-rose-600 flex items-center gap-1">
                  <AlertTriangle className="w-3.5 h-3.5 shrink-0" />
                  <span>{headerEditError}</span>
                </div>
              )}

              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="submit"
                  disabled={savingHeader}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold text-white bg-amber-600 hover:bg-amber-700 transition-colors shadow-2xs disabled:opacity-50 cursor-pointer"
                >
                  {savingHeader ? (
                    <div className="w-3.5 h-3.5 border-2 border-white border-t-transparent rounded-full animate-spin" />
                  ) : (
                    <Check className="w-3.5 h-3.5" />
                  )}
                  <span>ذخیره تغییرات</span>
                </button>

                <button
                  type="button"
                  disabled={savingHeader}
                  onClick={handleCancelEditHeader}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-xs font-bold text-slate-600 bg-slate-100 hover:bg-slate-200 transition-colors cursor-pointer"
                >
                  <X className="w-3.5 h-3.5" />
                  <span>انصراف</span>
                </button>

                <button
                  type="button"
                  disabled={savingHeader}
                  onClick={handleResetHeaderDraft}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-xl text-xs font-bold text-slate-500 hover:text-amber-700 hover:bg-amber-50 transition-colors cursor-pointer"
                >
                  <RotateCcw className="w-3.5 h-3.5" />
                  <span>بازگردانی پیش‌فرض</span>
                </button>
              </div>
            </form>
          ) : (
            <div className="min-w-0">
              <div className="flex items-center gap-1.5">
                <h1
                  className="text-base sm:text-lg font-black text-slate-800 tracking-tight flex items-center gap-2 min-w-0"
                  title={catalogSubtitle ? `${catalogTitle} — ${catalogSubtitle}` : catalogTitle}
                >
                  <FileSpreadsheet className="w-5 h-5 text-amber-600 shrink-0" />
                  <span className="truncate">{catalogTitle}</span>
                </h1>
                {isAdmin && (
                  <IconTooltipAction
                    size="sm"
                    label="ویرایش عنوان و توضیحات"
                    onClick={handleStartEditHeader}
                    className="text-slate-400 hover:text-amber-700 hover:bg-amber-50 border border-transparent hover:border-amber-200"
                  >
                    <Pencil className="w-3.5 h-3.5" />
                  </IconTooltipAction>
                )}
              </div>
            </div>
          )}

          {/* Action Buttons, Sort & Search */}
          <div className="flex flex-wrap lg:flex-nowrap items-center gap-2 shrink-0">
            {canCreateReport && (
              <IconTooltipAction
                size="md"
                label="ایجاد گزارش جدید از اکسل"
                onClick={() => setIsUploadModalOpen(true)}
                className="bg-gradient-to-r from-emerald-600 to-teal-600 text-white shadow-xs hover:from-emerald-700 hover:to-teal-700"
              >
                <UploadCloud className="h-4 w-4" />
              </IconTooltipAction>
            )}

            {canCreateSqlReport && (
              <IconTooltipAction
                size="md"
                label="ایجاد گزارش زنده از SQL Server"
                onClick={() => setIsSqlModalOpen(true)}
                className="bg-gradient-to-r from-blue-600 to-indigo-600 text-white shadow-xs hover:from-blue-700 hover:to-indigo-700"
              >
                <Database className="h-4 w-4" />
              </IconTooltipAction>
            )}

            {isAdmin && (
              <IconTooltipAction
                size="md"
                href="/admin/report-categories"
                label="مدیریت دسته‌بندی‌ها"
                ariaLabel="مدیریت و ویرایش حوزه‌ها و دسته‌بندی‌های کاتالوگ گزارش‌ها"
                className="border border-slate-200 bg-white text-amber-600 hover:bg-slate-50 shadow-2xs"
              >
                <FolderKanban className="w-4 h-4" />
              </IconTooltipAction>
            )}

            <div className="group/action relative flex items-center gap-1.5 bg-white border border-slate-200 rounded-xl px-2.5 h-9 text-xs text-slate-600 shadow-2xs">
              <ArrowUpDown className="w-3.5 h-3.5 text-slate-400 shrink-0" />
              <select
                value={sortBy}
                onChange={(e) => setSortBy(e.target.value as 'default' | 'newest' | 'oldest' | 'oldest_refresh' | 'title')}
                aria-label="مرتب‌سازی گزارش‌ها"
                className="bg-transparent font-bold text-slate-700 text-xs focus:outline-none cursor-pointer"
              >
                <option value="default">
                  {hasCustomOrder ? 'پیش‌فرض (چیدمان سفارشی مدیر)' : 'پیش‌فرض (جدیدترین بروزرسانی)'}
                </option>
                <option value="newest">جدیدترین (آخرین بروزرسانی)</option>
                <option value="oldest">قدیمی‌ترین</option>
                <option value="oldest_refresh">نیازمند بروزرسانی (قدیمی‌ترین داده)</option>
                <option value="title">عنوان (الفبا)</option>
              </select>
              <FloatingTooltipBadge label="مرتب‌سازی" showOnFocusWithin />
            </div>

            {isAdmin && hasCustomOrder && (
              <IconTooltipAction
                size="md"
                label="بازگردانی ترتیب پیش‌فرض"
                ariaLabel="پاک‌سازی چیدمان دستی و بازگشت به ترتیب پیش‌فرض جدیدترین"
                disabled={resettingOrder || savingOrder}
                onClick={handleResetCustomOrder}
                className="border border-amber-200 bg-amber-50 text-amber-700 hover:bg-amber-100 shadow-2xs"
              >
                {resettingOrder ? (
                  <div className="w-4 h-4 border-2 border-amber-600 border-t-transparent rounded-full animate-spin" />
                ) : (
                  <ListRestart className="w-4 h-4" />
                )}
              </IconTooltipAction>
            )}

            <div className="relative w-full sm:w-56">
              <input
                type="text"
                value={searchTerm}
                onChange={(e) => setSearchTerm(e.target.value)}
                placeholder="جستجوی عنوان، کد یا شرح..."
                className="w-full h-9 text-xs pr-9 pl-3 rounded-xl border border-slate-200 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500 transition-all bg-white"
              />
              <Search className="w-4 h-4 text-slate-400 absolute right-3 top-2.5" />
            </div>

            <IconTooltipAction
              size="md"
              label="مخفی‌سازی"
              ariaLabel="بستن و مخفی‌سازی نوار عنوان و ابزارهای کاتالوگ"
              ariaExpanded={true}
              onClick={toggleHeaderExpanded}
              className="border border-slate-200 bg-slate-50 hover:bg-amber-50 hover:border-amber-200 hover:text-amber-800 text-slate-600"
            >
              <ChevronUp className="w-4 h-4" />
            </IconTooltipAction>
          </div>
        </div>
      ) : (
        <div className="bg-white px-4 py-2 rounded-xl border border-slate-200/90 shadow-2xs flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2 flex-wrap min-w-0">
            <FileSpreadsheet className="w-4 h-4 text-amber-600 shrink-0" />
            <span className="text-xs sm:text-sm font-extrabold text-slate-800 truncate">
              {catalogTitle}
            </span>
            <span className="px-2 py-0.5 rounded-lg bg-slate-100 text-slate-600 border border-slate-200/70 text-[11px] font-bold font-mono shrink-0">
              {toPersianDigits(sortedReports.length)} گزارش
            </span>
            {searchTerm.trim() && (
              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-lg bg-amber-50 text-amber-800 border border-amber-200 text-[11px] font-bold">
                <span>جستجو: «{searchTerm.trim()}»</span>
                <button
                  type="button"
                  onClick={() => setSearchTerm('')}
                  aria-label="پاک کردن عبارت جستجو"
                  title="پاک کردن جستجو"
                  className="p-0.5 rounded hover:bg-amber-200/60 text-amber-700 transition-colors cursor-pointer"
                >
                  <X className="w-3 h-3" />
                </button>
              </span>
            )}
          </div>

          <button
            type="button"
            onClick={toggleHeaderExpanded}
            aria-expanded={false}
            aria-label="نمایش نوار عنوان، جستجو و ابزارهای کاتالوگ"
            title="نمایش کامل عنوان، جستجو و ابزارهای کاتالوگ"
            className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 hover:bg-amber-50 hover:border-amber-300 hover:text-amber-800 px-3 py-1.5 text-[11px] font-bold text-slate-700 transition-colors cursor-pointer shrink-0"
          >
            <span>نمایش ابزارها و جستجو</span>
            <ChevronDown className="w-3.5 h-3.5" />
          </button>
        </div>
      )}

      {/* Category Pills (with In-Place Admin Edit, Style, Add, Delete & Drag-to-Move) */}
      <InlineCategoryPillsBar
        categories={categories}
        selectedSource={selectedSource}
        onSelectSource={setSelectedSource}
        isAdmin={isAdmin}
        totalActiveCount={activeCount}
        inactiveCount={inactiveCount}
        needsUpdateCount={needsUpdateCount}
        unseenCount={unseenReportsCount}
        draggingReportCode={draggingCode}
        onDropReportToCategory={handleDropReportToCategory}
        onCategoriesChanged={handleCategoriesChanged}
      />

      {/* Admin Freshness & Expiration Alert Summary Banner (Slim Single-Line) */}
      {isAdmin && needsUpdateCount > 0 && !isAlertBannerDismissed && (
        <div
          className="bg-gradient-to-l from-amber-50 via-rose-50/50 to-white border border-amber-200 rounded-xl px-3 py-1.5 flex flex-wrap lg:flex-nowrap items-center justify-between gap-2 shadow-2xs"
          title="می‌توانید داده‌های اکسل را جایگزین کنید، ستون‌های SQL Server را همگام‌سازی نمایید، یا گزارش‌های تاریخی را معاف کنید."
        >
          <div className="flex items-center gap-2 min-w-0">
            <BellRing className="w-4 h-4 text-amber-600 shrink-0" />
            <p className="text-xs font-bold text-slate-800 truncate">
              پایش سلامت: {toPersianDigits(needsUpdateCount)} گزارش فعال در آستانه قدیمی‌شدن یا انقضای اعتبار هستند
            </p>
          </div>

          <div className="flex items-center gap-1.5 shrink-0">
            {selectedSource !== -2 && (
              <button
                type="button"
                onClick={() => {
                  setSelectedSource(-2)
                  setSortBy('oldest_refresh')
                }}
                className="px-2.5 py-1 rounded-lg text-[11px] font-bold bg-amber-600 text-white hover:bg-amber-700 transition-colors shadow-2xs cursor-pointer whitespace-nowrap"
              >
                نمایش
              </button>
            )}
            <button
              type="button"
              onClick={() => setIsPolicyModalOpen(true)}
              className="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-[11px] font-bold bg-white text-slate-700 border border-slate-200 hover:bg-slate-50 transition-colors cursor-pointer whitespace-nowrap"
            >
              <Settings className="w-3 h-3 text-amber-600" />
              <span>تنظیمات آستانه</span>
            </button>
        <button
              type="button"
              onClick={() => setIsAlertBannerDismissed(true)}
              aria-label="بستن اعلان"
              className="p-1.5 rounded-lg text-slate-400 hover:text-slate-700 hover:bg-slate-100 cursor-pointer"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      )}

      {/* Category Move Toast */}
      {categoryMoveToast && (
        <div className="bg-emerald-50 border border-emerald-200 text-emerald-800 px-4 py-2.5 rounded-xl text-xs font-bold flex items-center justify-between gap-2 animate-in fade-in duration-150">
          <div className="flex items-center gap-2">
            <Check className="w-4 h-4 text-emerald-600 shrink-0" />
            <span>{categoryMoveToast}</span>
          </div>
          <button
            type="button"
            onClick={() => setCategoryMoveToast(null)}
            className="p-1 rounded-lg hover:bg-emerald-100 cursor-pointer"
          >
            <X className="w-3.5 h-3.5" />
          </button>
        </div>
      )}

      {/* Pin Error Alert */}
      {pinErrorMessage && (
        <div className="bg-rose-50 border border-rose-200 text-rose-700 px-4 py-2.5 rounded-xl text-xs flex items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <AlertTriangle className="w-4 h-4 shrink-0" />
            <span>{pinErrorMessage}</span>
          </div>
          <button
            type="button"
            onClick={() => setPinErrorMessage(null)}
            className="p-1 rounded-lg hover:bg-rose-100 cursor-pointer"
          >
            <X className="w-3.5 h-3.5" />
          </button>
        </div>
      )}

      {/* Report Cards Grid */}
      {isLoading ? (
        <div className="flex items-center justify-center py-20 text-xs font-bold text-slate-400">
          <span className="w-2.5 h-2.5 rounded-full bg-amber-500 animate-ping mr-2" />
          در حال بارگذاری کاتالوگ گزارش‌ها...
        </div>
      ) : sortedReports.length === 0 ? (
        <div className="bg-white rounded-2xl border border-slate-200 p-12 text-center text-slate-400 text-xs">
          گزارشی منطبق با جستجو یافت نشد
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
          {sortedReports.map((report, cardIndex) => {
            const domainName = categoriesMap[report.domainSource]?.title || DOMAIN_SOURCE_NAMES_FA[report.domainSource] || 'سازمانی'
            const categoryName = CATEGORY_NAMES_FA[report.category] || 'تحلیلی'
            const isSqlServer = report.sourceKind === 'SqlServer'
            const isExcel =
              report.sourceKind === 'Excel' ||
              (!isSqlServer && !report.isSystemReport && report.code.startsWith('REP_CUSTOM_'))
            const isCustom = !report.isSystemReport && (isSqlServer || isExcel)
            const isInactive = !report.isActive
            const origin = isSqlServer ? 'SqlServer' : isExcel ? 'Excel' : 'System'
            const visuals = resolveEffectiveReportVisuals({
              origin,
              visualSettings: report.viewSettings?.visualSettings,
              policy: reportVisualPolicy,
              prefersReducedMotion,
              isInactive,
            })
            const DomainBadgeIcon = categoriesMap[report.domainSource]?.iconName
              ? resolveMenuIcon(categoriesMap[report.domainSource].iconName!, FolderKanban)
              : DOMAIN_FALLBACK_ICONS[report.domainSource] || FolderKanban
            const CardCustomIcon = visuals.iconName ? resolveMenuIcon(visuals.iconName, FileSpreadsheet) : null
            const canDragCard = isAdmin && !isInactive && !savingOrder && !searchTerm.trim()
            const isDragging = draggingCode === report.code
            const isDragOver = dragOverCode === report.code

            return (
              <div
                key={report.code}
                data-report-card={report.code}
                onClick={(e) => {
                  if (isDragging) return
                  const selection = typeof window !== 'undefined' ? window.getSelection()?.toString() : ''
                  if (selection && selection.trim().length > 0) return
                  const target = e.target as HTMLElement | null
                  if (target?.closest('button, a, input, select, textarea, [data-no-card-nav]')) return
                  router.push(`/reporting/standard/${encodeURIComponent(report.code)}`)
                }}
                onDragOver={(e) => handleCardDragOver(e, report)}
                onDragLeave={(e) => handleCardDragLeave(e, report)}
                onDrop={(e) => handleCardDrop(e, report)}
                onDragEnd={handleCardDragEnd}
                style={
                  visuals.entranceAnimation
                    ? { animationDelay: `${Math.min(cardIndex, 8) * 35}ms` }
                    : undefined
                }
                className={`min-w-0 group relative rounded-2xl p-5 border shadow-xs transition-all duration-200 flex flex-col justify-between cursor-pointer ${
                  visuals.cardContainerClass
                } ${visuals.entranceAnimation ? 'animate-report-fade-up' : ''} ${
                  report.isPinned && !isInactive
                    ? 'ring-2 ring-amber-400/60 border-amber-300'
                    : !isInactive && report.unseenStatus === 'updated'
                      ? 'ring-2 ring-indigo-400/60 border-indigo-300 bg-indigo-50/25'
                      : !isInactive && report.unseenStatus === 'new'
                        ? 'ring-2 ring-teal-400/60 border-teal-300 bg-teal-50/25'
                        : ''
                } ${
                  isDragging ? 'opacity-50' : ''
                } ${isDragOver ? 'ring-2 ring-indigo-500 border-indigo-400 bg-indigo-50/30' : ''}`}
              >
                {visuals.showTopBanner && (
                  <div className={`h-1.5 -mx-5 -mt-5 mb-4 rounded-t-2xl ${visuals.palette.topBannerGradient}`} />
                )}
                {!isInactive && report.isUnseen && (
                  <div className="mb-2 flex items-center">
                    <span
                      className={`inline-flex items-center gap-1.5 px-2 py-0.5 rounded-full text-[10px] font-bold border ${
                        report.unseenStatus === 'updated'
                          ? 'bg-indigo-100 text-indigo-800 border-indigo-200'
                          : 'bg-teal-100 text-teal-800 border-teal-200'
                      }`}
                    >
                      <span
                        className={`w-1.5 h-1.5 rounded-full ${
                          report.unseenStatus === 'updated' ? 'bg-indigo-600' : 'bg-teal-600'
                        }`}
                      />
                      {report.unseenStatus === 'updated' ? 'بروزرسانی جدید' : 'دیده‌نشده'}
                    </span>
                  </div>
                )}
                <div>
                  {/* Badges */}
                  <div className="flex items-center justify-between gap-2 mb-3">
                    <div className="flex items-center gap-1.5 min-w-0">
                      {isAdmin && !isInactive && (
                        <div
                          role="button"
                          tabIndex={canDragCard ? 0 : -1}
                          aria-disabled={!canDragCard}
                          draggable={canDragCard}
                          onDragStart={(e) => handleCardDragStart(e, report)}
                          onDragEnd={handleCardDragEnd}
                          aria-label="جابجایی ترتیب نمایش گزارش با کشیدن و رها کردن"
                          className={`group/action relative p-1 rounded-lg border transition-colors shrink-0 select-none ${
                            canDragCard
                              ? 'border-slate-200 bg-slate-50 text-slate-400 hover:text-amber-700 hover:bg-amber-50 hover:border-amber-300 cursor-grab active:cursor-grabbing'
                              : 'border-slate-100 bg-slate-50/50 text-slate-300 cursor-not-allowed'
                          }`}
                        >
                          <GripVertical className="w-3.5 h-3.5" />
                          <FloatingTooltipBadge
                            placement="bottom"
                            label="کشیدن و رها کردن برای تغییر ترتیب"
                          />
                        </div>
                      )}
                      {CardCustomIcon && (
                        <span className={`p-1 rounded-lg border shrink-0 ${visuals.palette.iconBg}`}>
                          <CardCustomIcon className="w-3.5 h-3.5" />
                        </span>
                      )}
                      <IconTooltipAction
                        asStatus
                        size="xs"
                        tooltipPlacement="bottom"
                        label={report.code}
                        className="bg-slate-100 text-slate-600 border border-slate-200"
                      >
                        <Code2 className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    </div>

                    <div className="flex items-center gap-1 shrink-0">
                      {report.isPinned && (
                        <IconTooltipAction
                          asStatus
                          size="xs"
                          tooltipPlacement="bottom"
                          label={
                            report.pinnedAt
                              ? `سنجاق شده در ${formatIsoToJalali(report.pinnedAt, true)}`
                              : 'سنجاق شده در بالای فهرست'
                          }
                          className="bg-amber-100 text-amber-800 border border-amber-300"
                        >
                          <Pin className="w-3.5 h-3.5" />
                        </IconTooltipAction>
                      )}
                      {isInactive && (
                        <IconTooltipAction
                          asStatus
                          size="xs"
                          tooltipPlacement="bottom"
                          label={report.isExpired ? 'بایگانی (انقضای مهلت)' : 'بایگانی شده'}
                          className={`border ${
                            report.isExpired
                              ? 'bg-rose-50 text-rose-700 border-rose-300'
                              : 'bg-slate-200 text-slate-700 border-slate-300'
                          }`}
                        >
                          <Archive className="w-3.5 h-3.5" />
                        </IconTooltipAction>
                      )}

                      {!isInactive && report.expiresAt && (
                        <IconTooltipAction
                          asStatus
                          size="xs"
                          tooltipPlacement="bottom"
                          label={`${formatRemainingTtl(report.expiresAt)} — مهلت اعتبار تا ${formatIsoToJalali(report.expiresAt, true)}`}
                          className={`border ${
                            isExpiringSoon(report.expiresAt)
                              ? 'bg-amber-100 text-amber-800 border-amber-300 animate-pulse'
                              : 'bg-blue-50 text-blue-700 border-blue-200'
                          }`}
                        >
                          <Clock className="w-3.5 h-3.5" />
                        </IconTooltipAction>
                      )}

                      {isSqlServer && (
                        <IconTooltipAction
                          asStatus
                          size="xs"
                          tooltipPlacement="bottom"
                          label="SQL Server زنده"
                          className="bg-blue-50 text-blue-700 border border-blue-200"
                        >
                          {visuals.showLiveBeacon ? (
                            <span className="relative flex h-2.5 w-2.5 shrink-0">
                              <span
                                className={`animate-ping absolute inline-flex h-full w-full rounded-full opacity-75 ${visuals.palette.liveDotPing}`}
                              />
                              <span
                                className={`relative inline-flex rounded-full h-2.5 w-2.5 ${visuals.palette.liveDotBg}`}
                              />
                            </span>
                          ) : (
                            <Database className="w-3.5 h-3.5" />
                          )}
                        </IconTooltipAction>
                      )}

                      {isExcel && (
                        <IconTooltipAction
                          asStatus
                          size="xs"
                          tooltipPlacement="bottom"
                          label="بارگذاری شده از اکسل"
                          className="bg-emerald-50 text-emerald-700 border border-emerald-200"
                        >
                          <FileSpreadsheet className="w-3.5 h-3.5" />
                        </IconTooltipAction>
                      )}

                      <IconTooltipAction
                        asStatus
                        size="xs"
                        tooltipPlacement="bottom"
                        label={domainName}
                        className={`border ${visuals.palette.badgeTint}`}
                      >
                        <DomainBadgeIcon className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    </div>
                  </div>

                  {/* Title & Description */}
                  <h3 className={`font-extrabold text-sm text-slate-800 mb-2 leading-snug ${visuals.palette.titleHover} transition-colors`}>
                    {report.title}
                  </h3>

                  <p className="text-xs text-slate-500 line-clamp-3 mb-4 leading-relaxed">
                    {report.description}
                  </p>
                </div>

                {/* Footer details & Actions */}
                <div className="pt-3 border-t border-slate-100 flex flex-col gap-3 mt-auto">
                  {isAdmin && report.freshness && !isInactive && report.freshness.needsAttention && (
                    <div
                      className={`px-2.5 py-1.5 rounded-xl border text-[11px] font-bold flex items-center justify-between gap-2 ${
                        report.freshness.level === 'critical'
                          ? 'bg-rose-50 border-rose-200 text-rose-800'
                          : 'bg-amber-50 border-amber-200 text-amber-800'
                      }`}
                    >
                      <span className="truncate">
                        {toPersianDigits(report.freshness.reasons[0] || 'نیازمند بروزرسانی')}
                      </span>
                      <div className="flex items-center gap-1 shrink-0">
                        {isExcel && (
                          <button
                            type="button"
                            onClick={() => setExcelUpdateReport(report)}
                            title="بارگذاری فایل اکسل جدید"
                            className="p-1 rounded-lg bg-white/80 hover:bg-emerald-600 hover:text-white text-emerald-700 border border-emerald-200 transition-colors cursor-pointer"
                          >
                            <UploadCloud className="w-3 h-3" />
                          </button>
                        )}
                        <button
                          type="button"
                          disabled={freshnessBusyCode === report.code}
                          onClick={() => handleQuickMarkRefreshed(report)}
                          title="تایید بروزرسانی و بازنشانی شمارنده"
                          className="p-1 rounded-lg bg-white/80 hover:bg-emerald-600 hover:text-white text-emerald-700 border border-emerald-200 transition-colors cursor-pointer disabled:opacity-50"
                        >
                          <Check className="w-3 h-3" />
                        </button>
                        <button
                          type="button"
                          disabled={freshnessBusyCode === report.code}
                          onClick={() => handleQuickExemptReport(report)}
                          title="معاف‌سازی از هشدار قدیمی‌شدن (گزارش تاریخی)"
                          className="p-1 rounded-lg bg-white/80 hover:bg-slate-700 hover:text-white text-slate-600 border border-slate-200 transition-colors cursor-pointer disabled:opacity-50"
                        >
                          <EyeOff className="w-3 h-3" />
                        </button>
                      </div>
                    </div>
                  )}

                  {isAdmin && report.freshness?.level === 'exempt' && !isInactive && (
                    <div className="text-[10px] font-semibold text-slate-400 flex items-center gap-1">
                      <EyeOff className="w-3 h-3" />
                      <span>معاف از هشدار قدیمی‌شدن</span>
                    </div>
                  )}

                  <div className="flex items-center justify-between gap-2 text-[11px] text-slate-400">
                    {(report.freshness?.effectiveReferenceDate || report.updatedAt || report.createdAt) ? (
                      <span
                        tabIndex={0}
                        className="group/action relative flex items-center gap-1 text-slate-600 font-medium whitespace-nowrap rounded-md focus:outline-none focus-visible:ring-2 focus-visible:ring-amber-500/40"
                      >
                        <Calendar className="w-3.5 h-3.5 text-amber-600 shrink-0" />
                        <span>
                          {formatIsoToJalali(
                            report.freshness?.effectiveReferenceDate || report.updatedAt || report.createdAt,
                            true
                          )}
                        </span>
                        <FloatingTooltipBadge
                          label={
                            report.freshness?.lastDataRefreshedAt
                              ? `آخرین بروزرسانی داده: ${formatIsoToJalali(report.freshness.lastDataRefreshedAt, true)} | ایجاد: ${formatIsoToJalali(report.createdAt, true)}`
                              : report.updatedAt
                                ? `آخرین بروزرسانی: ${formatIsoToJalali(report.updatedAt, true)} | تاریخ ایجاد: ${formatIsoToJalali(report.createdAt, true)}`
                                : `تاریخ ایجاد گزارش: ${formatIsoToJalali(report.createdAt, true)}`
                          }
                        />
                      </span>
                    ) : (
                      <span />
                    )}
                    <div className="flex items-center gap-1.5 shrink-0">
                      <IconTooltipAction
                        asStatus
                        size="xs"
                        label={`${toPersianDigits(report.columns?.length || 0)} ستون`}
                        className="bg-slate-100 text-slate-600 border border-slate-200"
                      >
                        <Columns className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                      <IconTooltipAction
                        asStatus
                        size="xs"
                        label={categoryName}
                        className="bg-slate-100 text-slate-600 border border-slate-200"
                      >
                        <Layers className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    </div>
                  </div>

                  <div
                    className="flex flex-wrap items-center gap-1.5"
                    onClick={(e) => e.stopPropagation()}
                  >
                    {/* Custom Report Actions: Direct Delete & Tweak */}
                    {isCustom ? (
                      <>
                        {canDeleteReport && (
                          <IconTooltipAction
                            label="حذف"
                            ariaLabel="حذف گزارش و پاک‌سازی جدول داده"
                            onClick={() => setDeleteTargetReport(report)}
                            className="text-red-600 bg-red-50 hover:bg-red-600 hover:text-white shadow-2xs"
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                          </IconTooltipAction>
                        )}

                        {canEditReport && (
                          <IconTooltipAction
                            label="ویرایش"
                            ariaLabel="ویرایش و سفارشی‌سازی ستون‌ها"
                            onClick={() => setTweakReportCode(report.code)}
                            className="text-purple-700 bg-purple-50 hover:bg-purple-600 hover:text-white shadow-2xs"
                          >
                            <SlidersHorizontal className="w-3.5 h-3.5" />
                          </IconTooltipAction>
                        )}
                      </>
                    ) : (
                      /* Standard Report Administrative Action: View Settings & Archive / Reactivate */
                      <>
                        {(isAdmin || canEditReport) && (
                          <IconTooltipAction
                            label="تب‌های نمایش"
                            ariaLabel="تنظیم نمایش یا عدم نمایش تب‌های گزارش"
                            onClick={() => setViewSettingsReport(report)}
                            className="text-purple-700 bg-purple-50 hover:bg-purple-600 hover:text-white shadow-2xs"
                          >
                            <LayoutGrid className="w-3.5 h-3.5" />
                          </IconTooltipAction>
                        )}
                        {isAdmin && (
                          <IconTooltipAction
                            label={report.isActive ? 'بایگانی' : 'فعال‌سازی'}
                            ariaLabel={report.isActive ? 'بایگانی گزارش' : 'فعال‌سازی مجدد گزارش'}
                            onClick={() => setDeleteTargetReport(report)}
                            className={
                              report.isActive
                                ? 'text-slate-600 bg-slate-100 hover:bg-amber-100 hover:text-amber-800 shadow-2xs'
                                : 'text-emerald-700 bg-emerald-50 hover:bg-emerald-600 hover:text-white shadow-2xs'
                            }
                          >
                            {report.isActive ? (
                              <Archive className="w-3.5 h-3.5" />
                            ) : (
                              <RotateCcw className="w-3.5 h-3.5" />
                            )}
                          </IconTooltipAction>
                        )}
                      </>
                    )}

                    {/* Admin Pin to Top & Add to Menu actions */}
                    {isAdmin && (
                      <IconTooltipAction
                        label={report.isPinned ? 'لغو سنجاق' : 'سنجاق به بالا'}
                        ariaLabel={report.isPinned ? 'لغو سنجاق گزارش از بالای فهرست' : 'سنجاق کردن گزارش در بالای فهرست'}
                        disabled={togglingPinCode === report.code}
                        onClick={() => handleTogglePinReport(report)}
                        className={
                          report.isPinned
                            ? 'text-amber-800 bg-amber-100 border border-amber-300 hover:bg-amber-200 shadow-2xs'
                            : 'text-slate-600 bg-slate-100 hover:bg-amber-100 hover:text-amber-800 shadow-2xs'
                        }
                      >
                        {togglingPinCode === report.code ? (
                          <div className="w-3.5 h-3.5 border-2 border-amber-600 border-t-transparent rounded-full animate-spin" />
                        ) : report.isPinned ? (
                          <PinOff className="w-3.5 h-3.5" />
                        ) : (
                          <Pin className="w-3.5 h-3.5" />
                        )}
                      </IconTooltipAction>
                    )}

                    {isAdmin && (
                      isReportInMenu(report.code) ? (
                        <IconTooltipAction
                          asStatus
                          label="در منو"
                          ariaLabel="این گزارش در حال حاضر در منوی گزارش‌ها موجود است"
                          className="text-emerald-700 bg-emerald-50 border border-emerald-200 shadow-2xs"
                        >
                          <CheckCircle2 className="w-3.5 h-3.5 text-emerald-600" />
                        </IconTooltipAction>
                      ) : (
                        <IconTooltipAction
                          label="افزودن به منو"
                          ariaLabel="افزودن و تخصیص مستقیم این گزارش به منوی سامانه گزارش‌ها"
                          onClick={() => handleOpenPinModal(report)}
                          className="text-amber-700 bg-amber-50 hover:bg-amber-600 hover:text-white shadow-2xs"
                        >
                          <Plus className="w-3.5 h-3.5" />
                        </IconTooltipAction>
                      )
                    )}

                    {canPreviewReport && (
                      <IconTooltipAction
                        label="پیش‌نمایش"
                        ariaLabel={`پیش‌نمایش سریع گزارش ${report.title}`}
                        onClick={() => setPreviewReport(report)}
                        className="text-sky-700 bg-sky-50 hover:bg-sky-600 hover:text-white shadow-2xs"
                      >
                        <Eye className="w-3.5 h-3.5" />
                      </IconTooltipAction>
                    )}

                    <Link
                      href={`/reporting/standard/${report.code}`}
                      className={`ms-auto inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-bold transition-all shadow-xs whitespace-nowrap shrink-0 ${visuals.palette.runButton}`}
                    >
                      <span>اجرا</span>
                      <ArrowLeft className="w-3.5 h-3.5 group-hover:-translate-x-0.5 transition-transform" />
                    </Link>
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      )}

      {/* Quick Preview Modal (does NOT mark report viewed) */}
      <ReportQuickPreviewModal
        report={previewReport}
        isOpen={canPreviewReport && Boolean(previewReport)}
        onClose={() => setPreviewReport(null)}
      />

      {/* Upload Wizard Modal */}
      <ExcelReportUploadModal
        isOpen={isUploadModalOpen && canCreateReport}
        onClose={() => setIsUploadModalOpen(false)}
        onReportCreated={() => {
          loadCatalog()
          refreshAlerts(true)
        }}
        onOpenTweakStudio={(code) => {
          setTweakReportCode(code)
        }}
      />

      {/* SQL Server Live Report Wizard Modal */}
      <SqlServerReportModal
        isOpen={isSqlModalOpen && canCreateSqlReport}
        onClose={() => setIsSqlModalOpen(false)}
        onReportCreated={() => {
          loadCatalog()
          refreshAlerts(true)
        }}
        onOpenTweakStudio={(code) => {
          setTweakReportCode(code)
        }}
      />

      {/* Tweak Studio Drawer */}
      <ReportTweakDrawer
        isOpen={!!tweakReportCode}
        reportCode={tweakReportCode}
        onClose={() => setTweakReportCode(null)}
        onSaved={() => {
          loadCatalog()
          refreshAlerts(true)
        }}
      />

      {/* View Settings Modal (for System Reports) */}
      <ReportViewSettingsModal
        isOpen={!!viewSettingsReport}
        report={viewSettingsReport}
        onClose={() => setViewSettingsReport(null)}
        onSaved={(updated) => {
          setReports((prev) => prev.map((r) => (r.code === updated.code ? updated : r)))
          refreshAlerts(true)
        }}
      />

      {/* Delete / Archive Report Confirmation Modal */}
      <DeleteReportModal
        isOpen={!!deleteTargetReport}
        report={deleteTargetReport}
        onClose={() => setDeleteTargetReport(null)}
        onDeleted={(code) => {
          setReports((prev) => prev.filter((r) => r.code !== code))
          loadCatalog()
          refreshAlerts(true)
        }}
        onStatusChanged={(code, newStatus) => {
          setReports((prev) =>
            prev.map((r) => (r.code === code ? { ...r, isActive: newStatus } : r))
          )
          loadCatalog()
          refreshAlerts(true)
        }}
      />

      {/* Excel Replace/Append Data Update Modal */}
      <ExcelDatasetUpdateModal
        isOpen={!!excelUpdateReport}
        reportCode={excelUpdateReport?.code || null}
        reportTitle={excelUpdateReport?.title}
        onClose={() => setExcelUpdateReport(null)}
        onUpdated={() => {
          loadCatalog()
          refreshAlerts(true)
        }}
      />

      {/* Global Freshness Policy Settings Modal */}
      <ReportFreshnessPolicyModal
        isOpen={isPolicyModalOpen}
        onClose={() => setIsPolicyModalOpen(false)}
        onSaved={() => {
          loadCatalog()
        }}
      />

      {/* Quick Add to Menu Dialog */}
      {pinTargetReport && (
        <div className="fixed inset-0 bg-slate-900/50 backdrop-blur-[1px] flex items-center justify-center p-4 z-50">
          <div className="bg-white rounded-2xl border border-gray-200 shadow-2xl max-w-md w-full p-5 space-y-4 animate-in fade-in zoom-in-95 duration-150">
            <div className="flex items-center justify-between border-b border-gray-100 pb-3">
              <div className="flex items-center gap-2">
                <div className="p-2 rounded-xl bg-amber-50 text-amber-600 border border-amber-100">
                  <FileSpreadsheet className="w-4 h-4" />
                </div>
                <div>
                  <h3 className="text-sm font-bold text-gray-900">افزودن گزارش به منوی ناوبری</h3>
                  <span className="text-[10px] text-gray-400 font-mono">{pinTargetReport.code}</span>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setPinTargetReport(null)}
                className="p-1 rounded-lg text-gray-400 hover:text-gray-700 hover:bg-gray-100 transition-colors"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            {pinFeedback && (
              <div
                className={`p-3 rounded-xl text-xs flex items-center gap-2 ${
                  pinFeedback.type === 'success'
                    ? 'bg-emerald-50 text-emerald-800 border border-emerald-200'
                    : 'bg-rose-50 text-rose-800 border border-rose-200'
                }`}
              >
                {pinFeedback.type === 'success' ? (
                  <Check className="w-4 h-4 text-emerald-600 flex-shrink-0" />
                ) : (
                  <AlertTriangle className="w-4 h-4 text-rose-600 flex-shrink-0" />
                )}
                <span>{pinFeedback.message}</span>
              </div>
            )}

            <div className="space-y-3">
              <div>
                <label className="block text-xs font-bold text-gray-800 mb-1">
                  عنوان نمایشی در منوی گزارش‌ها *
                </label>
                <input
                  type="text"
                  value={pinTitle}
                  onChange={(e) => setPinTitle(e.target.value)}
                  placeholder="عنوان گزارش در منو..."
                  className="w-full px-3 py-2 text-xs rounded-xl border border-gray-300 focus:outline-none focus:ring-2 focus:ring-amber-500/20 focus:border-amber-500"
                />
              </div>

              <div className="p-2.5 rounded-xl bg-slate-50 border border-slate-200/80 text-[11px] text-slate-600 space-y-1">
                <div className="flex items-center justify-between">
                  <span className="text-slate-400">سامانه والد:</span>
                  <span className="font-bold text-slate-800">هوش تجاری و نظارت (module_reporting)</span>
                </div>
                <div className="flex items-center justify-between">
                  <span className="text-slate-400">مسیر مقصد:</span>
                  <span className="font-mono text-slate-700" dir="ltr">/reporting/standard/{pinTargetReport.code}</span>
                </div>
              </div>
            </div>

            <div className="flex items-center justify-end gap-2 pt-2 border-t border-gray-100">
              <button
                type="button"
                onClick={() => setPinTargetReport(null)}
                className="px-3 py-1.5 text-xs font-bold text-gray-600 hover:bg-gray-100 rounded-xl transition-colors"
              >
                انصراف
              </button>
              <button
                type="button"
                disabled={pinSubmitting || !pinTitle.trim()}
                onClick={handleConfirmPin}
                className="px-4 py-1.5 text-xs font-bold text-white bg-amber-600 hover:bg-amber-700 rounded-xl transition-colors shadow flex items-center gap-1.5 disabled:opacity-50"
              >
                {pinSubmitting ? (
                  <div className="w-3.5 h-3.5 border-2 border-white border-t-transparent rounded-full animate-spin" />
                ) : (
                  <Plus className="w-3.5 h-3.5" />
                )}
                <span>تایید و افزودن به منو</span>
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
