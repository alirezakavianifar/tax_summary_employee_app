'use client'

import React, { Suspense, useCallback, useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'next/navigation'
import {
  Database,
  UploadCloud,
  Printer,
  Download,
  FolderArchive,
  Trash2,
  Loader2,
  Search,
  Layers,
  Calendar,
  Clock,
  ListChecks,
  X,
  CheckCircle2,
  AlertCircle,
  RefreshCw,
  ArrowRight,
} from 'lucide-react'
import ProtectedRoute from '@/components/ProtectedRoute'
import { useBranding } from '@/contexts/BrandingContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { taxDebtApi } from '@/lib/api/taxDebt'
import { toEnglishDigits, toPersianDigits } from '@/lib/jalali'
import {
  buildGroups,
  buildYearSummaries,
  computePenalties,
  fmtFaNum,
} from '@/lib/taxDebtEngine'
import { TaxDebtDossierCard } from '@/components/tax-debt/TaxDebtDossierCard'
import { TaxDebtDirectoryGrid, type TaxDebtDirectoryRow } from '@/components/tax-debt/TaxDebtDirectoryGrid'
import { TaxDebtGroupedTable } from '@/components/tax-debt/TaxDebtGroupedTable'
import { TaxDebtYearsGrid } from '@/components/tax-debt/TaxDebtYearsGrid'
import { TaxDebtPenaltyTable } from '@/components/tax-debt/TaxDebtPenaltyTable'
import { TaxDebtAllRowsTable } from '@/components/tax-debt/TaxDebtAllRowsTable'
import { TaxDebtImportModal } from '@/components/tax-debt/TaxDebtImportModal'
import type {
  TaxDebtGroupByOption,
  TaxDebtSortByOption,
  TaxSqlStatementSource,
  TaxStatementDossierDetail,
  TaxStatementDossierSummary,
  UpdateTaxStatementIdentityPayload,
} from '@/types/taxDebt'

type ActiveTab = 'groups' | 'years' | 'penalty' | 'allrows'

const VIEW_META: Record<ActiveTab, { crumb: string; title: string }> = {
  groups: {
    crumb: 'تحلیل بدهی مالیاتی / گزارش تجمیعی و گروه‌بندی',
    title: 'صورت وضعیت جامع بدهی‌ها و بستانکاری‌های مالیاتی',
  },
  years: {
    crumb: 'تحلیل بدهی مالیاتی / تفکیک عملکرد سنوات',
    title: 'خلاصه تراز مالیاتی به تفکیک هر سال عملکرد',
  },
  penalty: {
    crumb: 'تحلیل بدهی مالیاتی / محاسبه جریمه دیرکرد',
    title: 'محاسبه روزشمار و ماه‌به‌ماه جرایم تأخیر پرداخت',
  },
  allrows: {
    crumb: 'تحلیل بدهی مالیاتی / ریز کل تراکنش‌ها',
    title: 'جدول کامل اسناد و تراکنش‌های ثبت‌شده پرونده',
  },
}

function TaxDebtWorkspaceContent() {
  const searchParams = useSearchParams()
  const { branding } = useBranding()
  const { isActionVisible } = useMenuSettings()

  const canUseSql = isActionVisible('action_tax_debt_import_sql', 'module_tax_debt')
  const canWriteSql = isActionVisible('action_tax_debt_sql_write', 'module_tax_debt')
  const canDelete = isActionVisible('action_tax_debt_delete', 'module_tax_debt')

  const [activeTab, setActiveTab] = useState<ActiveTab>('groups')
  const [dossier, setDossier] = useState<TaxStatementDossierDetail | null>(null)
  const [savedDossiers, setSavedDossiers] = useState<TaxStatementDossierSummary[]>([])
  const [loadingDossiers, setLoadingDossiers] = useState(false)
  const [loadingDetail, setLoadingDetail] = useState(false)
  const [drawerOpen, setDrawerOpen] = useState(false)
  const [dossierSearch, setDossierSearch] = useState('')
  const [selectedDossierIds, setSelectedDossierIds] = useState<Set<string>>(new Set())
  const [isDeletingBatch, setIsDeletingBatch] = useState(false)

  const [importModalOpen, setImportModalOpen] = useState(false)
  const [importSource, setImportSource] = useState<'excel' | 'pdf' | 'sql' | 'sql-sync'>('excel')

  // Directory-first master-detail state
  const [directoryMode, setDirectoryMode] = useState<'local' | 'sql'>('local')
  const [sqlSources, setSqlSources] = useState<TaxSqlStatementSource[]>([])
  const [selectedSqlSourceId, setSelectedSqlSourceId] = useState('')
  const [sqlDirectoryRows, setSqlDirectoryRows] = useState<TaxDebtDirectoryRow[]>([])
  const [sqlDirectoryLoading, setSqlDirectoryLoading] = useState(false)
  const [sqlDirectoryError, setSqlDirectoryError] = useState<string | null>(null)
  const [sqlTotalTaxpayers, setSqlTotalTaxpayers] = useState(0)
  const [sqlPageNumber, setSqlPageNumber] = useState(1)
  const [sqlTotalPages, setSqlTotalPages] = useState(1)
  const [sqlPageSize, setSqlPageSize] = useState(50)
  const [sqlSearch, setSqlSearch] = useState('')
  const [loadingRowKey, setLoadingRowKey] = useState<string | null>(null)

  const [groupBy, setGroupBy] = useState<TaxDebtGroupByOption>('debtType')
  const [yearFilter, setYearFilter] = useState('')
  const [groupSearch, setGroupSearch] = useState('')
  const [sortBy, setSortBy] = useState<TaxDebtSortByOption>('customOrder')
  const [selectedGroupKeys, setSelectedGroupKeys] = useState<Set<string>>(new Set())

  const [isSavingIdentity, setIsSavingIdentity] = useState(false)
  const [isRefreshingSql, setIsRefreshingSql] = useState(false)
  const [isExporting, setIsExporting] = useState(false)
  const [toastMsg, setToastMsg] = useState<{ text: string; type: 'ok' | 'err' } | null>(null)

  const showToast = useCallback((text: string, type: 'ok' | 'err' = 'ok') => {
    setToastMsg({ text, type })
    setTimeout(() => setToastMsg(null), 3500)
  }, [])

  const fetchDossiers = useCallback(async (q?: string) => {
    setLoadingDossiers(true)
    try {
      const list = await taxDebtApi.getDossiers(q)
      setSavedDossiers(list)
    } catch {
      // Non-fatal
    } finally {
      setLoadingDossiers(false)
    }
  }, [])

  const fetchSqlSources = useCallback(async () => {
    if (!canUseSql) return
    try {
      const list = await taxDebtApi.getSqlSources()
      setSqlSources(list)
    } catch {
      // Non-fatal
    }
  }, [canUseSql])

  const fetchSqlDirectory = useCallback(
    async (sourceId: string, page = 1, pageSize = 50, search = '') => {
      if (!sourceId) return
      setSqlDirectoryLoading(true)
      setSqlDirectoryError(null)
      try {
        const res = await taxDebtApi.querySqlDirectory({
          sqlSourceId: sourceId,
          pageNumber: page,
          pageSize,
          search: search.trim() || undefined,
        })
        setSqlDirectoryRows(
          res.items.map((item) => ({
            key: `sql:${item.nationalId}`,
            nationalId: item.nationalId,
            taxpayerName: item.taxpayerName || `مؤدی (${item.nationalId})`,
            taxSource: item.taxSource || null,
            rowCount: item.rowCount,
            totalDebit: item.totalDebit,
            totalCredit: item.totalCredit,
            netBalance: item.netBalance,
          }))
        )
        setSqlTotalTaxpayers(res.totalTaxpayers)
        setSqlPageNumber(res.pageNumber)
        setSqlTotalPages(res.totalPages)
      } catch (err: any) {
        setSqlDirectoryRows([])
        setSqlDirectoryError(err.response?.data?.error || 'خطا در دریافت فهرست مؤدیان از SQL Server')
      } finally {
        setSqlDirectoryLoading(false)
      }
    },
    []
  )

  useEffect(() => {
    fetchDossiers()
    fetchSqlSources()
  }, [fetchDossiers, fetchSqlSources])

  useEffect(() => {
    if (directoryMode !== 'sql' || !selectedSqlSourceId) return
    fetchSqlDirectory(selectedSqlSourceId, sqlPageNumber, sqlPageSize, sqlSearch)
  }, [directoryMode, selectedSqlSourceId, sqlPageNumber, sqlPageSize, sqlSearch, fetchSqlDirectory])

  const localDirectoryRows = useMemo<TaxDebtDirectoryRow[]>(() => {
    const byKey = new Map<string, TaxDebtDirectoryRow>()
    for (const d of savedDossiers) {
      const nid = (d.nationalId || '').trim()
      const key = nid ? `nid:${nid}` : `id:${d.id}`
      const existing = byKey.get(key)
      if (!existing) {
        byKey.set(key, {
          key,
          dossierId: d.id,
          nationalId: nid,
          taxpayerName: d.taxpayerName,
          taxOffice: d.taxOffice,
          taxSource: d.taxSource,
          economicCode: d.economicCode,
          yearsSpan: d.yearsSpan,
          rowCount: d.totalRowCount,
          totalDebit: d.totalDebit,
          totalCredit: d.totalCredit,
          netBalance: d.netBalance,
          sourceTypeLabel: d.sourceTypeLabel,
          updatedAt: d.updatedAt || d.createdAt,
        })
      } else {
        existing.rowCount += d.totalRowCount
        existing.totalDebit += d.totalDebit
        existing.totalCredit += d.totalCredit
        existing.netBalance += d.netBalance
        if (!existing.taxOffice && d.taxOffice) existing.taxOffice = d.taxOffice
        if (!existing.economicCode && d.economicCode) existing.economicCode = d.economicCode
        if (!existing.taxSource && d.taxSource) existing.taxSource = d.taxSource
        const candidateTs = d.updatedAt || d.createdAt
        if (candidateTs) {
          const prevMs = existing.updatedAt ? Date.parse(existing.updatedAt) : 0
          const nextMs = Date.parse(candidateTs)
          if (!Number.isNaN(nextMs) && nextMs > (Number.isNaN(prevMs) ? 0 : prevMs)) {
            existing.updatedAt = candidateTs
          }
        }
      }
    }
    return Array.from(byKey.values())
  }, [savedDossiers])

  useEffect(() => {
    const src = searchParams?.get('source')
    if (src === 'sql-sync' && canWriteSql) {
      setImportSource('sql-sync')
      setImportModalOpen(true)
    } else if (src === 'sql' && canUseSql) {
      setImportSource('sql')
      setImportModalOpen(true)
    } else if (src === 'pdf') {
      setImportSource('pdf')
      setImportModalOpen(true)
    }
  }, [searchParams, canUseSql, canWriteSql])

  const entries = dossier?.entries || []

  const years = useMemo(() => {
    return Array.from(new Set(entries.map((r) => r.year).filter((y) => y && y !== '-'))).sort((a, b) =>
      String(a).localeCompare(String(b), 'fa', { numeric: true })
    )
  }, [entries])

  const yearsSpan = useMemo(() => {
    if (dossier?.yearsSpan) return dossier.yearsSpan
    if (years.length === 0) return '—'
    if (years.length === 1) return years[0]
    return `${years[0]} تا ${years[years.length - 1]}`
  }, [dossier?.yearsSpan, years])

  const groups = useMemo(
    () => buildGroups(entries, groupBy, yearFilter, groupSearch, sortBy),
    [entries, groupBy, yearFilter, groupSearch, sortBy]
  )

  const yearSummaries = useMemo(() => buildYearSummaries(entries), [entries])
  const penalties = useMemo(() => computePenalties(entries), [entries])
  const portfolioStats = useMemo(() => {
    let totalRows = 0
    let totalNetBalance = 0
    for (const item of savedDossiers) {
      totalRows += item.totalRowCount || 0
      totalNetBalance += item.netBalance || 0
    }
    return {
      count: savedDossiers.length,
      totalRows,
      totalNetBalance,
    }
  }, [savedDossiers])

  // Select all groups whenever grouping/year/dossier changes
  useEffect(() => {
    setSelectedGroupKeys(new Set(groups.map((g) => g.key)))
  }, [dossier?.id, groupBy, yearFilter, entries.length])

  const handleOpenDossier = async (id: string) => {
    setLoadingDetail(true)
    try {
      const detail = await taxDebtApi.getDossierById(id)
      setDossier(detail)
      setYearFilter('')
      setGroupSearch('')
      setActiveTab('groups')
      setDrawerOpen(false)
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در بارگذاری پرونده', 'err')
    } finally {
      setLoadingDetail(false)
    }
  }

  const handleOpenDirectoryRow = async (row: TaxDebtDirectoryRow) => {
    setLoadingRowKey(row.key)
    try {
      if (directoryMode === 'sql' && selectedSqlSourceId) {
        const detail = await taxDebtApi.loadTaxpayerLiveFromSql({
          sqlSourceId: selectedSqlSourceId,
          nationalId: row.nationalId,
          saveDossier: false,
        })
        setDossier(detail)
        setYearFilter('')
        setGroupSearch('')
        setActiveTab('groups')
      } else if (row.dossierId) {
        await handleOpenDossier(row.dossierId)
      }
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در دریافت جزئیات صورت وضعیت مؤدی', 'err')
    } finally {
      setLoadingRowKey(null)
    }
  }

  const handleImported = (detail: TaxStatementDossierDetail) => {
    setDossier(detail)
    setYearFilter('')
    setGroupSearch('')
    setActiveTab('groups')
    fetchDossiers(dossierSearch)
    showToast(`پرونده با ${toPersianDigits(detail.entries.length)} سند بارگذاری شد`)
  }

  const handleSaveIdentity = async (payload: UpdateTaxStatementIdentityPayload) => {
    if (!dossier) return
    // If saved in DB (not ephemeral zero-guid or saved flag), call API
    setIsSavingIdentity(true)
    try {
      const updated = await taxDebtApi.updateIdentity(dossier.id, payload)
      setDossier((prev) => (prev ? { ...prev, ...updated } : prev))
      fetchDossiers(dossierSearch)
      showToast('مشخصات پرونده با موفقیت ذخیره شد')
    } catch {
      // Fallback for unsaved session-only dossier
      setDossier((prev) =>
        prev
          ? {
              ...prev,
              taxpayerName: payload.taxpayerName,
              nationalId: payload.nationalId,
              taxSource: payload.taxSource,
            }
          : prev
      )
      showToast('مشخصات پرونده در نشست جاری به‌روزرسانی شد')
    } finally {
      setIsSavingIdentity(false)
    }
  }

  const handleRefreshSql = async () => {
    if (!dossier) return
    setIsRefreshingSql(true)
    try {
      const refreshed = await taxDebtApi.refreshFromSql(dossier.id)
      setDossier(refreshed)
      fetchDossiers(dossierSearch)
      showToast('اطلاعات پرونده از SQL Server همگام‌سازی شد')
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در همگام‌سازی SQL Server', 'err')
    } finally {
      setIsRefreshingSql(false)
    }
  }

  const handleDeleteDossier = async (id: string, name: string) => {
    try {
      await taxDebtApi.deleteDossier(id)
      setSavedDossiers((prev) => prev.filter((d) => d.id !== id))
      setSelectedDossierIds((prev) => {
        const next = new Set(prev)
        next.delete(id)
        return next
      })
      if (dossier?.id === id) setDossier(null)
      showToast(`پرونده «${name}» حذف شد`)
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در حذف پرونده', 'err')
    }
  }

  const toggleDossierSelection = (id: string) => {
    setSelectedDossierIds((prev) => {
      const next = new Set(prev)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  const handleBatchDeleteDossiers = async () => {
    const ids = Array.from(selectedDossierIds)
    if (ids.length === 0) return
    setIsDeletingBatch(true)
    try {
      const res = await taxDebtApi.deleteDossiersBatch(ids)
      const idSet = new Set(ids)
      setSavedDossiers((prev) => prev.filter((d) => !idSet.has(d.id)))
      if (dossier?.id && idSet.has(dossier.id)) {
        setDossier(null)
      }
      setSelectedDossierIds(new Set())
      showToast(res.message || `${toPersianDigits(res.deletedCount)} پرونده حذف شد`)
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در حذف گروهی پرونده‌ها', 'err')
    } finally {
      setIsDeletingBatch(false)
    }
  }

  const handleExport = async (scope: 'full' | 'penalty' | 'allrows') => {
    if (!dossier || entries.length === 0) {
      showToast('ابتدا داده‌های صورت وضعیت را بارگذاری کنید', 'err')
      return
    }
    const chosenKeys = Array.from(selectedGroupKeys)
    if (scope === 'full' && chosenKeys.length === 0) {
      showToast('هیچ گروهی برای خروجی انتخاب نشده است', 'err')
      return
    }

    setIsExporting(true)
    try {
      const safeCode = toEnglishDigits(dossier.nationalId || 'report').replace(/[^\w\d-]/g, '') || 'report'
      await taxDebtApi.exportExcel(
        {
          dossierId: undefined, // pass inline entries so unsaved/edited identity & session data always export reliably
          groupBy,
          yearFilter: yearFilter || null,
          search: groupSearch || null,
          sortBy,
          selectedGroupKeys: chosenKeys,
          exportScope: scope,
          identity: {
            taxpayerName: dossier.taxpayerName,
            nationalId: dossier.nationalId || null,
            economicCode: dossier.economicCode || null,
            taxSource: dossier.taxSource || null,
            taxOffice: dossier.taxOffice || null,
          },
          yearsSpan,
          entries,
        },
        `tax-statement-${safeCode}.xlsx`
      )
      showToast('فایل اکسل با موفقیت دانلود شد')
    } catch (err: any) {
      showToast(err.response?.data?.error || 'خطا در صدور فایل اکسل', 'err')
    } finally {
      setIsExporting(false)
    }
  }

  const openModal = (src: 'excel' | 'pdf' | 'sql' | 'sql-sync') => {
    setImportSource(src)
    setImportModalOpen(true)
  }

  return (
    <div className="min-h-screen bg-slate-100/70 pb-12">
      <style jsx global>{`
        @media print {
          @page {
            size: A4 landscape !important;
            margin: 6mm 8mm !important;
          }
          body {
            background: #fff !important;
          }
        }
      `}</style>

      {/* Official Print Letterhead */}
      <div className="hidden print:block border-b-2 border-slate-800 pb-3 mb-4 px-2">
        <div className="flex items-center justify-between">
          <div>
            <div className="text-sm font-black text-slate-900">
              {branding.organizationName || 'سازمان امور مالیاتی کشور - اداره کل امور مالیاتی استان خوزستان'}
            </div>
            <div className="text-xs font-bold text-slate-600 mt-1">{VIEW_META[activeTab].title}</div>
          </div>
          <div className="text-left text-xs text-slate-600">
            <div>تاریخ چاپ: {toPersianDigits(new Date().toLocaleDateString('fa-IR'))}</div>
            {dossier?.sourceTypeLabel && <div>منبع داده: {dossier.sourceTypeLabel}</div>}
          </div>
        </div>
      </div>

      {/* Top Sticky Workspace Header */}
      <header className="bg-white/90 backdrop-blur-md border-b border-slate-200 px-4 sm:px-8 py-4 sticky top-0 z-20 print:hidden">
        <div className="max-w-[1480px] mx-auto flex flex-wrap items-center justify-between gap-3">
          <div>
            <div className="text-[11.5px] font-semibold text-slate-500">{VIEW_META[activeTab].crumb}</div>
            <h1 className="text-base sm:text-lg font-black text-slate-900 mt-0.5">{VIEW_META[activeTab].title}</h1>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {entries.length > 0 && (
              <button
                type="button"
                onClick={() => setDossier(null)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-extrabold bg-slate-800 text-white hover:bg-slate-900 shadow-sm"
              >
                <ArrowRight className="w-4 h-4" />
                <span>بازگشت به فهرست مؤدیان</span>
              </button>
            )}

            {savedDossiers.length > 0 && (
              <div className="flex items-center gap-1.5 bg-slate-50 border border-slate-300 rounded-xl px-2.5 py-1.5">
                <span className="text-[11px] font-bold text-slate-500 hidden md:inline">مؤدی فعال:</span>
                <select
                  aria-label="تغییر سریع پرونده مؤدی"
                  value={dossier?.id && savedDossiers.some((d) => d.id === dossier.id) ? dossier.id : ''}
                  onChange={(e) => {
                    if (e.target.value) handleOpenDossier(e.target.value)
                  }}
                  className="bg-transparent text-xs font-extrabold text-slate-800 focus:outline-none max-w-[210px] truncate"
                >
                  <option value="" disabled>
                    انتخاب سریع مؤدی ({toPersianDigits(savedDossiers.length)})...
                  </option>
                  {savedDossiers.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.nationalId ? `${toPersianDigits(item.nationalId)} - ` : ''}
                      {item.taxpayerName}
                    </option>
                  ))}
                </select>
              </div>
            )}

            <button
              type="button"
              onClick={() => setDrawerOpen(true)}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50"
            >
              <FolderArchive className="w-4 h-4 text-slate-600" />
              <span>بایگانی پرونده‌ها ({toPersianDigits(savedDossiers.length)})</span>
            </button>

            <button
              type="button"
              onClick={() => openModal('excel')}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold bg-gradient-to-l from-cyan-600 to-blue-700 text-white shadow-sm hover:brightness-105"
            >
              <UploadCloud className="w-4 h-4" />
              <span>بارگذاری / دریافت جدید</span>
            </button>

            {canWriteSql && (
              <button
                type="button"
                onClick={() => openModal('sql-sync')}
                className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-bold bg-emerald-50 border border-emerald-300 text-emerald-800 hover:bg-emerald-100"
              >
                <RefreshCw className="w-4 h-4" />
                <span>بروزرسانی SQL از اکسل</span>
              </button>
            )}

            {entries.length > 0 && (
              <>
                <button
                  type="button"
                  onClick={() => window.print()}
                  className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50"
                >
                  <Printer className="w-4 h-4" />
                  <span>چاپ رسمی</span>
                </button>

                <button
                  type="button"
                  onClick={() => handleExport('full')}
                  disabled={isExporting}
                  className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl text-xs font-bold bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm hover:brightness-105 disabled:opacity-50"
                >
                  {isExporting ? <Loader2 className="w-4 h-4 animate-spin" /> : <Download className="w-4 h-4" />}
                  <span>خروجی اکسل کامل</span>
                </button>
              </>
            )}
          </div>
        </div>
      </header>

      <main className="max-w-[1480px] mx-auto px-4 sm:px-8 pt-5">
        {loadingDetail && (
          <div className="mb-4 p-4 rounded-2xl bg-white border border-slate-200 flex items-center justify-center gap-2 text-xs font-bold text-blue-700">
            <Loader2 className="w-4 h-4 animate-spin" />
            <span>در حال بارگذاری اطلاعات پرونده...</span>
          </div>
        )}

        {/* Dossier Identity Banner (only visible in detail view) */}
        {entries.length > 0 && (
          <TaxDebtDossierCard
            dossier={dossier}
            yearsSpan={yearsSpan}
            totalRows={entries.length}
            isSavingIdentity={isSavingIdentity}
            isRefreshingSql={isRefreshingSql}
            onSaveIdentity={handleSaveIdentity}
            onRefreshSql={handleRefreshSql}
          />
        )}

        {/* Directory-First View (replaces the 4 onboarding cards) */}
        {entries.length === 0 ? (
          savedDossiers.length === 0 && sqlSources.length === 0 && !loadingDossiers ? (
            <section className="bg-white border border-slate-200 rounded-2xl p-10 sm:p-14 text-center shadow-sm">
              <div className="w-14 h-14 mx-auto mb-4 rounded-2xl bg-sky-50 border border-sky-200 text-blue-700 flex items-center justify-center">
                <Database className="w-7 h-7" />
              </div>
              <h2 className="text-base font-black text-slate-900 mb-2">
                هنوز هیچ منبع داده‌ای متصل نشده است
              </h2>
              <p className="text-xs text-slate-500 max-w-md mx-auto leading-relaxed mb-6">
                برای مشاهده فهرست مؤدیان به تفکیک شناسه ملی و بررسی صورت وضعیت بدهی‌ها، ابتدا یک فایل اکسل/CSV/PDF بارگذاری کنید یا به SQL Server متصل شوید.
              </p>
              <button
                type="button"
                onClick={() => openModal('excel')}
                className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-extrabold bg-gradient-to-l from-cyan-600 to-blue-700 text-white shadow-sm hover:brightness-105"
              >
                <UploadCloud className="w-4 h-4" />
                <span>بارگذاری / اتصال به منبع داده</span>
              </button>
            </section>
          ) : (
            <TaxDebtDirectoryGrid
              mode={directoryMode}
              selectedSqlSourceId={selectedSqlSourceId}
              sqlSources={sqlSources}
              canUseSql={canUseSql}
              rows={directoryMode === 'sql' ? sqlDirectoryRows : localDirectoryRows}
              loading={directoryMode === 'sql' ? sqlDirectoryLoading : loadingDossiers}
              loadingRowKey={loadingRowKey}
              error={directoryMode === 'sql' ? sqlDirectoryError : null}
              sqlTotalTaxpayers={sqlTotalTaxpayers}
              sqlPageNumber={sqlPageNumber}
              sqlTotalPages={sqlTotalPages}
              sqlPageSize={sqlPageSize}
              sqlSearch={sqlSearch}
              onSwitchToLocal={() => {
                setDirectoryMode('local')
                setSqlDirectoryError(null)
              }}
              onSelectSqlSource={(sourceId) => {
                setSelectedSqlSourceId(sourceId)
                setDirectoryMode('sql')
                setSqlPageNumber(1)
              }}
              onRefresh={() => {
                if (directoryMode === 'sql' && selectedSqlSourceId) {
                  fetchSqlDirectory(selectedSqlSourceId, sqlPageNumber, sqlPageSize, sqlSearch)
                } else {
                  fetchDossiers(dossierSearch)
                  fetchSqlSources()
                }
              }}
              onOpenRow={handleOpenDirectoryRow}
              onSqlSearchChange={(q) => {
                setSqlSearch(q)
                setSqlPageNumber(1)
              }}
              onSqlPageChange={(p) => setSqlPageNumber(p)}
              onSqlPageSizeChange={(size) => {
                setSqlPageSize(size)
                setSqlPageNumber(1)
              }}
              onOpenImportModal={() => openModal('excel')}
            />
          )
        ) : (
          <>
            {/* Quick KPI Strip & Tab Navigation */}
            <div className="flex flex-wrap items-center justify-between gap-3 mb-4 print:hidden">
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={() => setActiveTab('groups')}
                  className={`inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-xs font-bold transition-all ${
                    activeTab === 'groups'
                      ? 'bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm'
                      : 'bg-white border border-slate-200 text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  <Layers className="w-4 h-4" />
                  <span>گزارش تجمیعی و گروه‌بندی</span>
                  <span
                    className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                      activeTab === 'groups' ? 'bg-white/20 text-white' : 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    {toPersianDigits(groups.length)}
                  </span>
                </button>

                <button
                  type="button"
                  onClick={() => setActiveTab('years')}
                  className={`inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-xs font-bold transition-all ${
                    activeTab === 'years'
                      ? 'bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm'
                      : 'bg-white border border-slate-200 text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  <Calendar className="w-4 h-4" />
                  <span>تفکیک عملکرد سنوات</span>
                  <span
                    className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                      activeTab === 'years' ? 'bg-white/20 text-white' : 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    {toPersianDigits(yearSummaries.length)}
                  </span>
                </button>

                <button
                  type="button"
                  onClick={() => setActiveTab('penalty')}
                  className={`inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-xs font-bold transition-all ${
                    activeTab === 'penalty'
                      ? 'bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm'
                      : 'bg-white border border-slate-200 text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  <Clock className="w-4 h-4" />
                  <span>محاسبه جریمه دیرکرد</span>
                  <span
                    className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                      activeTab === 'penalty' ? 'bg-white/20 text-white' : 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    {toPersianDigits(penalties.length)}
                  </span>
                </button>

                <button
                  type="button"
                  onClick={() => setActiveTab('allrows')}
                  className={`inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-xs font-bold transition-all ${
                    activeTab === 'allrows'
                      ? 'bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm'
                      : 'bg-white border border-slate-200 text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  <ListChecks className="w-4 h-4" />
                  <span>ریز کل تراکنش‌ها</span>
                  <span
                    className={`px-2 py-0.5 rounded-full text-[11px] font-extrabold ${
                      activeTab === 'allrows' ? 'bg-white/20 text-white' : 'bg-slate-100 text-slate-700'
                    }`}
                  >
                    {toPersianDigits(entries.length)}
                  </span>
                </button>
              </div>
            </div>

            {activeTab === 'groups' && (
              <TaxDebtGroupedTable
                groups={groups}
                years={years}
                groupBy={groupBy}
                onGroupByChange={setGroupBy}
                yearFilter={yearFilter}
                onYearFilterChange={setYearFilter}
                search={groupSearch}
                onSearchChange={setGroupSearch}
                sortBy={sortBy}
                onSortByChange={setSortBy}
                selectedKeys={selectedGroupKeys}
                onToggleSelect={(key) => {
                  setSelectedGroupKeys((prev) => {
                    const next = new Set(prev)
                    if (next.has(key)) next.delete(key)
                    else next.add(key)
                    return next
                  })
                }}
                onSelectAllVisible={() => setSelectedGroupKeys(new Set(groups.map((g) => g.key)))}
                onSelectNoneVisible={() => setSelectedGroupKeys(new Set())}
                onExportSelected={() => handleExport('full')}
                isExporting={isExporting}
              />
            )}

            {activeTab === 'years' && (
              <TaxDebtYearsGrid
                yearSummaries={yearSummaries}
                onSelectYear={(yr) => {
                  setYearFilter(yr)
                  setActiveTab('groups')
                }}
              />
            )}

            {activeTab === 'penalty' && (
              <TaxDebtPenaltyTable
                penalties={penalties}
                onExportPenalty={() => handleExport('penalty')}
                isExporting={isExporting}
              />
            )}

            {activeTab === 'allrows' && (
              <TaxDebtAllRowsTable
                entries={entries}
                years={years}
                onExportAll={() => handleExport('allrows')}
                isExporting={isExporting}
              />
            )}
          </>
        )}
      </main>

      {/* Saved Dossiers Drawer */}
      {drawerOpen && (
        <div
          className="fixed inset-0 z-50 flex justify-end bg-slate-950/50 backdrop-blur-xs print:hidden"
          onClick={(e) => {
            if (e.target === e.currentTarget) setDrawerOpen(false)
          }}
        >
          <div className="w-full max-w-md bg-white h-full shadow-2xl flex flex-col border-r border-slate-200">
            <div className="px-5 py-4 border-b border-slate-200 flex items-center justify-between bg-slate-50">
              <div>
                <h3 className="text-sm font-extrabold text-slate-900">بایگانی پرونده‌های صورت وضعیت</h3>
                <p className="text-[11px] text-slate-500">انتخاب، مشاهده یا حذف پرونده‌های ذخیره‌شده</p>
              </div>
              <button
                type="button"
                onClick={() => setDrawerOpen(false)}
                className="p-1.5 rounded-lg text-slate-500 hover:bg-slate-200"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div className="p-3 border-b border-slate-200 space-y-2.5">
              <div className="relative">
                <Search className="w-4 h-4 text-slate-400 absolute right-3 top-1/2 -translate-y-1/2" />
                <input
                  type="text"
                  value={dossierSearch}
                  onChange={(e) => {
                    setDossierSearch(e.target.value)
                    fetchDossiers(e.target.value)
                  }}
                  placeholder="جستجو با نام مؤدی یا شناسه ملی..."
                  className="w-full pr-9 pl-3 py-2 text-xs border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:outline-none focus:border-blue-500"
                />
              </div>

              {entries.length > 0 && (
              <button
                type="button"
                onClick={() => setDossier(null)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-extrabold bg-slate-800 text-white hover:bg-slate-900 shadow-sm"
              >
                <ArrowRight className="w-4 h-4" />
                <span>بازگشت به فهرست مؤدیان</span>
              </button>
            )}

            {savedDossiers.length > 0 && (
                <div className="rounded-xl bg-slate-50 border border-slate-200 p-2.5 text-[11px] flex flex-wrap items-center justify-between gap-2">
                  <div className="text-slate-600">
                    <span className="font-extrabold text-slate-900">{toPersianDigits(portfolioStats.count)}</span> پرونده ·{' '}
                    <span className="font-bold text-slate-800">{toPersianDigits(portfolioStats.totalRows)}</span> سند
                  </div>
                  <div className="font-bold text-slate-700">
                    تراز کل: <span dir="ltr">{fmtFaNum(portfolioStats.totalNetBalance)}</span> ریال
                  </div>
                </div>
              )}

              {canDelete && savedDossiers.length > 0 && (
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 text-[11px]">
                    <button
                      type="button"
                      onClick={() => setSelectedDossierIds(new Set(savedDossiers.map((d) => d.id)))}
                      className="text-blue-700 font-bold hover:underline"
                    >
                      انتخاب همه
                    </button>
                    <span className="text-slate-300">|</span>
                    <button
                      type="button"
                      onClick={() => setSelectedDossierIds(new Set())}
                      className="text-slate-500 font-semibold hover:underline"
                    >
                      پاک کردن انتخاب
                    </button>
                  </div>

                  {selectedDossierIds.size > 0 && (
                    <button
                      type="button"
                      onClick={handleBatchDeleteDossiers}
                      disabled={isDeletingBatch}
                      className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg bg-rose-600 text-white text-[11px] font-bold hover:bg-rose-700 disabled:opacity-50"
                    >
                      {isDeletingBatch ? <Loader2 className="w-3 h-3 animate-spin" /> : <Trash2 className="w-3 h-3" />}
                      <span>حذف انتخاب‌شده‌ها ({toPersianDigits(selectedDossierIds.size)})</span>
                    </button>
                  )}
                </div>
              )}
            </div>

            <div className="flex-1 overflow-y-auto divide-y divide-slate-100 p-2">
              {loadingDossiers ? (
                <div className="py-10 text-center text-xs text-slate-500 flex items-center justify-center gap-2">
                  <Loader2 className="w-4 h-4 animate-spin" />
                  <span>در حال بارگذاری...</span>
                </div>
              ) : savedDossiers.length === 0 ? (
                <div className="py-10 text-center text-xs text-slate-400">پرونده‌ای در بایگانی ثبت نشده است.</div>
              ) : (
                savedDossiers.map((item) => {
                  const isActive = dossier?.id === item.id
                  const isSelected = selectedDossierIds.has(item.id)
                  return (
                    <div
                      key={item.id}
                      onClick={() => handleOpenDossier(item.id)}
                      className={`p-3 rounded-xl cursor-pointer transition-colors mb-1 ${
                        isActive ? 'bg-blue-50 border border-blue-200' : 'hover:bg-slate-50 border border-transparent'
                      }`}
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="flex items-start gap-2.5 min-w-0">
                          {canDelete && (
                            <input
                              type="checkbox"
                              checked={isSelected}
                              onClick={(e) => e.stopPropagation()}
                              onChange={() => toggleDossierSelection(item.id)}
                              aria-label={`انتخاب ${item.taxpayerName}`}
                              className="mt-1 rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                            />
                          )}
                          <div className="min-w-0">
                            <div className="text-xs font-extrabold text-slate-900 truncate">{item.taxpayerName}</div>
                            <div className="flex flex-wrap items-center gap-2 mt-1 text-[11px] text-slate-500">
                              {item.nationalId && <span>شناسه: {toPersianDigits(item.nationalId)}</span>}
                              <span className="px-1.5 py-0.5 rounded bg-slate-100 text-slate-700 font-semibold">
                                {item.sourceTypeLabel}
                              </span>
                              <span>{toPersianDigits(item.totalRowCount)} سند</span>
                            </div>
                            <div className="text-[11px] font-bold text-slate-700 mt-1">
                              مانده خالص: <span dir="ltr">{fmtFaNum(item.netBalance)}</span> ریال
                            </div>
                          </div>
                        </div>

                        {canDelete && (
                          <button
                            type="button"
                            onClick={(e) => {
                              e.stopPropagation()
                              handleDeleteDossier(item.id, item.taxpayerName)
                            }}
                            title="حذف پرونده"
                            className="p-1.5 rounded-lg text-rose-500 hover:bg-rose-50 hover:text-rose-700"
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                          </button>
                        )}
                      </div>
                    </div>
                  )
                })
              )}
            </div>
          </div>
        </div>
      )}

      {/* Import Modal */}
      <TaxDebtImportModal
        isOpen={importModalOpen}
        initialSource={importSource}
        onClose={() => setImportModalOpen(false)}
        onImported={handleImported}
        onBatchCompleted={() => {
          fetchDossiers(dossierSearch)
          fetchSqlSources()
          setDirectoryMode('local')
        }}
        onSqlSourceSelected={(sourceId) => {
          fetchSqlSources()
          setSelectedSqlSourceId(sourceId)
          setDirectoryMode('sql')
          setSqlPageNumber(1)
        }}
      />

      {/* Toast */}
      {toastMsg && (
        <div
          className={`fixed bottom-6 left-1/2 -translate-x-1/2 z-50 px-5 py-3 rounded-xl shadow-xl flex items-center gap-2 text-xs font-bold text-white print:hidden ${
            toastMsg.type === 'err' ? 'bg-amber-700' : 'bg-slate-900'
          }`}
        >
          {toastMsg.type === 'err' ? (
            <AlertCircle className="w-4 h-4" />
          ) : (
            <CheckCircle2 className="w-4 h-4 text-emerald-400" />
          )}
          <span>{toastMsg.text}</span>
        </div>
      )}
    </div>
  )
}

export default function TaxDebtPage() {
  return (
    <ProtectedRoute requiredModule="module_tax_debt">
      <Suspense fallback={<div className="p-8 text-center text-xs text-slate-500">در حال بارگذاری میزکار...</div>}>
        <TaxDebtWorkspaceContent />
      </Suspense>
    </ProtectedRoute>
  )
}
