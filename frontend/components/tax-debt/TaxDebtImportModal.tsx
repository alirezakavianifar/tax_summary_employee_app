'use client'

import React, { useEffect, useMemo, useState } from 'react'
import {
  X,
  FileSpreadsheet,
  FileText,
  Database,
  UploadCloud,
  Loader2,
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  Search,
  Table,
  ArrowRight,
  Code2,
  Users,
  RefreshCw,
  BookmarkPlus,
  Trash2,
  ShieldAlert,
} from 'lucide-react'
import { useAuth } from '@/contexts/AuthContext'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { taxDebtApi } from '@/lib/api/taxDebt'
import { fmtFaNum } from '@/lib/taxDebtEngine'
import { toPersianDigits } from '@/lib/jalali'
import type { ExternalSqlConnection, SqlDatabaseObject } from '@/types/sqlServerReport'
import type {
  BatchImportResult,
  DuplicateStrategy,
  ExecuteSqlSyncFromExcelResult,
  SqlStatementInspectionResponse,
  SqlSyncFromExcelPreview,
  SqlTaxStatementDirectoryResult,
  TaxSqlStatementSource,
  TaxStatementDossierDetail,
} from '@/types/taxDebt'

interface TaxDebtImportModalProps {
  isOpen: boolean
  initialSource?: 'excel' | 'pdf' | 'sql' | 'sql-sync'
  onClose: () => void
  onImported: (dossier: TaxStatementDossierDetail) => void
  onBatchCompleted?: () => void
  onSqlSourceSelected?: (sourceId: string) => void
}

const CANONICAL_MAPPING_FIELDS: Array<{
  key: string
  label: string
  hint: string
}> = [
  { key: 'nationalId', label: 'شناسه / شماره ملی', hint: 'الزامی برای دایرکتوری و بروزرسانی SQL' },
  { key: 'taxpayerName', label: 'نام مؤدی / شرکت', hint: 'اختیاری - برای نمایش در دایرکتوری' },
  { key: 'taxSource', label: 'منبع مالیاتی', hint: 'اختیاری - مثلاً مالیات بر درآمد' },
  { key: 'debtType', label: 'نوع بدهی', hint: 'مالیات، عوارض، جریمه...' },
  { key: 'txnType', label: 'نوع تراکنش / منشاء', hint: 'ارزیابی، انتقال بانکی، تعدیلات...' },
  { key: 'year', label: 'سال مالیاتی', hint: '۱۳۹۸، ۱۴۰۲...' },
  { key: 'period', label: 'دوره زمانی', hint: '۱، ۲...' },
  { key: 'amount', label: 'مبلغ (یک‌ستونه)', hint: 'الزامی در صورت نبود بدهکار/بستانکار' },
  { key: 'dir', label: 'شاخص بدهکاری/بستانکاری', hint: 'بدهکاری / بستانکاری' },
  { key: 'debit', label: 'مبلغ بدهکار (دوستونه)', hint: 'جایگزین ستون مبلغ' },
  { key: 'credit', label: 'مبلغ بستانکار (دوستونه)', hint: 'جایگزین ستون مبلغ' },
  { key: 'valueDate', label: 'تاریخ ارزش / تاریخ', hint: 'برای محاسبه جریمه دیرکرد' },
  { key: 'applyDate', label: 'تاریخ اعمال', hint: 'تاریخ اعمال سند' },
  { key: 'settleMark', label: 'نشان تسویه', hint: 'بلی / خیر / چک' },
  { key: 'settleDate', label: 'تاریخ تسویه', hint: 'تاریخ تسویه پرداخت' },
  { key: 'desc', label: 'شرح پرداخت / مرجع', hint: 'توضیحات سند' },
  { key: 'entity', label: 'موجودیت / شعبه', hint: 'اظهارنامه یا نام شعبه' },
  { key: 'txnId', label: 'شناسه تراکنش', hint: 'شماره ردیف یا شناسه' },
]

export function TaxDebtImportModal({
  isOpen,
  initialSource = 'excel',
  onClose,
  onImported,
  onBatchCompleted,
  onSqlSourceSelected,
}: TaxDebtImportModalProps) {
  const { user } = useAuth()
  const { isActionVisible } = useMenuSettings()
  const isAdmin = user?.role === 'Admin'
  const canUseSql = isActionVisible('action_tax_debt_import_sql', 'module_tax_debt')
  const canWriteSql = isActionVisible('action_tax_debt_sql_write', 'module_tax_debt')

  const [activeTab, setActiveTab] = useState<'excel' | 'pdf' | 'sql' | 'sql-sync'>('excel')
  const [saveDossier, setSaveDossier] = useState(true)
  const [splitByTaxpayer, setSplitByTaxpayer] = useState(true)
  const [duplicateStrategy, setDuplicateStrategy] = useState<DuplicateStrategy>('ReplaceByNationalId')
  const [queuedFiles, setQueuedFiles] = useState<File[]>([])
  const [batchResult, setBatchResult] = useState<BatchImportResult | null>(null)

  const [isDragging, setIsDragging] = useState(false)
  const [isProcessing, setIsProcessing] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [statusMessage, setStatusMessage] = useState<string | null>(null)

  // Saved SQL sources & directory
  const [sqlSources, setSqlSources] = useState<TaxSqlStatementSource[]>([])
  const [selectedSqlSourceId, setSelectedSqlSourceId] = useState('')
  const [newSourceTitle, setNewSourceTitle] = useState('')
  const [savingSource, setSavingSource] = useState(false)

  // SQL Server config states
  const [sqlStep, setSqlStep] = useState<'select' | 'map' | 'directory'>('select')
  const [connections, setConnections] = useState<ExternalSqlConnection[]>([])
  const [loadingConns, setLoadingConns] = useState(false)
  const [selectedConnId, setSelectedConnId] = useState('')
  const [queryMode, setQueryMode] = useState<'TableOrView' | 'CustomSelect'>('TableOrView')
  const [dbObjects, setDbObjects] = useState<SqlDatabaseObject[]>([])
  const [loadingObjs, setLoadingObjs] = useState(false)
  const [objSearch, setObjSearch] = useState('')
  const [selectedObj, setSelectedObj] = useState<SqlDatabaseObject | null>(null)
  const [customSqlQuery, setCustomSqlQuery] = useState('')
  const [isInspecting, setIsInspecting] = useState(false)
  const [inspection, setInspection] = useState<SqlStatementInspectionResponse | null>(null)
  const [columnMapping, setColumnMapping] = useState<Record<string, string>>({})
  const [filterColumn, setFilterColumn] = useState('')
  const [filterValue, setFilterValue] = useState('')
  const [maxRows, setMaxRows] = useState(0) // 0 = fetch all rows (no truncation)

  // SQL Live Directory states
  const [directoryResult, setDirectoryResult] = useState<SqlTaxStatementDirectoryResult | null>(null)
  const [directorySearch, setDirectorySearch] = useState('')
  const [directoryPage, setDirectoryPage] = useState(1)
  const [loadingDirectory, setLoadingDirectory] = useState(false)
  const [selectedDirectoryNids, setSelectedDirectoryNids] = useState<Set<string>>(new Set())

  // Excel -> SQL Sync states
  const [syncSqlSourceId, setSyncSqlSourceId] = useState('')
  const [syncScopeMode, setSyncScopeMode] = useState<'NationalIdOnly' | 'NationalIdAndTaxSource'>('NationalIdOnly')
  const [syncExcelFile, setSyncExcelFile] = useState<File | null>(null)
  const [syncPreview, setSyncPreview] = useState<SqlSyncFromExcelPreview | null>(null)
  const [confirmedSyncNids, setConfirmedSyncNids] = useState<Set<string>>(new Set())
  const [alsoUpdateLocal, setAlsoUpdateLocal] = useState(true)
  const [syncExecutionResult, setSyncExecutionResult] = useState<ExecuteSqlSyncFromExcelResult | null>(null)

  useEffect(() => {
    if (!isOpen) return
    let targetTab = initialSource
    if (targetTab === 'sql' && !canUseSql) targetTab = 'excel'
    if (targetTab === 'sql-sync' && !canWriteSql) targetTab = 'excel'
    setActiveTab(targetTab)
    setError(null)
    setStatusMessage(null)
    setQueuedFiles([])
    setBatchResult(null)
    setSqlStep('select')
    setInspection(null)
    setDirectoryResult(null)
    setSelectedDirectoryNids(new Set())
    setSyncPreview(null)
    setSyncExecutionResult(null)
    setSyncExcelFile(null)
  }, [isOpen, initialSource, canUseSql, canWriteSql])

  const loadSqlSources = async () => {
    try {
      const list = await taxDebtApi.getSqlSources()
      setSqlSources(list)
      if (list.length > 0 && !syncSqlSourceId) {
        const tableSource = list.find((s) => s.queryMode === 'TableOrView')
        if (tableSource) setSyncSqlSourceId(tableSource.id)
      }
    } catch {
      // Non-fatal
    }
  }

  useEffect(() => {
    if (!isOpen || (activeTab !== 'sql' && activeTab !== 'sql-sync')) return
    loadSqlSources()
    if (activeTab !== 'sql' || !canUseSql) return

    let mounted = true
    const load = async () => {
      setLoadingConns(true)
      setError(null)
      try {
        const list = await taxDebtApi.getSqlConnections()
        if (!mounted) return
        setConnections(list)
        if (list.length > 0 && !list.some((c) => c.id === selectedConnId)) {
          setSelectedConnId(list[0].id)
          loadObjects(list[0].id)
        }
      } catch (err: any) {
        if (mounted) setError(err.response?.data?.error || 'خطا در دریافت فهرست اتصالات SQL Server')
      } finally {
        if (mounted) setLoadingConns(false)
      }
    }
    load()
    return () => {
      mounted = false
    }
  }, [isOpen, activeTab, canUseSql])

  const loadObjects = async (connId: string) => {
    if (!connId) {
      setDbObjects([])
      return
    }
    setLoadingObjs(true)
    setError(null)
    setSelectedObj(null)
    try {
      const objs = await taxDebtApi.listSqlObjects(connId)
      setDbObjects(objs)
    } catch (err: any) {
      setDbObjects([])
      setError(err.response?.data?.error || 'خطا در دریافت جداول و نماهای SQL Server')
    } finally {
      setLoadingObjs(false)
    }
  }

  const filteredObjects = useMemo(() => {
    const q = objSearch.trim().toLowerCase()
    if (!q) return dbObjects
    return dbObjects.filter(
      (o) => o.objectName.toLowerCase().includes(q) || o.schemaName.toLowerCase().includes(q)
    )
  }, [dbObjects, objSearch])

  const enqueueFiles = (files: FileList | File[]) => {
    const allowedExt = activeTab === 'excel' ? ['.xlsx', '.csv'] : ['.pdf']
    const valid: File[] = []
    for (const f of Array.from(files)) {
      const lower = f.name.toLowerCase()
      if (allowedExt.some((ext) => lower.endsWith(ext))) {
        valid.push(f)
      }
    }
    if (valid.length === 0) {
      setError(
        activeTab === 'excel'
          ? 'فقط فایل‌های اکسل (.xlsx) و CSV (.csv) پشتیبانی می‌شوند.'
          : 'فقط فایل‌های PDF صورت حساب مؤدی (.pdf) پشتیبانی می‌شوند.'
      )
      return
    }
    setError(null)
    setBatchResult(null)
    setQueuedFiles((prev) => {
      const seen = new Set(prev.map((x) => `${x.name}:${x.size}`))
      return [...prev, ...valid.filter((f) => !seen.has(`${f.name}:${f.size}`))]
    })
  }

  const handleBatchUpload = async () => {
    if (queuedFiles.length === 0) return
    setIsProcessing(true)
    setError(null)
    setStatusMessage(`در حال پردازش ${toPersianDigits(queuedFiles.length)} فایل...`)

    try {
      const res = await taxDebtApi.importMultipleFiles(queuedFiles, {
        saveDossier,
        splitByTaxpayer,
        duplicateStrategy,
      })
      setBatchResult(res)
      setStatusMessage(
        `پردازش تکمیل شد: ${toPersianDigits(res.dossiersCreated)} پرونده جدید، ${toPersianDigits(
          res.dossiersUpdated
        )} به‌روزرسانی، ${toPersianDigits(res.failedCount)} خطا.`
      )
      onBatchCompleted?.()
      if (res.primaryDossier && res.totalItemsProcessed === 1 && res.failedCount === 0) {
        setTimeout(() => {
          onImported(res.primaryDossier!)
          onClose()
        }, 350)
      }
    } catch (err: any) {
      setStatusMessage(null)
      setError(err.response?.data?.error || err.message || 'خطا در پردازش فایل‌ها')
    } finally {
      setIsProcessing(false)
    }
  }

  const handleInspectSql = async () => {
    if (!selectedConnId) {
      setError('لطفاً یک اتصال SQL Server انتخاب نمایید.')
      return
    }
    if (queryMode === 'TableOrView' && !selectedObj) {
      setError('لطفاً یک جدول یا نما (View) انتخاب نمایید.')
      return
    }
    if (queryMode === 'CustomSelect' && !customSqlQuery.trim()) {
      setError('لطفاً متن کوئری SELECT را وارد نمایید.')
      return
    }

    setIsInspecting(true)
    setError(null)
    try {
      const res = await taxDebtApi.inspectSqlSource({
        connectionId: selectedConnId,
        queryMode,
        schemaName: selectedObj?.schemaName || 'dbo',
        objectName: selectedObj?.objectName || '',
        customSqlQuery: queryMode === 'CustomSelect' ? customSqlQuery : null,
      })
      setInspection(res)
      setColumnMapping(res.suggestedMapping || {})
      setNewSourceTitle(
        res.queryMode === 'CustomSelect'
          ? `کوئری ${res.connectionName}`
          : `${res.connectionName} - ${res.objectName}`
      )
      setSelectedSqlSourceId('')
      setSqlStep('map')
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در بررسی ساختار جدول SQL Server')
    } finally {
      setIsInspecting(false)
    }
  }

  const handleSaveSqlSource = async () => {
    if (!inspection) return
    if (!columnMapping.nationalId) {
      setError('برای ذخیره منبع SQL، نگاشت ستون «شناسه / شماره ملی» الزامی است.')
      return
    }
    setSavingSource(true)
    setError(null)
    try {
      const saved = await taxDebtApi.saveSqlSource({
        title: newSourceTitle.trim() || `${inspection.connectionName} - ${inspection.objectName}`,
        connectionId: inspection.connectionId,
        queryMode: inspection.queryMode,
        schemaName: inspection.schemaName,
        objectName: inspection.objectName,
        customSqlQuery: queryMode === 'CustomSelect' ? customSqlQuery : null,
        columnMapping,
      })
      setSqlSources((prev) => [saved, ...prev])
      setSelectedSqlSourceId(saved.id)
      onSqlSourceSelected?.(saved.id)
      if (saved.queryMode === 'TableOrView') setSyncSqlSourceId(saved.id)
      setStatusMessage(`منبع SQL «${saved.title}» ذخیره شد.`)
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در ذخیره منبع SQL')
    } finally {
      setSavingSource(false)
    }
  }

  const handleLoadDirectory = async (sourceId?: string, page = 1, search = directorySearch) => {
    const useSourceId = sourceId ?? (selectedSqlSourceId || null)
    if (!useSourceId && !inspection) {
      setError('ابتدا منبع SQL را انتخاب یا بررسی نمایید.')
      return
    }
    if (!useSourceId && !columnMapping.nationalId) {
      setError('برای نمایش دایرکتوری مؤدیان، ستون «شناسه / شماره ملی» را نگاشت کنید.')
      return
    }

    setLoadingDirectory(true)
    setError(null)
    try {
      const res = await taxDebtApi.querySqlDirectory({
        sqlSourceId: useSourceId,
        connectionId: useSourceId ? null : inspection?.connectionId,
        queryMode: useSourceId ? undefined : inspection?.queryMode,
        schemaName: useSourceId ? undefined : inspection?.schemaName,
        objectName: useSourceId ? undefined : inspection?.objectName,
        customSqlQuery: useSourceId ? null : queryMode === 'CustomSelect' ? customSqlQuery : null,
        columnMapping: useSourceId ? null : columnMapping,
        search: search.trim() || undefined,
        pageNumber: page,
        pageSize: 20,
      })
      setDirectoryResult(res)
      setDirectoryPage(res.pageNumber)
      setSqlStep('directory')
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در دریافت دایرکتوری مؤدیان از SQL Server')
    } finally {
      setLoadingDirectory(false)
    }
  }

  const handleLiveOpenTaxpayer = async (nid: string, name?: string, taxSource?: string | null) => {
    setIsProcessing(true)
    setError(null)
    try {
      const useSourceId = selectedSqlSourceId || null
      const dossier = await taxDebtApi.loadTaxpayerLiveFromSql({
        sqlSourceId: useSourceId,
        connectionId: useSourceId ? null : inspection?.connectionId,
        queryMode: useSourceId ? undefined : inspection?.queryMode,
        schemaName: useSourceId ? undefined : inspection?.schemaName,
        objectName: useSourceId ? undefined : inspection?.objectName,
        customSqlQuery: useSourceId ? null : queryMode === 'CustomSelect' ? customSqlQuery : null,
        columnMapping: useSourceId ? null : columnMapping,
        nationalId: nid,
        taxpayerName: name,
        taxSource,
        saveDossier,
        duplicateStrategy,
      })
      if (saveDossier) onBatchCompleted?.()
      onImported(dossier)
      onClose()
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در بارگذاری زنده مؤدی از SQL Server')
    } finally {
      setIsProcessing(false)
    }
  }

  const handleImportSqlBatch = async (onlySelectedNids?: string[]) => {
    const activeSource = selectedSqlSourceId ? sqlSources.find((s) => s.id === selectedSqlSourceId) : null
    const connId = activeSource?.connectionId || inspection?.connectionId
    const qMode = activeSource?.queryMode || inspection?.queryMode || queryMode
    const sName = activeSource?.schemaName || inspection?.schemaName || 'dbo'
    const oName = activeSource?.objectName || inspection?.objectName || ''
    const cQuery = activeSource ? activeSource.customSqlQuery : queryMode === 'CustomSelect' ? customSqlQuery : null
    const map = activeSource?.columnMapping || columnMapping

    if (!connId) return
    const hasAmount = Boolean(map.amount)
    const hasDebitOrCredit = Boolean(map.debit || map.credit)
    if (!hasAmount && !hasDebitOrCredit) {
      setError('حداقل ستون «مبلغ» یا «بدهکار / بستانکار» باید نگاشت شود.')
      return
    }

    setIsProcessing(true)
    setError(null)
    try {
      const cleanMapping: Record<string, string> = {}
      for (const [k, v] of Object.entries(map)) {
        if (v) cleanMapping[k] = v
      }

      const res = await taxDebtApi.importFromSqlBatch({
        connectionId: connId,
        queryMode: qMode,
        schemaName: sName,
        objectName: oName,
        customSqlQuery: cQuery,
        columnMapping: cleanMapping,
        filterColumn: onlySelectedNids?.length ? null : filterColumn || null,
        filterValue: onlySelectedNids?.length ? null : filterValue.trim() || null,
        maxRows,
        saveDossier,
        splitByTaxpayer,
        duplicateStrategy,
        selectedNationalIds: onlySelectedNids?.length ? onlySelectedNids : null,
      })

      setBatchResult(res)
      const fetchedInfo =
        typeof res.totalRowsFetched === 'number'
          ? ` | مجموع ردیف‌های دریافتی: ${toPersianDigits(res.totalRowsFetched.toLocaleString('fa-IR'))}`
          : ''
      setStatusMessage(
        `دریافت از SQL Server تکمیل شد: ${toPersianDigits(res.dossiersCreated)} پرونده جدید و ${toPersianDigits(
          res.dossiersUpdated
        )} پرونده بروزرسانی شد.${fetchedInfo}`
      )
      onBatchCompleted?.()
      if (res.primaryDossier && res.totalItemsProcessed === 1 && res.failedCount === 0) {
        setTimeout(() => {
          onImported(res.primaryDossier!)
          onClose()
        }, 350)
      }
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در دریافت گروهی از SQL Server')
    } finally {
      setIsProcessing(false)
    }
  }

  const handlePreviewSqlSync = async () => {
    if (!syncSqlSourceId || !syncExcelFile) {
      setError('لطفاً منبع جدول SQL Server و فایل اکسل را انتخاب کنید.')
      return
    }
    setIsProcessing(true)
    setError(null)
    setSyncExecutionResult(null)
    try {
      const prev = await taxDebtApi.previewSqlSyncFromExcel(syncSqlSourceId, syncExcelFile, syncScopeMode)
      setSyncPreview(prev)
      setConfirmedSyncNids(new Set(prev.items.map((i) => i.nationalId)))
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در بررسی و تطبیق فایل اکسل با جدول SQL Server')
    } finally {
      setIsProcessing(false)
    }
  }

  const handleExecuteSqlSync = async () => {
    if (!syncPreview || confirmedSyncNids.size === 0) return
    setIsProcessing(true)
    setError(null)
    try {
      const res = await taxDebtApi.executeSqlSyncFromExcel({
        sqlSourceId: syncPreview.sqlSourceId,
        scopeMode: syncPreview.scopeMode,
        confirmedNationalIds: Array.from(confirmedSyncNids),
        entries: syncPreview.parsedEntries,
        alsoUpdateLocalDossiers: alsoUpdateLocal,
      })
      setSyncExecutionResult(res)
      onBatchCompleted?.()
    } catch (err: any) {
      setError(err.response?.data?.error || 'خطا در اعمال بروزرسانی به جدول SQL Server')
    } finally {
      setIsProcessing(false)
    }
  }

  if (!isOpen) return null

  const tableSqlSources = sqlSources.filter((s) => s.queryMode === 'TableOrView')

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-950/60 backdrop-blur-sm"
      onClick={(e) => {
        if (e.target === e.currentTarget && !isProcessing) onClose()
      }}
    >
      <div className="bg-white rounded-2xl shadow-2xl border border-slate-200 w-full max-w-4xl max-h-[92vh] flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-slate-200 flex items-center justify-between bg-slate-50">
          <div>
            <h3 className="text-base font-extrabold text-slate-900">
              دریافت، تفکیک چندمؤدی و همگام‌سازی صورت وضعیت مالیاتی
            </h3>
            <p className="text-xs text-slate-500 mt-0.5">
              بارگذاری هم‌زمان چند فایل اکسل/PDF، دایرکتوری زنده SQL Server و بروزرسانی انتخابی جدول SQL از اکسل
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={isProcessing}
            className="p-1.5 rounded-lg text-slate-500 hover:bg-slate-200 hover:text-slate-800"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Source Tabs */}
        <div className="px-6 pt-3 bg-slate-50 border-b border-slate-200 flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => {
              setActiveTab('excel')
              setError(null)
              setBatchResult(null)
              setStatusMessage(null)
            }}
            className={`inline-flex items-center gap-2 px-4 py-2.5 text-xs font-bold rounded-t-xl border-b-2 transition-colors ${
              activeTab === 'excel'
                ? 'border-blue-600 bg-white text-blue-700'
                : 'border-transparent text-slate-600 hover:text-slate-900'
            }`}
          >
            <FileSpreadsheet className="w-4 h-4" />
            <span>فایل‌های اکسل / CSV</span>
          </button>

          <button
            type="button"
            onClick={() => {
              setActiveTab('pdf')
              setError(null)
              setBatchResult(null)
              setStatusMessage(null)
            }}
            className={`inline-flex items-center gap-2 px-4 py-2.5 text-xs font-bold rounded-t-xl border-b-2 transition-colors ${
              activeTab === 'pdf'
                ? 'border-rose-600 bg-white text-rose-700'
                : 'border-transparent text-slate-600 hover:text-slate-900'
            }`}
          >
            <FileText className="w-4 h-4" />
            <span>فایل‌های PDF صورت حساب مؤدی</span>
          </button>

          {canUseSql && (
            <button
              type="button"
              onClick={() => {
                setActiveTab('sql')
                setError(null)
                setBatchResult(null)
                setStatusMessage(null)
              }}
              className={`inline-flex items-center gap-2 px-4 py-2.5 text-xs font-bold rounded-t-xl border-b-2 transition-colors ${
                activeTab === 'sql'
                  ? 'border-cyan-600 bg-white text-cyan-700'
                  : 'border-transparent text-slate-600 hover:text-slate-900'
              }`}
            >
              <Database className="w-4 h-4" />
              <span>دایرکتوری و دریافت از SQL Server</span>
            </button>
          )}

          {canWriteSql && (
            <button
              type="button"
              onClick={() => {
                setActiveTab('sql-sync')
                setError(null)
                setStatusMessage(null)
              }}
              className={`inline-flex items-center gap-2 px-4 py-2.5 text-xs font-bold rounded-t-xl border-b-2 transition-colors ${
                activeTab === 'sql-sync'
                  ? 'border-amber-600 bg-white text-amber-800'
                  : 'border-transparent text-slate-600 hover:text-slate-900'
              }`}
            >
              <RefreshCw className="w-4 h-4" />
              <span>بروزرسانی جدول SQL از اکسل</span>
            </button>
          )}
        </div>

        {/* Body */}
        <div className="p-6 overflow-y-auto space-y-4 flex-1">
          {error && (
            <div className="flex items-start gap-2.5 p-3.5 rounded-xl bg-red-50 border border-red-200 text-red-800 text-xs font-semibold">
              <AlertCircle className="w-4 h-4 mt-0.5 flex-shrink-0" />
              <span>{error}</span>
            </div>
          )}

          {statusMessage && !error && (
            <div className="flex items-center gap-2.5 p-3.5 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-xs font-semibold">
              {isProcessing ? (
                <Loader2 className="w-4 h-4 animate-spin flex-shrink-0" />
              ) : (
                <CheckCircle2 className="w-4 h-4 flex-shrink-0" />
              )}
              <span>{statusMessage}</span>
            </div>
          )}

          {/* TAB 1 & 2: MULTI-FILE EXCEL/CSV OR PDF */}
          {(activeTab === 'excel' || activeTab === 'pdf') && (
            <div className="space-y-4">
              <label
                onDragEnter={(e) => {
                  e.preventDefault()
                  setIsDragging(true)
                }}
                onDragOver={(e) => {
                  e.preventDefault()
                  setIsDragging(true)
                }}
                onDragLeave={(e) => {
                  e.preventDefault()
                  setIsDragging(false)
                }}
                onDrop={(e) => {
                  e.preventDefault()
                  setIsDragging(false)
                  if (e.dataTransfer.files?.length) enqueueFiles(e.dataTransfer.files)
                }}
                className={`block border-2 border-dashed rounded-2xl p-8 text-center cursor-pointer transition-all ${
                  isDragging
                    ? 'border-blue-500 bg-blue-50'
                    : 'border-slate-300 bg-slate-50 hover:border-blue-400 hover:bg-blue-50/40'
                }`}
              >
                <div className="w-12 h-12 mx-auto mb-3 rounded-2xl bg-white border border-slate-200 shadow-xs flex items-center justify-center text-blue-600">
                  <UploadCloud className="w-6 h-6" />
                </div>
                <div className="font-extrabold text-sm text-slate-900 mb-1">
                  {activeTab === 'excel'
                    ? 'یک یا چند فایل اکسل / CSV را اینجا رها کنید یا انتخاب کنید'
                    : 'یک یا چند فایل PDF «صورت حساب مؤدی» را اینجا رها کنید یا انتخاب کنید'}
                </div>
                <div className="text-xs text-slate-500">
                  {activeTab === 'excel'
                    ? 'پشتیبانی از بارگذاری دسته‌ای چندین مؤدی (.xlsx، .csv)، تفکیک خودکار بر اساس شناسه ملی و خروجی سنیم (مبلغ قابل پرداخت، ستون‌های «نگاشت ...» و تبدیل تاریخ میلادی به شمسی)'
                    : 'پشتیبانی از چندین فایل PDF مجزا یا فایل PDF چندمؤدی سامانه tax.gov.ir'}
                </div>
                <input
                  type="file"
                  multiple
                  accept={activeTab === 'excel' ? '.xlsx,.csv' : '.pdf'}
                  disabled={isProcessing}
                  onChange={(e) => {
                    if (e.target.files?.length) enqueueFiles(e.target.files)
                    e.target.value = ''
                  }}
                  className="hidden"
                />
              </label>

              {/* Options */}
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 p-3.5 rounded-xl bg-slate-50 border border-slate-200 text-xs">
                <label className="flex items-center gap-2 font-semibold text-slate-700 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={saveDossier}
                    onChange={(e) => setSaveDossier(e.target.checked)}
                    className="w-4 h-4 accent-blue-700 rounded"
                  />
                  <span>ذخیره در بایگانی پرونده‌ها</span>
                </label>

                <label className="flex items-center gap-2 font-semibold text-slate-700 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={splitByTaxpayer}
                    onChange={(e) => setSplitByTaxpayer(e.target.checked)}
                    className="w-4 h-4 accent-blue-700 rounded"
                  />
                  <span>تفکیک خودکار چند مؤدی در یک فایل</span>
                </label>

                <div>
                  <select
                    value={duplicateStrategy}
                    onChange={(e) => setDuplicateStrategy(e.target.value as DuplicateStrategy)}
                    className="w-full px-2.5 py-1.5 text-xs font-semibold border border-slate-300 rounded-lg bg-white"
                  >
                    <option value="ReplaceByNationalId">شناسه ملی تکراری: جایگزینی پرونده قبلی</option>
                    <option value="AppendByNationalId">شناسه ملی تکراری: افزودن به پرونده قبلی</option>
                    <option value="CreateNew">شناسه ملی تکراری: ایجاد پرونده جدید</option>
                  </select>
                </div>
              </div>

              {/* Queued Files */}
              {queuedFiles.length > 0 && (
                <div className="border border-slate-200 rounded-xl overflow-hidden">
                  <div className="px-4 py-2 bg-slate-50 border-b border-slate-200 flex items-center justify-between text-xs font-bold text-slate-700">
                    <span>فایل‌های آماده پردازش ({toPersianDigits(queuedFiles.length)})</span>
                    <button
                      type="button"
                      onClick={() => setQueuedFiles([])}
                      className="text-rose-600 hover:underline text-[11px]"
                    >
                      پاک‌سازی صف
                    </button>
                  </div>
                  <div className="max-h-40 overflow-y-auto divide-y divide-slate-100">
                    {queuedFiles.map((f, idx) => (
                      <div key={`${f.name}-${idx}`} className="px-4 py-2 flex items-center justify-between text-xs">
                        <span className="font-semibold text-slate-800 truncate">{f.name}</span>
                        <div className="flex items-center gap-3 flex-shrink-0">
                          <span className="text-[11px] text-slate-400">
                            {toPersianDigits(Math.max(1, Math.round(f.size / 1024)))} KB
                          </span>
                          <button
                            type="button"
                            onClick={() => setQueuedFiles((prev) => prev.filter((_, i) => i !== idx))}
                            className="text-rose-500 hover:text-rose-700"
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                          </button>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              <div className="flex justify-end">
                <button
                  type="button"
                  onClick={handleBatchUpload}
                  disabled={isProcessing || queuedFiles.length === 0}
                  className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-bold bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm hover:brightness-105 disabled:opacity-50"
                >
                  {isProcessing && <Loader2 className="w-4 h-4 animate-spin" />}
                  <span>پردازش و بارگذاری ({toPersianDigits(queuedFiles.length)} فایل)</span>
                </button>
              </div>
            </div>
          )}

          {/* TAB 3: SQL SERVER DIRECTORY & BATCH IMPORT */}
          {activeTab === 'sql' && (
            <div className="space-y-4">
              {/* Saved SQL Sources Bar */}
              {sqlSources.length > 0 && (
                <div className="p-3.5 rounded-xl bg-cyan-50/60 border border-cyan-200 flex flex-wrap items-center gap-3">
                  <div className="flex-1 min-w-[220px]">
                    <label className="block text-[11px] font-bold text-cyan-900 mb-1">
                      منابع SQL ذخیره‌شده (برای دایرکتوری مستقیم چندمؤدی)
                    </label>
                    <select
                      value={selectedSqlSourceId}
                      onChange={(e) => {
                        const id = e.target.value
                        setSelectedSqlSourceId(id)
                        if (id) handleLoadDirectory(id, 1, '')
                      }}
                      className="w-full px-3 py-1.5 text-xs font-semibold border border-cyan-300 rounded-lg bg-white"
                    >
                      <option value="">— انتخاب منبع ذخیره‌شده یا اتصال جدید در پایین —</option>
                      {sqlSources.map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.title} ([{s.schemaName}].[{s.objectName}])
                        </option>
                      ))}
                    </select>
                  </div>
                  {selectedSqlSourceId && (
                    <div className="flex items-center gap-2 pt-4">
                      <button
                        type="button"
                        onClick={() => handleLoadDirectory(selectedSqlSourceId, 1, directorySearch)}
                        className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-bold bg-cyan-700 text-white hover:bg-cyan-800"
                      >
                        <Users className="w-3.5 h-3.5" />
                        <span>باز کردن دایرکتوری مؤدیان</span>
                      </button>
                      <button
                        type="button"
                        onClick={async () => {
                          await taxDebtApi.deleteSqlSource(selectedSqlSourceId)
                          setSqlSources((prev) => prev.filter((x) => x.id !== selectedSqlSourceId))
                          setSelectedSqlSourceId('')
                          setSqlStep('select')
                        }}
                        className="p-1.5 rounded-lg text-rose-600 hover:bg-rose-50"
                        title="حذف منبع SQL"
                      >
                        <Trash2 className="w-4 h-4" />
                      </button>
                    </div>
                  )}
                </div>
              )}

              {sqlStep === 'select' && (
                <div className="space-y-4">
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    <div>
                      <label className="block text-xs font-bold text-slate-700 mb-1">انتخاب اتصال SQL Server</label>
                      <select
                        value={selectedConnId}
                        onChange={(e) => {
                          setSelectedConnId(e.target.value)
                          loadObjects(e.target.value)
                        }}
                        disabled={loadingConns}
                        className="w-full px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:border-cyan-500 focus:outline-none"
                      >
                        {connections.length === 0 ? (
                          <option value="">اتصال ذخیره‌شده‌ای یافت نشد</option>
                        ) : (
                          connections.map((c) => (
                            <option key={c.id} value={c.id}>
                              {c.name} ({c.serverAddress} / {c.databaseName})
                            </option>
                          ))
                        )}
                      </select>
                    </div>

                    <div>
                      <label className="block text-xs font-bold text-slate-700 mb-1">نحوه استخراج داده</label>
                      <div className="flex gap-2">
                        <button
                          type="button"
                          onClick={() => setQueryMode('TableOrView')}
                          className={`flex-1 inline-flex items-center justify-center gap-1.5 py-2 px-3 rounded-xl text-xs font-bold border ${
                            queryMode === 'TableOrView'
                              ? 'bg-cyan-50 border-cyan-500 text-cyan-800'
                              : 'bg-white border-slate-300 text-slate-600'
                          }`}
                        >
                          <Table className="w-3.5 h-3.5" />
                          <span>جدول / نما (View)</span>
                        </button>
                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() => setQueryMode('CustomSelect')}
                            className={`flex-1 inline-flex items-center justify-center gap-1.5 py-2 px-3 rounded-xl text-xs font-bold border ${
                              queryMode === 'CustomSelect'
                                ? 'bg-cyan-50 border-cyan-500 text-cyan-800'
                                : 'bg-white border-slate-300 text-slate-600'
                            }`}
                          >
                            <Code2 className="w-3.5 h-3.5" />
                            <span>کوئری SELECT</span>
                          </button>
                        )}
                      </div>
                    </div>
                  </div>

                  {queryMode === 'TableOrView' ? (
                    <div className="border border-slate-200 rounded-xl overflow-hidden">
                      <div className="p-2.5 bg-slate-50 border-b border-slate-200 flex items-center gap-2">
                        <Search className="w-4 h-4 text-slate-400" />
                        <input
                          type="text"
                          value={objSearch}
                          onChange={(e) => setObjSearch(e.target.value)}
                          placeholder="جستجو در نام جداول و نماها..."
                          className="w-full bg-transparent text-xs focus:outline-none"
                        />
                      </div>
                      <div className="max-h-52 overflow-y-auto divide-y divide-slate-100">
                        {loadingObjs ? (
                          <div className="p-8 text-center text-xs text-slate-500 flex items-center justify-center gap-2">
                            <Loader2 className="w-4 h-4 animate-spin" />
                            <span>در حال دریافت فهرست جداول...</span>
                          </div>
                        ) : filteredObjects.length === 0 ? (
                          <div className="p-6 text-center text-xs text-slate-400">جدول یا نمایی یافت نشد.</div>
                        ) : (
                          filteredObjects.map((o) => {
                            const isSel =
                              selectedObj?.schemaName === o.schemaName && selectedObj?.objectName === o.objectName
                            return (
                              <button
                                key={o.fullName}
                                type="button"
                                onClick={() => setSelectedObj(o)}
                                className={`w-full px-4 py-2.5 text-right flex items-center justify-between text-xs transition-colors ${
                                  isSel ? 'bg-cyan-50 text-cyan-900 font-bold' : 'hover:bg-slate-50 text-slate-700'
                                }`}
                              >
                                <span dir="ltr" className="font-mono">
                                  {o.fullName}
                                </span>
                                <span className="text-[11px] text-slate-400">
                                  {o.estimatedRowCount != null ? `~${toPersianDigits(o.estimatedRowCount)} ردیف` : ''} ({o.objectType})
                                </span>
                              </button>
                            )
                          })
                        )}
                      </div>
                    </div>
                  ) : (
                    <textarea
                      rows={4}
                      dir="ltr"
                      value={customSqlQuery}
                      onChange={(e) => setCustomSqlQuery(e.target.value)}
                      placeholder="SELECT * FROM dbo.TaxStatements"
                      className="w-full p-3 font-mono text-xs border border-slate-300 rounded-xl bg-slate-50"
                    />
                  )}

                  <div className="flex justify-end">
                    <button
                      type="button"
                      onClick={handleInspectSql}
                      disabled={isInspecting || !selectedConnId}
                      className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-bold bg-cyan-700 text-white hover:bg-cyan-800 disabled:opacity-50"
                    >
                      {isInspecting && <Loader2 className="w-4 h-4 animate-spin" />}
                      <span>بررسی ستون‌ها و نگاشت</span>
                    </button>
                  </div>
                </div>
              )}

              {sqlStep === 'map' && inspection && (
                <div className="space-y-4">
                  <div className="flex flex-wrap items-center justify-between gap-2 bg-slate-50 border border-slate-200 rounded-xl px-4 py-2.5 text-xs">
                    <span>
                      منبع:{' '}
                      <strong dir="ltr" className="font-mono">
                        [{inspection.schemaName}].[{inspection.objectName}]
                      </strong>
                    </span>
                    <button
                      type="button"
                      onClick={() => setSqlStep('select')}
                      className="inline-flex items-center gap-1 font-bold text-cyan-800 hover:underline"
                    >
                      <ArrowRight className="w-3.5 h-3.5" />
                      <span>تغییر منبع</span>
                    </button>
                  </div>

                  {/* Column Mapping */}
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 max-h-56 overflow-y-auto pr-1">
                    {CANONICAL_MAPPING_FIELDS.map((field) => (
                      <div
                        key={field.key}
                        className="flex items-center justify-between gap-2 p-2 rounded-xl border border-slate-200 bg-slate-50/70"
                      >
                        <div className="min-w-0">
                          <div className="text-xs font-bold text-slate-800">{field.label}</div>
                          <div className="text-[10.5px] text-slate-500 truncate">{field.hint}</div>
                        </div>
                        <select
                          value={columnMapping[field.key] || ''}
                          onChange={(e) =>
                            setColumnMapping((prev) => ({
                              ...prev,
                              [field.key]: e.target.value,
                            }))
                          }
                          className="w-40 px-2 py-1.5 text-xs border border-slate-300 rounded-lg bg-white flex-shrink-0"
                        >
                          <option value="">— نگاشت نشده —</option>
                          {inspection.availableColumns.map((col) => (
                            <option key={col} value={col}>
                              {col}
                            </option>
                          ))}
                        </select>
                      </div>
                    ))}
                  </div>

                  {/* Save as reusable SQL Source */}
                  <div className="flex flex-wrap items-center gap-2 p-3 rounded-xl bg-slate-50 border border-slate-200">
                    <input
                      type="text"
                      value={newSourceTitle}
                      onChange={(e) => setNewSourceTitle(e.target.value)}
                      placeholder="عنوان منبع برای ذخیره..."
                      className="flex-1 min-w-[200px] px-3 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
                    />
                    <button
                      type="button"
                      onClick={handleSaveSqlSource}
                      disabled={savingSource}
                      className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg text-xs font-bold bg-slate-800 text-white hover:bg-slate-900 disabled:opacity-50"
                    >
                      {savingSource ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <BookmarkPlus className="w-3.5 h-3.5" />}
                      <span>ذخیره به عنوان منبع SQL</span>
                    </button>
                  </div>

                  {/* Filter / Split Options */}
                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 p-3 rounded-xl border border-slate-200 text-xs">
                    <div>
                      <label className="block text-[11px] font-bold text-slate-600 mb-1">فیلتر ستون (اختیاری)</label>
                      <select
                        value={filterColumn}
                        onChange={(e) => setFilterColumn(e.target.value)}
                        className="w-full px-2 py-1.5 border border-slate-300 rounded-lg bg-white"
                      >
                        <option value="">همه ردیف‌ها</option>
                        {inspection.availableColumns.map((c) => (
                          <option key={c} value={c}>
                            {c}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label className="block text-[11px] font-bold text-slate-600 mb-1">مقدار فیلتر</label>
                      <input
                        type="text"
                        value={filterValue}
                        onChange={(e) => setFilterValue(e.target.value)}
                        disabled={!filterColumn}
                        className="w-full px-2 py-1.5 border border-slate-300 rounded-lg bg-white disabled:bg-slate-100"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-bold text-slate-600 mb-1">سقف دریافت ردیف‌ها</label>
                      <select
                        value={maxRows}
                        onChange={(e) => setMaxRows(Number(e.target.value))}
                        className="w-full px-2 py-1.5 border border-slate-300 rounded-lg bg-white text-xs font-medium"
                      >
                        <option value={0}>همه ردیف‌ها (بدون محدودیت)</option>
                        <option value={50000}>حداکثر ۵۰,۰۰۰ ردیف</option>
                        <option value={100000}>حداکثر ۱۰۰,۰۰۰ ردیف</option>
                        <option value={250000}>حداکثر ۲۵۰,۰۰۰ ردیف</option>
                        <option value={500000}>حداکثر ۵۰۰,۰۰۰ ردیف</option>
                      </select>
                    </div>
                    <div>
                      <label className="block text-[11px] font-bold text-slate-600 mb-1">سیاست تفکیک</label>
                      <label className="flex items-center gap-2 pt-1 font-semibold">
                        <input
                          type="checkbox"
                          checked={splitByTaxpayer}
                          onChange={(e) => setSplitByTaxpayer(e.target.checked)}
                          className="w-4 h-4 accent-cyan-700"
                        />
                        <span>تفکیک خودکار بر اساس شناسه ملی</span>
                      </label>
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <button
                      type="button"
                      onClick={() => handleLoadDirectory(undefined, 1, '')}
                      disabled={loadingDirectory || !columnMapping.nationalId}
                      className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl text-xs font-bold bg-cyan-700 text-white hover:bg-cyan-800 disabled:opacity-50"
                    >
                      {loadingDirectory ? <Loader2 className="w-4 h-4 animate-spin" /> : <Users className="w-4 h-4" />}
                      <span>مشاهده دایرکتوری زنده مؤدیان (GROUP BY شناسه ملی)</span>
                    </button>

                    <button
                      type="button"
                      onClick={() => handleImportSqlBatch()}
                      disabled={isProcessing}
                      className="inline-flex items-center gap-1.5 px-5 py-2 rounded-xl text-xs font-bold bg-gradient-to-l from-blue-600 to-blue-800 text-white shadow-sm disabled:opacity-50"
                    >
                      {isProcessing && <Loader2 className="w-4 h-4 animate-spin" />}
                      <span>دریافت و تفکیک خودکار در بایگانی</span>
                    </button>
                  </div>
                </div>
              )}

              {/* Live SQL Server Taxpayer Directory */}
              {sqlStep === 'directory' && directoryResult && (
                <div className="space-y-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="relative flex-1 min-w-[220px]">
                      <Search className="w-4 h-4 text-slate-400 absolute right-3 top-1/2 -translate-y-1/2" />
                      <input
                        type="text"
                        value={directorySearch}
                        onChange={(e) => setDirectorySearch(e.target.value)}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter') handleLoadDirectory(undefined, 1, directorySearch)
                        }}
                        placeholder="جستجو با شناسه ملی یا نام مؤدی و Enter..."
                        className="w-full pr-9 pl-3 py-2 text-xs border border-slate-300 rounded-xl bg-slate-50 focus:bg-white focus:outline-none"
                      />
                    </div>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        onClick={() => handleLoadDirectory(undefined, 1, directorySearch)}
                        className="px-3 py-2 rounded-xl text-xs font-bold bg-slate-800 text-white"
                      >
                        جستجو
                      </button>
                      {inspection && (
                        <button
                          type="button"
                          onClick={() => setSqlStep('map')}
                          className="px-3 py-2 rounded-xl text-xs font-bold border border-slate-300 bg-white text-slate-700"
                        >
                          بازگشت به نگاشت
                        </button>
                      )}
                    </div>
                  </div>

                  <div className="text-xs text-slate-600 flex items-center justify-between">
                    <span>
                      تعداد کل مؤدیان در جدول SQL Server:{' '}
                      <strong className="text-slate-900">{toPersianDigits(directoryResult.totalTaxpayers)}</strong>
                    </span>
                    {selectedDirectoryNids.size > 0 && (
                      <button
                        type="button"
                        onClick={() => handleImportSqlBatch(Array.from(selectedDirectoryNids))}
                        disabled={isProcessing}
                        className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg text-xs font-bold bg-blue-700 text-white hover:bg-blue-800"
                      >
                        {isProcessing && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                        <span>دریافت {toPersianDigits(selectedDirectoryNids.size)} مؤدی انتخاب‌شده در بایگانی</span>
                      </button>
                    )}
                  </div>

                  <div className="border border-slate-200 rounded-xl overflow-auto max-h-64">
                    <table className="w-full text-xs border-collapse">
                      <thead>
                        <tr className="bg-slate-100 text-slate-800 font-bold">
                          <th className="py-2 px-2.5 border-b border-slate-200 w-8" />
                          <th className="py-2 px-3 border-b border-slate-200 text-right">شناسه ملی</th>
                          <th className="py-2 px-3 border-b border-slate-200 text-right">نام مؤدی</th>
                          <th className="py-2 px-2 border-b border-slate-200">اسناد</th>
                          <th className="py-2 px-3 border-b border-slate-200">بدهکاری</th>
                          <th className="py-2 px-3 border-b border-slate-200">بستانکاری</th>
                          <th className="py-2 px-3 border-b border-slate-200">مانده خالص</th>
                          <th className="py-2 px-2.5 border-b border-slate-200">عملیات</th>
                        </tr>
                      </thead>
                      <tbody>
                        {directoryResult.items.map((item) => {
                          const checked = selectedDirectoryNids.has(item.nationalId)
                          return (
                            <tr key={item.nationalId} className="even:bg-slate-50/70 hover:bg-cyan-50/50">
                              <td className="py-2 px-2.5 border-b border-slate-100 text-center">
                                <input
                                  type="checkbox"
                                  checked={checked}
                                  onChange={() => {
                                    setSelectedDirectoryNids((prev) => {
                                      const next = new Set(prev)
                                      if (next.has(item.nationalId)) next.delete(item.nationalId)
                                      else next.add(item.nationalId)
                                      return next
                                    })
                                  }}
                                  className="w-3.5 h-3.5 accent-cyan-700"
                                />
                              </td>
                              <td className="py-2 px-3 border-b border-slate-100 font-mono font-bold text-slate-900">
                                {toPersianDigits(item.nationalId)}
                              </td>
                              <td className="py-2 px-3 border-b border-slate-100 font-semibold text-slate-800">
                                {item.taxpayerName}
                              </td>
                              <td className="py-2 px-2 border-b border-slate-100 text-center">
                                {toPersianDigits(item.rowCount)}
                              </td>
                              <td dir="ltr" className="py-2 px-3 border-b border-slate-100 text-left text-red-600 tabular-nums">
                                {fmtFaNum(item.totalDebit)}
                              </td>
                              <td dir="ltr" className="py-2 px-3 border-b border-slate-100 text-left text-teal-700 tabular-nums">
                                {fmtFaNum(item.totalCredit)}
                              </td>
                              <td dir="ltr" className="py-2 px-3 border-b border-slate-100 text-left font-bold tabular-nums">
                                {fmtFaNum(item.netBalance)}
                              </td>
                              <td className="py-2 px-2.5 border-b border-slate-100 text-center">
                                <button
                                  type="button"
                                  onClick={() => handleLiveOpenTaxpayer(item.nationalId, item.taxpayerName, item.taxSource)}
                                  disabled={isProcessing}
                                  className="px-2.5 py-1 rounded-lg text-[11px] font-bold bg-cyan-700 text-white hover:bg-cyan-800"
                                >
                                  تحلیل زنده
                                </button>
                              </td>
                            </tr>
                          )
                        })}
                      </tbody>
                    </table>
                  </div>

                  {directoryResult.totalPages > 1 && (
                    <div className="flex items-center justify-center gap-2 text-xs">
                      <button
                        type="button"
                        disabled={directoryPage <= 1 || loadingDirectory}
                        onClick={() => handleLoadDirectory(undefined, directoryPage - 1)}
                        className="px-3 py-1 rounded-lg border border-slate-300 disabled:opacity-40"
                      >
                        قبلی
                      </button>
                      <span>
                        صفحه {toPersianDigits(directoryPage)} از {toPersianDigits(directoryResult.totalPages)}
                      </span>
                      <button
                        type="button"
                        disabled={directoryPage >= directoryResult.totalPages || loadingDirectory}
                        onClick={() => handleLoadDirectory(undefined, directoryPage + 1)}
                        className="px-3 py-1 rounded-lg border border-slate-300 disabled:opacity-40"
                      >
                        بعدی
                      </button>
                    </div>
                  )}
                </div>
              )}
            </div>
          )}

          {/* TAB 4: SELECTIVE EXCEL -> SQL SERVER SYNC-BACK */}
          {activeTab === 'sql-sync' && canWriteSql && (
            <div className="space-y-4">
              <div className="p-3.5 rounded-xl bg-amber-50 border border-amber-200 text-xs text-amber-900 flex items-start gap-2.5">
                <ShieldAlert className="w-4 h-4 mt-0.5 flex-shrink-0 text-amber-700" />
                <div>
                  در این بخش پس از انتخاب جدول مقصد SQL Server و بارگذاری فایل اکسل، ابتدا{' '}
                  <strong>پیش‌نمایش تغییرات</strong> نمایش داده می‌شود و صرفاً ردیف‌های مربوط به{' '}
                  <strong>شناسه‌های ملی موجود در اکسل</strong> در قالب یک تراکنش امن جایگزین می‌شوند؛ سایر شناسه‌های ملی در SQL Server دست‌نخورده باقی می‌مانند.
                </div>
              </div>

              {tableSqlSources.length === 0 ? (
                <div className="p-5 rounded-xl border border-slate-200 bg-slate-50 text-xs text-slate-600 text-center">
                  ابتدا از تب <strong>«دایرکتوری و دریافت از SQL Server»</strong> یک جدول SQL Server را بررسی کرده و با دکمه{' '}
                  <strong>«ذخیره به عنوان منبع SQL»</strong> ثبت نمایید.
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div>
                    <label className="block text-xs font-bold text-slate-700 mb-1">جدول مقصد SQL Server</label>
                    <select
                      value={syncSqlSourceId}
                      onChange={(e) => {
                        setSyncSqlSourceId(e.target.value)
                        setSyncPreview(null)
                        setSyncExecutionResult(null)
                      }}
                      className="w-full px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-white"
                    >
                      <option value="">— انتخاب منبع جدول SQL —</option>
                      {tableSqlSources.map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.title} ([{s.schemaName}].[{s.objectName}])
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label className="block text-xs font-bold text-slate-700 mb-1">محدوده جایگزینی در SQL Server</label>
                    <select
                      value={syncScopeMode}
                      onChange={(e) => {
                        setSyncScopeMode(e.target.value as 'NationalIdOnly' | 'NationalIdAndTaxSource')
                        setSyncPreview(null)
                      }}
                      className="w-full px-3 py-2 text-xs font-semibold border border-slate-300 rounded-xl bg-white"
                    >
                      <option value="NationalIdOnly">جایگزینی کل ردیف‌های هر شناسه ملی موجود در اکسل</option>
                      <option value="NationalIdAndTaxSource">جایگزینی بر اساس (شناسه ملی + منبع مالیاتی)</option>
                    </select>
                  </div>
                </div>
              )}

              {tableSqlSources.length > 0 && (
                <div className="flex flex-wrap items-center gap-3">
                  <label className="flex-1 min-w-[240px] flex items-center justify-between px-4 py-2.5 rounded-xl border border-dashed border-slate-400 bg-slate-50 cursor-pointer text-xs">
                    <span className="font-semibold text-slate-700 truncate">
                      {syncExcelFile ? syncExcelFile.name : 'انتخاب فایل اکسل / CSV حاوی شناسه‌های ملی هدف...'}
                    </span>
                    <span className="px-2.5 py-1 rounded-lg bg-white border border-slate-300 text-[11px] font-bold">
                      انتخاب فایل
                    </span>
                    <input
                      type="file"
                      accept=".xlsx,.csv"
                      onChange={(e) => {
                        const f = e.target.files?.[0] || null
                        setSyncExcelFile(f)
                        setSyncPreview(null)
                        setSyncExecutionResult(null)
                      }}
                      className="hidden"
                    />
                  </label>

                  <button
                    type="button"
                    onClick={handlePreviewSqlSync}
                    disabled={isProcessing || !syncSqlSourceId || !syncExcelFile}
                    className="inline-flex items-center gap-1.5 px-4 py-2.5 rounded-xl text-xs font-bold bg-slate-800 text-white hover:bg-slate-900 disabled:opacity-50"
                  >
                    {isProcessing && <Loader2 className="w-4 h-4 animate-spin" />}
                    <span>بررسی و پیش‌نمایش تغییرات</span>
                  </button>
                </div>
              )}

              {syncPreview && (
                <div className="space-y-3 border border-slate-200 rounded-2xl p-4 bg-slate-50/70">
                  <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                    <div>
                      جدول مقصد: <strong dir="ltr">{syncPreview.targetTable}</strong> ·{' '}
                      <span className="text-emerald-700 font-bold">
                        {toPersianDigits(syncPreview.unaffectedSqlNationalIdsCount)} شناسه ملی دیگر (
                        {toPersianDigits(syncPreview.unaffectedSqlRowCount)} ردیف) در SQL بدون تغییر باقی می‌مانند
                      </span>
                    </div>
                  </div>

                  {syncPreview.warnings.length > 0 && (
                    <div className="p-2.5 rounded-lg bg-amber-50 border border-amber-200 text-[11px] text-amber-900">
                      {syncPreview.warnings.join(' | ')}
                    </div>
                  )}

                  <div className="border border-slate-200 rounded-xl overflow-auto max-h-52 bg-white">
                    <table className="w-full text-xs border-collapse">
                      <thead>
                        <tr className="bg-slate-100 text-slate-800 font-bold">
                          <th className="py-2 px-2.5 border-b border-slate-200 w-8" />
                          <th className="py-2 px-3 border-b border-slate-200 text-right">شناسه ملی</th>
                          <th className="py-2 px-3 border-b border-slate-200 text-right">نام مؤدی</th>
                          <th className="py-2 px-3 border-b border-slate-200">ردیف فعلی در SQL</th>
                          <th className="py-2 px-3 border-b border-slate-200">ردیف جدید از اکسل</th>
                          <th className="py-2 px-3 border-b border-slate-200">بدهکاری اکسل</th>
                          <th className="py-2 px-3 border-b border-slate-200">بستانکاری اکسل</th>
                        </tr>
                      </thead>
                      <tbody>
                        {syncPreview.items.map((item) => {
                          const checked = confirmedSyncNids.has(item.nationalId)
                          return (
                            <tr key={item.nationalId} className="even:bg-slate-50/60">
                              <td className="py-2 px-2.5 border-b border-slate-100 text-center">
                                <input
                                  type="checkbox"
                                  checked={checked}
                                  onChange={() => {
                                    setConfirmedSyncNids((prev) => {
                                      const next = new Set(prev)
                                      if (next.has(item.nationalId)) next.delete(item.nationalId)
                                      else next.add(item.nationalId)
                                      return next
                                    })
                                  }}
                                  className="w-3.5 h-3.5 accent-amber-700"
                                />
                              </td>
                              <td className="py-2 px-3 border-b border-slate-100 font-mono font-bold">
                                {toPersianDigits(item.nationalId)}
                              </td>
                              <td className="py-2 px-3 border-b border-slate-100 font-semibold">{item.taxpayerName}</td>
                              <td className="py-2 px-3 border-b border-slate-100 text-center text-rose-700 font-bold">
                                {toPersianDigits(item.existingSqlRowCount)} (حذف و جایگزین)
                              </td>
                              <td className="py-2 px-3 border-b border-slate-100 text-center text-emerald-700 font-bold">
                                {toPersianDigits(item.incomingExcelRowCount)} (درج جدید)
                              </td>
                              <td dir="ltr" className="py-2 px-3 border-b border-slate-100 text-left tabular-nums">
                                {fmtFaNum(item.incomingExcelDebit)}
                              </td>
                              <td dir="ltr" className="py-2 px-3 border-b border-slate-100 text-left tabular-nums">
                                {fmtFaNum(item.incomingExcelCredit)}
                              </td>
                            </tr>
                          )
                        })}
                      </tbody>
                    </table>
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <label className="flex items-center gap-2 text-xs font-semibold text-slate-700">
                      <input
                        type="checkbox"
                        checked={alsoUpdateLocal}
                        onChange={(e) => setAlsoUpdateLocal(e.target.checked)}
                        className="w-4 h-4 accent-amber-700"
                      />
                      <span>بروزرسانی هم‌زمان بایگانی پرونده‌های میزکار</span>
                    </label>

                    <button
                      type="button"
                      onClick={handleExecuteSqlSync}
                      disabled={isProcessing || confirmedSyncNids.size === 0}
                      className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-bold bg-amber-700 text-white hover:bg-amber-800 disabled:opacity-50"
                    >
                      {isProcessing && <Loader2 className="w-4 h-4 animate-spin" />}
                      <span>
                        تایید و اعمال بروزرسانی در SQL Server ({toPersianDigits(confirmedSyncNids.size)} شناسه)
                      </span>
                    </button>
                  </div>
                </div>
              )}

              {syncExecutionResult && (
                <div className="p-4 rounded-xl bg-emerald-50 border border-emerald-200 text-xs text-emerald-900 font-semibold">
                  <div className="flex items-center gap-2 font-extrabold mb-1">
                    <CheckCircle2 className="w-4 h-4 text-emerald-700" />
                    <span>{syncExecutionResult.message}</span>
                  </div>
                  <div className="text-[11px] text-emerald-800">
                    شناسه‌های بروزرسانی‌شده: {toPersianDigits(syncExecutionResult.affectedNationalIdsCount)} · ردیف‌های حذف‌شده:{' '}
                    {toPersianDigits(syncExecutionResult.deletedSqlRows)} · ردیف‌های درج‌شده:{' '}
                    {toPersianDigits(syncExecutionResult.insertedSqlRows)}
                  </div>
                </div>
              )}
            </div>
          )}

          {/* Batch Import Outcomes Table (for multi-file or multi-taxpayer SQL imports) */}
          {batchResult && batchResult.isTruncated && batchResult.truncationWarning && (
            <div className="p-3 bg-amber-50 border border-amber-300 text-amber-900 rounded-xl text-xs font-semibold flex items-center gap-2">
              <AlertTriangle className="w-4 h-4 text-amber-600 flex-shrink-0" />
              <span>{batchResult.truncationWarning}</span>
            </div>
          )}

          {batchResult && batchResult.outcomes.length > 0 && (
            <div className="border border-slate-200 rounded-xl overflow-hidden">
              <div className="px-4 py-2.5 bg-slate-100 border-b border-slate-200 text-xs font-extrabold text-slate-800 flex items-center justify-between gap-2">
                <span>گزارش نتیجه پردازش ({toPersianDigits(batchResult.totalItemsProcessed)} مورد)</span>
                {typeof batchResult.totalRowsFetched === 'number' && batchResult.totalRowsFetched > 0 && (
                  <span className="text-[11px] font-semibold text-slate-600">
                    کل ردیف‌های دریافتی: {toPersianDigits(batchResult.totalRowsFetched.toLocaleString('fa-IR'))}
                  </span>
                )}
              </div>
              <div className="max-h-48 overflow-y-auto divide-y divide-slate-100">
                {batchResult.outcomes.map((out, i) => (
                  <div key={i} className="px-4 py-2.5 flex items-center justify-between gap-2 text-xs">
                    <div className="min-w-0">
                      <div className="font-bold text-slate-900 truncate">
                        {out.taxpayerName || out.sourceName}{' '}
                        {out.nationalId && <span className="font-mono text-slate-500">({toPersianDigits(out.nationalId)})</span>}
                      </div>
                      <div className="text-[11px] text-slate-500">
                        {out.sourceName} ·{' '}
                        {out.success ? `${toPersianDigits(out.rowCount)} ردیف (${out.action})` : out.error}
                      </div>
                    </div>
                    {out.success && out.dossier ? (
                      <button
                        type="button"
                        onClick={async () => {
                          const detail = await taxDebtApi.getDossierById(out.dossier!.id)
                          onImported(detail)
                          onClose()
                        }}
                        className="px-3 py-1 rounded-lg text-[11px] font-bold bg-blue-50 text-blue-700 border border-blue-200 hover:bg-blue-100 flex-shrink-0"
                      >
                        مشاهده پرونده
                      </button>
                    ) : (
                      <span className="px-2 py-0.5 rounded bg-red-50 text-red-700 text-[11px] font-bold">ناموفق</span>
                    )}
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
