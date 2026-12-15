'use client'

import React, { useEffect, useMemo, useState } from 'react'
import { useRouter } from 'next/navigation'
import {
  X,
  Database,
  Plus,
  Pencil,
  Trash2,
  CheckCircle2,
  AlertCircle,
  Loader2,
  Table,
  Eye,
  EyeOff,
  SlidersHorizontal,
  ArrowRight,
  ArrowLeft,
  ArrowUp,
  ArrowDown,
  Search,
  ListOrdered,
  Clock,
  Shield,
  Filter,
  PlugZap,
  RefreshCw,
  Server,
  KeyRound,
  Layers,
  Code2,
  Building2,
} from 'lucide-react'
import { sqlServerReportApi } from '@/lib/api/sqlServerReport'
import { reportCategoriesApi, ReportCategoryItem } from '@/lib/api/reportCategories'
import { toggleRoleSelection } from '@/lib/constants/menuRoles'
import { useOrganizationalRoles } from '@/hooks/useOrganizationalRoles'
import { useAuth } from '@/contexts/AuthContext'
import { BaseFiltersEditor } from '@/components/reporting/BaseFiltersEditor'
import type {
  BaseFilterCondition,
  ExternalSqlConnection,
  SaveSqlConnectionRequest,
  SqlAuthType,
  SqlDatabaseObject,
  SqlQueryMode,
  SqlRowEditPolicy,
  SqlTableInspectionResult,
  TestSqlConnectionResult,
} from '@/types/sqlServerReport'
import {
  EMPTY_SQL_ROW_EDIT_POLICY,
  SqlRowEditPolicyEditor,
  isColumnReadOnlyInSql,
} from '@/components/reporting/SqlRowEditPolicyEditor'
import type { CustomDatasetColumn, CustomDatasetDataType } from '@/types/customDataset'
import type { ReportDefinition, ReportViewSettings } from '@/types/reporting'
import { toPersianDigits } from '@/lib/jalali'
import {
  DEFAULT_REPORT_VIEW_SETTINGS,
  ReportViewSettingsEditor,
} from '@/components/reporting/ReportViewSettingsEditor'

interface SqlServerReportModalProps {
  isOpen: boolean
  onClose: () => void
  onReportCreated?: (report: ReportDefinition) => void
  onOpenTweakStudio?: (reportCode: string) => void
}

const EMPTY_CONN_FORM: SaveSqlConnectionRequest = {
  name: '',
  serverAddress: '',
  port: null,
  databaseName: '',
  authType: 'SqlAuth',
  username: '',
  password: '',
  encryptConnection: true,
  trustServerCertificate: true,
  connectionTimeoutSeconds: 15,
}

export function SqlServerReportModal({
  isOpen,
  onClose,
  onReportCreated,
  onOpenTweakStudio,
}: SqlServerReportModalProps) {
  const router = useRouter()
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'

  const [step, setStep] = useState<1 | 2 | 3>(1)
  const [step2SubTab, setStep2SubTab] = useState<'general' | 'columns'>('general')
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  // Step 1: Connections & Objects / Custom Query
  const [queryMode, setQueryMode] = useState<SqlQueryMode>('TableOrView')
  const [customSqlQuery, setCustomSqlQuery] = useState('')
  const [connections, setConnections] = useState<ExternalSqlConnection[]>([])
  const [loadingConnections, setLoadingConnections] = useState(false)
  const [selectedConnectionId, setSelectedConnectionId] = useState<string>('')

  const [showConnForm, setShowConnForm] = useState(false)
  const [editingConnectionId, setEditingConnectionId] = useState<string | null>(null)
  const [connForm, setConnForm] = useState<SaveSqlConnectionRequest>(EMPTY_CONN_FORM)
  const [isSavingConn, setIsSavingConn] = useState(false)
  const [isTestingConn, setIsTestingConn] = useState(false)
  const [testResult, setTestResult] = useState<TestSqlConnectionResult | null>(null)

  const [dbObjects, setDbObjects] = useState<SqlDatabaseObject[]>([])
  const [loadingObjects, setLoadingObjects] = useState(false)
  const [objectSearch, setObjectSearch] = useState('')
  const [objectTypeFilter, setObjectTypeFilter] = useState<'ALL' | 'TABLE' | 'VIEW'>('ALL')
  const [selectedObject, setSelectedObject] = useState<SqlDatabaseObject | null>(null)
  const [isInspecting, setIsInspecting] = useState(false)

  // Step 2: Report configuration
  const [inspection, setInspection] = useState<SqlTableInspectionResult | null>(null)
  const [reportTitle, setReportTitle] = useState('')
  const [reportCode, setReportCode] = useState('')
  const [reportDescription, setReportDescription] = useState('')
  const [columns, setColumns] = useState<CustomDatasetColumn[]>([])
  const [columnSearchQuery, setColumnSearchQuery] = useState('')
  const [quickFilterColumns, setQuickFilterColumns] = useState<string[]>([])
  const [defaultSortField, setDefaultSortField] = useState<string>('')
  const [defaultSortDescending, setDefaultSortDescending] = useState(true)
  const [validityDays, setValidityDays] = useState<number | null>(null)
  const [categories, setCategories] = useState<ReportCategoryItem[]>([])
  const [selectedCategory, setSelectedCategory] = useState<number | null>(null)
  const [isRoleRestricted, setIsRoleRestricted] = useState(false)
  const [selectedRoles, setSelectedRoles] = useState<string[]>(['Admin', 'DirectorGeneral', 'Manager', 'Expert'])
  const { organizationalRoles } = useOrganizationalRoles({ alwaysRefreshOnMount: true })
  const [baseFilters, setBaseFilters] = useState<BaseFilterCondition[]>([])
  const [officeScopeColumnName, setOfficeScopeColumnName] = useState<string>('')
  const [viewSettings, setViewSettings] = useState<ReportViewSettings>(DEFAULT_REPORT_VIEW_SETTINGS)
  const [rowEditPolicy, setRowEditPolicy] = useState<SqlRowEditPolicy>(EMPTY_SQL_ROW_EDIT_POLICY)

  // Step 3: Submission & Result
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [createdReport, setCreatedReport] = useState<ReportDefinition | null>(null)

  useEffect(() => {
    if (!isOpen) return
    setStep(1)
    setStep2SubTab('general')
    setQueryMode('TableOrView')
    setCustomSqlQuery('')
    setBaseFilters([])
    setOfficeScopeColumnName('')
    setViewSettings(DEFAULT_REPORT_VIEW_SETTINGS)
    setRowEditPolicy(EMPTY_SQL_ROW_EDIT_POLICY)
    setErrorMessage(null)
    setTestResult(null)
    setCreatedReport(null)
    setInspection(null)
    setSelectedObject(null)
    setObjectSearch('')

    loadConnections()
    reportCategoriesApi
      .getActive()
      .then((cats) => {
        setCategories(cats || [])
        if (cats && cats.length > 0) {
          const def =
            cats.find((c) => c.code === 'SQL_SERVER_LIVE' || c.title.toLowerCase().includes('sql')) ||
            cats.find((c) => c.id === 6) ||
            cats[0]
          setSelectedCategory(def.id)
        }
      })
      .catch(() => {})
  }, [isOpen])

  const loadConnections = async (preferredId?: string) => {
    setLoadingConnections(true)
    try {
      const list = await sqlServerReportApi.getConnections()
      setConnections(list)
      if (preferredId && list.some((c) => c.id === preferredId)) {
        setSelectedConnectionId(preferredId)
        await loadObjects(preferredId)
      } else if (list.length > 0 && !list.some((c) => c.id === selectedConnectionId)) {
        setSelectedConnectionId(list[0].id)
        await loadObjects(list[0].id)
      } else if (list.length === 0) {
        setSelectedConnectionId('')
        setDbObjects([])
        setShowConnForm(true)
      }
    } catch (err: any) {
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در بارگذاری فهرست اتصالات SQL Server')
    } finally {
      setLoadingConnections(false)
    }
  }

  const loadObjects = async (connectionId: string) => {
    if (!connectionId) {
      setDbObjects([])
      return
    }
    setLoadingObjects(true)
    setErrorMessage(null)
    setSelectedObject(null)
    try {
      const objs = await sqlServerReportApi.listObjects(connectionId)
      setDbObjects(objs)
    } catch (err: any) {
      setDbObjects([])
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در دریافت جداول و نماهای پایگاه داده')
    } finally {
      setLoadingObjects(false)
    }
  }

  const handleConnectionSelect = async (connectionId: string) => {
    setSelectedConnectionId(connectionId)
    setTestResult(null)
    if (connectionId) {
      await loadObjects(connectionId)
    } else {
      setDbObjects([])
    }
  }

  const openNewConnectionForm = () => {
    setEditingConnectionId(null)
    setConnForm(EMPTY_CONN_FORM)
    setTestResult(null)
    setErrorMessage(null)
    setShowConnForm(true)
  }

  const openEditConnectionForm = () => {
    const conn = connections.find((c) => c.id === selectedConnectionId)
    if (!conn) return
    setEditingConnectionId(conn.id)
    setConnForm({
      name: conn.name,
      serverAddress: conn.serverAddress,
      port: conn.port ?? 1433,
      databaseName: conn.databaseName,
      authType: conn.authType,
      username: conn.username || '',
      password: '',
      encryptConnection: conn.encryptConnection,
      trustServerCertificate: conn.trustServerCertificate,
      connectionTimeoutSeconds: conn.connectionTimeoutSeconds,
    })
    setTestResult(null)
    setErrorMessage(null)
    setShowConnForm(true)
  }

  const handleTestConnection = async () => {
    setIsTestingConn(true)
    setTestResult(null)
    setErrorMessage(null)
    try {
      const res = await sqlServerReportApi.testConnection(
        showConnForm
          ? {
              connectionId: editingConnectionId || undefined,
              serverAddress: connForm.serverAddress,
              port: connForm.port,
              databaseName: connForm.databaseName,
              authType: connForm.authType,
              username: connForm.username,
              password: connForm.password || undefined,
              encryptConnection: connForm.encryptConnection,
              trustServerCertificate: connForm.trustServerCertificate,
              connectionTimeoutSeconds: connForm.connectionTimeoutSeconds,
            }
          : {
              connectionId: selectedConnectionId,
              authType: 'SqlAuth',
              encryptConnection: true,
              trustServerCertificate: true,
              connectionTimeoutSeconds: 15,
            }
      )
      setTestResult(res)
    } catch (err: any) {
      setTestResult({
        success: false,
        message: err.response?.data?.error || err.message || 'خطا در تست اتصال',
        latencyMs: 0,
      })
    } finally {
      setIsTestingConn(false)
    }
  }

  const handleSaveConnection = async (e: React.FormEvent) => {
    e.preventDefault()
    setIsSavingConn(true)
    setErrorMessage(null)
    try {
      let saved: ExternalSqlConnection
      if (editingConnectionId) {
        saved = await sqlServerReportApi.updateConnection(editingConnectionId, connForm)
      } else {
        saved = await sqlServerReportApi.createConnection(connForm)
      }
      setShowConnForm(false)
      setEditingConnectionId(null)
      await loadConnections(saved.id)
    } catch (err: any) {
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در ذخیره اطلاعات اتصال')
    } finally {
      setIsSavingConn(false)
    }
  }

  const handleDeleteConnection = async () => {
    if (!selectedConnectionId) return
    const conn = connections.find((c) => c.id === selectedConnectionId)
    if (!window.confirm(`آیا از حذف اتصال «${conn?.name || ''}» اطمینان دارید؟`)) return
    setErrorMessage(null)
    try {
      await sqlServerReportApi.deleteConnection(selectedConnectionId)
      await loadConnections()
    } catch (err: any) {
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در حذف اتصال')
    }
  }

  const handleInspectSelectedObject = async (objOverride?: SqlDatabaseObject) => {
    const isCustomMode = queryMode === 'CustomSelect' && !objOverride
    const targetObj = objOverride || selectedObject
    if (!selectedConnectionId) return
    if (!isCustomMode && !targetObj) return
    if (isCustomMode && !customSqlQuery.trim()) {
      setErrorMessage('وارد کردن دستور خواندنی SELECT یا WITH الزامی است.')
      return
    }

    setIsInspecting(true)
    setErrorMessage(null)
    try {
      const data = await sqlServerReportApi.inspectObject({
        connectionId: selectedConnectionId,
        queryMode: isCustomMode ? 'CustomSelect' : 'TableOrView',
        schemaName: isCustomMode ? '' : targetObj!.schemaName,
        objectName: isCustomMode ? 'CUSTOM_QUERY' : targetObj!.objectName,
        customSqlQuery: isCustomMode ? customSqlQuery.trim() : undefined,
        sampleRowsCount: 15,
      })
      setInspection(data)
      setReportTitle(data.suggestedReportTitle)
      setReportCode(data.suggestedReportCode)
      setColumns(data.columns)
      setRowEditPolicy({
        ...EMPTY_SQL_ROW_EDIT_POLICY,
        primaryKeyColumns: data.primaryKeyColumns || [],
      })

      const suggestedFilters = data.columns
        .filter(
          (c) =>
            c.originalHeader.includes('اداره') ||
            c.originalHeader.includes('منبع') ||
            c.originalHeader.includes('وضعیت') ||
            c.dataType === 'year'
        )
        .slice(0, 4)
        .map((c) => c.fieldName)
      setQuickFilterColumns(suggestedFilters)

      const primarySort =
        data.columns.find((c) => c.dataType === 'currency')?.fieldName ||
        data.columns[0]?.fieldName ||
        ''
      setDefaultSortField(primarySort)
      setStep(2)
    } catch (err: any) {
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در بررسی ساختار جدول SQL Server')
    } finally {
      setIsInspecting(false)
    }
  }

  const handleMoveColumn = (index: number, direction: 'up' | 'down') => {
    const targetIndex = direction === 'up' ? index - 1 : index + 1
    if (targetIndex < 0 || targetIndex >= columns.length) return
    const updated = [...columns]
    const temp = updated[index]
    updated[index] = updated[targetIndex]
    updated[targetIndex] = temp
    updated.forEach((col, idx) => {
      col.displayOrder = idx + 1
    })
    setColumns(updated)
  }

  const handleToggleColumnVisibility = (fieldName: string) => {
    setColumns((prev) =>
      prev.map((c) => (c.fieldName === fieldName ? { ...c, isVisible: !c.isVisible } : c))
    )
  }

  const handleColumnLabelChange = (fieldName: string, newLabel: string) => {
    setColumns((prev) =>
      prev.map((c) => (c.fieldName === fieldName ? { ...c, persianLabel: newLabel } : c))
    )
  }

  const handleColumnTypeChange = (fieldName: string, newType: CustomDatasetDataType) => {
    setColumns((prev) =>
      prev.map((c) => {
        if (c.fieldName !== fieldName) return c
        const isCurr = newType === 'currency'
        return {
          ...c,
          dataType: newType,
          hasAggregateSum: isCurr,
          aggregate: isCurr ? 'Sum' : null,
          alignment:
            isCurr
              ? 'left'
              : newType === 'id' || newType === 'year' || newType === 'date'
              ? 'center'
              : 'right',
        }
      })
    )
  }

  const handleToggleQuickFilter = (fieldName: string) => {
    setQuickFilterColumns((prev) =>
      prev.includes(fieldName) ? prev.filter((f) => f !== fieldName) : [...prev, fieldName]
    )
  }

  const handleCreateReport = async () => {
    if (!inspection) return
    if (!reportTitle.trim()) {
      setErrorMessage('عنوان گزارش نمی‌تواند خالی باشد.')
      return
    }
    if (!reportCode.trim()) {
      setErrorMessage('کد یکتای گزارش نمی‌تواند خالی باشد.')
      return
    }
    if (!selectedCategory) {
      setErrorMessage('انتخاب حوزه و دسته‌بندی موضوعی برای گزارش الزامی است.')
      return
    }
    if (isAdmin && rowEditPolicy.enabled && !rowEditPolicy.allowUpdate && !rowEditPolicy.allowInsert && !rowEditPolicy.allowDelete) {
      setErrorMessage('در صورت فعال‌سازی تغییر سطرها، حداقل یکی از مجوزهای ویرایش، افزودن یا حذف باید انتخاب شود.')
      return
    }

    setIsSubmitting(true)
    setErrorMessage(null)

    try {
      const newReport = await sqlServerReportApi.createReport({
        connectionId: inspection.connectionId,
        queryMode: inspection.queryMode,
        schemaName: inspection.schemaName,
        objectName: inspection.objectName,
        objectType: inspection.objectType,
        customSqlQuery: inspection.customSqlQuery || undefined,
        baseFilters: baseFilters.filter((f) => f.fieldName),
        officeScopeColumnName: officeScopeColumnName || undefined,
        reportCode: reportCode.trim().toUpperCase(),
        title: reportTitle.trim(),
        description: reportDescription.trim() || undefined,
        domainSource: selectedCategory,
        columns,
        quickFilterColumns,
        defaultSortField: defaultSortField || undefined,
        defaultSortDescending,
        validityDays: validityDays || undefined,
        requiredRole: isRoleRestricted && selectedRoles.length > 0 ? selectedRoles.join(',') : undefined,
        viewSettings,
        rowEditPolicy: isAdmin && rowEditPolicy.enabled ? rowEditPolicy : undefined,
      })

      setCreatedReport(newReport)
      if (onReportCreated) onReportCreated(newReport)
      setStep(3)
    } catch (err: any) {
      setErrorMessage(err.response?.data?.error || err.message || 'خطا در ایجاد گزارش SQL Server')
    } finally {
      setIsSubmitting(false)
    }
  }

  const filteredObjects = useMemo(() => {
    return dbObjects.filter((o) => {
      if (objectTypeFilter !== 'ALL' && o.objectType !== objectTypeFilter) return false
      if (!objectSearch.trim()) return true
      const q = objectSearch.toLowerCase()
      return o.fullName.toLowerCase().includes(q) || o.objectName.toLowerCase().includes(q)
    })
  }, [dbObjects, objectSearch, objectTypeFilter])

  const getTypeBadge = (type: string) => {
    switch (type) {
      case 'currency':
        return <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-xs font-medium text-emerald-700">مبلغ ریالی</span>
      case 'year':
        return <span className="rounded-full bg-sky-50 px-2 py-0.5 text-xs font-medium text-sky-700">سال عملکرد</span>
      case 'id':
        return <span className="rounded-full bg-amber-50 px-2 py-0.5 text-xs font-medium text-amber-700">شناسه / کد</span>
      case 'date':
        return <span className="rounded-full bg-purple-50 px-2 py-0.5 text-xs font-medium text-purple-700">تاریخ</span>
      case 'badge':
        return <span className="rounded-full bg-indigo-50 px-2 py-0.5 text-xs font-medium text-indigo-700">وضعیت</span>
      case 'number':
        return <span className="rounded-full bg-blue-50 px-2 py-0.5 text-xs font-medium text-blue-700">عددی</span>
      default:
        return <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600">متن</span>
    }
  }

  if (!isOpen) return null

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/60 p-4 backdrop-blur-sm animate-in fade-in duration-200">
      <div
        className="flex max-h-[92vh] w-full max-w-4xl flex-col rounded-2xl bg-white shadow-2xl ring-1 ring-slate-200"
        dir="rtl"
      >
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-100 px-6 py-4">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-gradient-to-tr from-blue-600 to-indigo-600 text-white shadow-sm">
              <Database className="h-5 w-5" />
            </div>
            <div>
              <h2 className="text-lg font-bold text-slate-800">
                ایجاد گزارش زنده از پایگاه داده SQL Server
              </h2>
              <p className="text-xs text-slate-500">
                اتصال امن به سرور SQL Server، انتخاب جدول یا نما (View) و نمایش زنده داده‌ها در جدول گزارش
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 transition-colors cursor-pointer"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* Step Indicator */}
        <div className="border-b border-slate-100 bg-slate-50/50 px-6 py-3">
          <div className="flex items-center justify-center gap-6 text-sm">
            <div className={`flex items-center gap-2 ${step === 1 ? 'font-bold text-blue-600' : 'text-slate-500'}`}>
              <span className={`flex h-6 w-6 items-center justify-center rounded-full text-xs ${step === 1 ? 'bg-blue-600 text-white' : 'bg-slate-200 text-slate-600'}`}>
                ۱
              </span>
              <span>اتصال و انتخاب جدول</span>
            </div>
            <span className="text-slate-300">———</span>
            <div className={`flex items-center gap-2 ${step === 2 ? 'font-bold text-blue-600' : 'text-slate-500'}`}>
              <span className={`flex h-6 w-6 items-center justify-center rounded-full text-xs ${step === 2 ? 'bg-blue-600 text-white' : 'bg-slate-200 text-slate-600'}`}>
                ۲
              </span>
              <span>تنظیمات و پیش‌نمایش</span>
            </div>
            <span className="text-slate-300">———</span>
            <div className={`flex items-center gap-2 ${step === 3 ? 'font-bold text-blue-600' : 'text-slate-500'}`}>
              <span className={`flex h-6 w-6 items-center justify-center rounded-full text-xs ${step === 3 ? 'bg-blue-600 text-white' : 'bg-slate-200 text-slate-600'}`}>
                ۳
              </span>
              <span>تکمیل و راه‌اندازی</span>
            </div>
          </div>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto p-6 space-y-5">
          {errorMessage && (
            <div className="flex items-center gap-3 rounded-xl bg-red-50 p-4 text-sm text-red-700 ring-1 ring-red-200">
              <AlertCircle className="h-5 w-5 shrink-0" />
              <span>{errorMessage}</span>
            </div>
          )}

          {/* STEP 1: Connection & Table Picker */}
          {step === 1 && (
            <div className="space-y-5">
              {/* Saved Connections Bar */}
              <div className="rounded-2xl border border-slate-200 bg-slate-50/70 p-4 space-y-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2 text-xs font-bold text-slate-800">
                    <Server className="h-4 w-4 text-blue-600" />
                    <span>اتصال پایگاه داده SQL Server</span>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    <button
                      type="button"
                      onClick={openNewConnectionForm}
                      className="inline-flex items-center gap-1 rounded-lg bg-blue-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-blue-700 transition-colors cursor-pointer"
                    >
                      <Plus className="h-3.5 w-3.5" />
                      <span>اتصال جدید</span>
                    </button>
                    {selectedConnectionId && !showConnForm && (
                      <>
                        <button
                          type="button"
                          onClick={openEditConnectionForm}
                          className="inline-flex items-center gap-1 rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 cursor-pointer"
                        >
                          <Pencil className="h-3.5 w-3.5" />
                          <span>ویرایش</span>
                        </button>
                        <button
                          type="button"
                          onClick={handleTestConnection}
                          disabled={isTestingConn}
                          className="inline-flex items-center gap-1 rounded-lg border border-blue-200 bg-blue-50 px-2.5 py-1.5 text-xs font-semibold text-blue-700 hover:bg-blue-100 cursor-pointer disabled:opacity-50"
                        >
                          {isTestingConn ? (
                            <Loader2 className="h-3.5 w-3.5 animate-spin" />
                          ) : (
                            <PlugZap className="h-3.5 w-3.5" />
                          )}
                          <span>تست اتصال</span>
                        </button>
                        <button
                          type="button"
                          onClick={handleDeleteConnection}
                          className="inline-flex items-center gap-1 rounded-lg border border-red-200 bg-red-50 px-2.5 py-1.5 text-xs font-semibold text-red-700 hover:bg-red-100 cursor-pointer"
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                          <span>حذف</span>
                        </button>
                      </>
                    )}
                  </div>
                </div>

                {loadingConnections ? (
                  <div className="flex items-center gap-2 text-xs text-slate-500 py-2">
                    <Loader2 className="h-4 w-4 animate-spin text-blue-600" />
                    <span>در حال بارگذاری اتصالات ذخیره شده...</span>
                  </div>
                ) : connections.length > 0 && !showConnForm ? (
                  <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2">
                    <select
                      value={selectedConnectionId}
                      onChange={(e) => handleConnectionSelect(e.target.value)}
                      className="flex-1 rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-bold text-slate-800 focus:border-blue-500 focus:outline-hidden"
                    >
                      {connections.map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.name} — {c.serverAddress}
                          {c.port ? `:${c.port}` : ''} / {c.databaseName}
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      onClick={() => loadObjects(selectedConnectionId)}
                      disabled={loadingObjects}
                      className="inline-flex items-center justify-center gap-1.5 rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer disabled:opacity-50"
                    >
                      <RefreshCw className={`h-3.5 w-3.5 ${loadingObjects ? 'animate-spin' : ''}`} />
                      <span>بروزرسانی جداول</span>
                    </button>
                  </div>
                ) : null}

                {/* Inline Connection Form */}
                {showConnForm && (
                  <form onSubmit={handleSaveConnection} className="mt-3 rounded-xl border border-blue-200 bg-white p-4 space-y-4">
                    <div className="flex items-center justify-between border-b border-slate-100 pb-2">
                      <h4 className="text-xs font-bold text-slate-800 flex items-center gap-1.5">
                        <KeyRound className="h-4 w-4 text-blue-600" />
                        <span>{editingConnectionId ? 'ویرایش اتصال SQL Server' : 'تعریف اتصال جدید SQL Server'}</span>
                      </h4>
                      {connections.length > 0 && (
                        <button
                          type="button"
                          onClick={() => {
                            setShowConnForm(false)
                            setEditingConnectionId(null)
                          }}
                          className="text-xs text-slate-500 hover:text-slate-700 cursor-pointer"
                        >
                          بازگشت به لیست
                        </button>
                      )}
                    </div>

                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
                      <div>
                        <label className="block font-bold text-slate-700 mb-1">
                          نام نمایشی اتصال <span className="text-red-500">*</span>
                        </label>
                        <input
                          type="text"
                          required
                          value={connForm.name}
                          onChange={(e) => setConnForm((p) => ({ ...p, name: e.target.value }))}
                          placeholder="مثلاً: سرور آمار سنیم استان"
                          className="w-full rounded-xl border border-slate-300 px-3 py-2 text-slate-800 focus:border-blue-500 focus:outline-hidden"
                        />
                      </div>

                      <div>
                        <label className="block font-bold text-slate-700 mb-1">
                          آدرس سرور (Host / IP / Instance) <span className="text-red-500">*</span>
                        </label>
                        <input
                          type="text"
                          required
                          dir="ltr"
                          value={connForm.serverAddress}
                          onChange={(e) => setConnForm((p) => ({ ...p, serverAddress: e.target.value }))}
                          placeholder="10.52.0.10 or SERVER\SQLEXPRESS"
                          className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                        />
                      </div>

                      <div>
                        <label className="block font-bold text-slate-700 mb-1">
                          نام پایگاه داده (Database) <span className="text-red-500">*</span>
                        </label>
                        <input
                          type="text"
                          required
                          dir="ltr"
                          value={connForm.databaseName}
                          onChange={(e) => setConnForm((p) => ({ ...p, databaseName: e.target.value }))}
                          placeholder="TaxCoreDB"
                          className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                        />
                      </div>

                      <div className="grid grid-cols-2 gap-2">
                        <div>
                          <label className="block font-bold text-slate-700 mb-1">پورت</label>
                          <input
                            type="number"
                            min={1}
                            max={65535}
                            dir="ltr"
                            value={connForm.port ?? ''}
                            onChange={(e) =>
                              setConnForm((p) => ({
                                ...p,
                                port: e.target.value ? Number(e.target.value) : null,
                              }))
                            }
                            placeholder="پیش‌فرض (اختیاری: 1433)"
                            className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                          />
                        </div>
                        <div>
                          <label className="block font-bold text-slate-700 mb-1">Timeout (ثانیه)</label>
                          <input
                            type="number"
                            min={5}
                            max={60}
                            dir="ltr"
                            value={connForm.connectionTimeoutSeconds}
                            onChange={(e) =>
                              setConnForm((p) => ({
                                ...p,
                                connectionTimeoutSeconds: Number(e.target.value) || 15,
                              }))
                            }
                            className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                          />
                        </div>
                      </div>

                      <div>
                        <label className="block font-bold text-slate-700 mb-1">نوع احراز هویت</label>
                        <select
                          value={connForm.authType}
                          onChange={(e) =>
                            setConnForm((p) => ({ ...p, authType: e.target.value as SqlAuthType }))
                          }
                          className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 font-semibold text-slate-800 focus:border-blue-500 focus:outline-hidden"
                        >
                          <option value="SqlAuth">SQL Server Authentication (نام کاربری و رمز)</option>
                          <option value="WindowsAuth">Windows Authentication (احراز هویت ویندوز)</option>
                        </select>
                      </div>

                      {connForm.authType === 'SqlAuth' && (
                        <>
                          <div>
                            <label className="block font-bold text-slate-700 mb-1">
                              نام کاربری <span className="text-red-500">*</span>
                            </label>
                            <input
                              type="text"
                              required
                              dir="ltr"
                              value={connForm.username || ''}
                              onChange={(e) => setConnForm((p) => ({ ...p, username: e.target.value }))}
                              placeholder="readonly_report_user"
                              className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                            />
                          </div>
                          <div>
                            <label className="block font-bold text-slate-700 mb-1">
                              رمز عبور {editingConnectionId ? '(اختیاری - برای تغییر)' : ''}
                            </label>
                            <input
                              type="password"
                              dir="ltr"
                              value={connForm.password || ''}
                              onChange={(e) => setConnForm((p) => ({ ...p, password: e.target.value }))}
                              placeholder={editingConnectionId ? '•••••••• (بدون تغییر)' : 'رمز عبور SQL'}
                              className="w-full rounded-xl border border-slate-300 px-3 py-2 font-mono text-slate-800 focus:border-blue-500 focus:outline-hidden"
                            />
                          </div>
                        </>
                      )}

                      <div className="sm:col-span-2 flex flex-wrap items-center gap-5 pt-1">
                        <label className="inline-flex items-center gap-2 cursor-pointer text-slate-700 font-medium">
                          <input
                            type="checkbox"
                            checked={connForm.encryptConnection}
                            onChange={(e) =>
                              setConnForm((p) => ({ ...p, encryptConnection: e.target.checked }))
                            }
                            className="h-4 w-4 rounded border-slate-300 text-blue-600"
                          />
                          <span>رمزنگاری ارتباط (Encrypt)</span>
                        </label>
                        <label className="inline-flex items-center gap-2 cursor-pointer text-slate-700 font-medium">
                          <input
                            type="checkbox"
                            checked={connForm.trustServerCertificate}
                            onChange={(e) =>
                              setConnForm((p) => ({ ...p, trustServerCertificate: e.target.checked }))
                            }
                            className="h-4 w-4 rounded border-slate-300 text-blue-600"
                          />
                          <span>اعتماد به گواهی سرور داخلی (TrustServerCertificate)</span>
                        </label>
                      </div>
                    </div>

                    <div className="flex flex-wrap items-center justify-end gap-2 pt-2 border-t border-slate-100">
                      <button
                        type="button"
                        onClick={handleTestConnection}
                        disabled={isTestingConn || !connForm.serverAddress || !connForm.databaseName}
                        className="inline-flex items-center gap-1.5 rounded-xl border border-blue-200 bg-blue-50 px-4 py-2 text-xs font-bold text-blue-700 hover:bg-blue-100 disabled:opacity-50 cursor-pointer"
                      >
                        {isTestingConn ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <PlugZap className="h-3.5 w-3.5" />
                        )}
                        <span>تست برقراری اتصال</span>
                      </button>
                      <button
                        type="submit"
                        disabled={isSavingConn}
                        className="inline-flex items-center gap-1.5 rounded-xl bg-blue-600 px-5 py-2 text-xs font-bold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
                      >
                        {isSavingConn && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                        <span>{editingConnectionId ? 'ذخیره تغییرات اتصال' : 'ذخیره و اتصال'}</span>
                      </button>
                    </div>
                  </form>
                )}

                {testResult && (
                  <div
                    className={`flex items-start gap-2.5 rounded-xl p-3 text-xs border ${
                      testResult.success
                        ? 'bg-emerald-50 text-emerald-800 border-emerald-200'
                        : 'bg-rose-50 text-rose-800 border-rose-200'
                    }`}
                  >
                    {testResult.success ? (
                      <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5 text-emerald-600" />
                    ) : (
                      <AlertCircle className="h-4 w-4 shrink-0 mt-0.5 text-rose-600" />
                    )}
                    <div className="space-y-0.5">
                      <div className="font-bold">{testResult.message}</div>
                      {testResult.success && (
                        <div className="text-[11px] opacity-80 font-mono" dir="ltr">
                          {testResult.serverVersion} ({testResult.latencyMs} ms)
                        </div>
                      )}
                    </div>
                  </div>
                )}
              </div>

              {/* Tables & Views Browser OR Admin Custom SELECT Query */}
              {selectedConnectionId && !showConnForm && (
                <div className="space-y-3">
                  {isAdmin && (
                    <div className="flex items-center gap-2 border-b border-slate-200 pb-2 text-xs">
                      <button
                        type="button"
                        onClick={() => setQueryMode('TableOrView')}
                        className={`inline-flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold transition-colors cursor-pointer ${
                          queryMode === 'TableOrView'
                            ? 'bg-blue-600 text-white shadow-xs'
                            : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                        }`}
                      >
                        <Table className="h-3.5 w-3.5" />
                        <span>انتخاب جدول یا نما (Table / View)</span>
                      </button>
                      <button
                        type="button"
                        onClick={() => setQueryMode('CustomSelect')}
                        className={`inline-flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold transition-colors cursor-pointer ${
                          queryMode === 'CustomSelect'
                            ? 'bg-indigo-600 text-white shadow-xs'
                            : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                        }`}
                      >
                        <Code2 className="h-3.5 w-3.5" />
                        <span>کوئری سفارشی SELECT (ویژه مدیر)</span>
                      </button>
                    </div>
                  )}

                  {queryMode === 'CustomSelect' && isAdmin ? (
                    <div className="rounded-xl border border-indigo-200 bg-indigo-50/30 p-4 space-y-3">
                      <div className="flex items-center justify-between">
                        <span className="text-xs font-bold text-indigo-950 flex items-center gap-1.5">
                          <Code2 className="h-4 w-4 text-indigo-600" />
                          <span>کوئری خواندنی SQL (فقط SELECT / WITH)</span>
                        </span>
                        <span className="text-[10px] text-indigo-700 font-medium">
                          ستون‌ها باید نام یکتا (AS Alias) داشته باشند؛ بدون ORDER BY پایه
                        </span>
                      </div>
                      <textarea
                        rows={7}
                        dir="ltr"
                        value={customSqlQuery}
                        onChange={(e) => setCustomSqlQuery(e.target.value)}
                        placeholder={`SELECT\n  e.PersonnelNumber,\n  e.FirstName,\n  e.LastName,\n  e.ServiceUnit\nFROM dbo.Employees e`}
                        className="w-full rounded-xl border border-slate-300 bg-slate-900 text-emerald-300 font-mono text-xs p-3.5 focus:border-indigo-500 focus:outline-hidden"
                      />
                    </div>
                  ) : (
                    <>
                      <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="relative flex-1 min-w-[220px]">
                      <Search className="absolute right-3 top-2.5 h-4 w-4 text-slate-400" />
                      <input
                        type="text"
                        value={objectSearch}
                        onChange={(e) => setObjectSearch(e.target.value)}
                        placeholder="جستجوی نام جدول یا نما (Table / View)..."
                        className="w-full rounded-xl border border-slate-300 py-2 pr-9 pl-3 text-xs text-slate-700 focus:border-blue-500 focus:outline-hidden"
                      />
                    </div>

                    <div className="flex items-center gap-1.5 text-xs">
                      {(['ALL', 'TABLE', 'VIEW'] as const).map((t) => (
                        <button
                          key={t}
                          type="button"
                          onClick={() => setObjectTypeFilter(t)}
                          className={`px-3 py-1.5 rounded-lg font-bold transition-colors cursor-pointer ${
                            objectTypeFilter === t
                              ? 'bg-blue-600 text-white'
                              : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                          }`}
                        >
                          {t === 'ALL' ? 'همه' : t === 'TABLE' ? 'جداول' : 'نماها (Views)'}
                        </button>
                      ))}
                    </div>
                  </div>

                  <div className="max-h-[290px] overflow-y-auto rounded-xl border border-slate-200 bg-white">
                    {loadingObjects ? (
                      <div className="flex items-center justify-center gap-2 py-12 text-xs font-bold text-slate-500">
                        <Loader2 className="h-5 w-5 animate-spin text-blue-600" />
                        <span>در حال دریافت فهرست جداول و نماها از SQL Server...</span>
                      </div>
                    ) : filteredObjects.length === 0 ? (
                      <div className="py-12 text-center text-xs text-slate-400">
                        جدول یا نمایی در این پایگاه داده یافت نشد.
                      </div>
                    ) : (
                      <table className="w-full text-right text-xs">
                        <thead className="sticky top-0 bg-slate-50 border-b border-slate-200 text-slate-600">
                          <tr>
                            <th className="px-4 py-2.5">نام جدول / نما</th>
                            <th className="px-4 py-2.5 w-28 text-center">نوع</th>
                            <th className="px-4 py-2.5 w-32 text-center">تعداد تخمینی</th>
                            <th className="px-4 py-2.5 w-28 text-center">انتخاب</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-100">
                          {filteredObjects.map((obj) => {
                            const isSelected =
                              selectedObject?.schemaName === obj.schemaName &&
                              selectedObject?.objectName === obj.objectName
                            return (
                              <tr
                                key={obj.fullName}
                                onClick={() => setSelectedObject(obj)}
                                className={`cursor-pointer transition-colors ${
                                  isSelected ? 'bg-blue-50/80' : 'hover:bg-slate-50'
                                }`}
                              >
                                <td className="px-4 py-2.5 font-mono font-bold text-slate-800" dir="ltr">
                                  {obj.fullName}
                                </td>
                                <td className="px-4 py-2.5 text-center">
                                  <span
                                    className={`inline-block rounded-full px-2 py-0.5 text-[10px] font-bold ${
                                      obj.objectType === 'VIEW'
                                        ? 'bg-indigo-50 text-indigo-700 border border-indigo-200'
                                        : 'bg-sky-50 text-sky-700 border border-sky-200'
                                    }`}
                                  >
                                    {obj.objectType === 'VIEW' ? 'نما (View)' : 'جدول (Table)'}
                                  </span>
                                </td>
                                <td className="px-4 py-2.5 text-center font-mono text-slate-600">
                                  {obj.estimatedRowCount !== null && obj.estimatedRowCount !== undefined
                                    ? toPersianDigits(obj.estimatedRowCount.toLocaleString('en-US'))
                                    : '-'}
                                </td>
                                <td className="px-4 py-2.5 text-center">
                                  <button
                                    type="button"
                                    disabled={isInspecting}
                                    onClick={(e) => {
                                      e.stopPropagation()
                                      setSelectedObject(obj)
                                      handleInspectSelectedObject(obj)
                                    }}
                                    className="rounded-lg bg-blue-600 px-3 py-1 text-[11px] font-bold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
                                  >
                                    {isInspecting && isSelected ? 'در حال بررسی...' : 'انتخاب و پیش‌نمایش'}
                                  </button>
                                </td>
                              </tr>
                            )
                          })}
                        </tbody>
                      </table>
                    )}
                  </div>
                    </>
                  )}
                </div>
              )}
            </div>
          )}

          {/* STEP 2: Configure & Preview */}
          {step === 2 && inspection && (
            <div className="space-y-6">
              {/* Source Info Bar */}
              <div className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-blue-100 bg-blue-50/50 p-4">
                <div className="flex items-center gap-3">
                  <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-600 text-white shadow-xs">
                    <Database className="h-5 w-5" />
                  </div>
                  <div>
                    <h4 className="text-sm font-bold text-slate-800">
                      {inspection.connectionName} —{' '}
                      <span className="font-mono" dir="ltr">
                        {inspection.objectType === 'QUERY'
                          ? 'کوئری سفارشی SELECT'
                          : `[${inspection.schemaName}].[{inspection.objectName}]`}
                      </span>
                    </h4>
                    <p className="text-xs text-slate-500">
                      نوع منبع:{' '}
                      {inspection.objectType === 'QUERY'
                        ? 'کوئری سفارشی (Read-Only)'
                        : inspection.objectType === 'VIEW'
                        ? 'نما (View)'
                        : 'جدول (Table)'}{' '}
                      | تعداد ستون‌ها: {toPersianDigits(columns.length)} ستون | رکورد تخمینی:{' '}
                      {toPersianDigits(inspection.totalEstimatedRows.toLocaleString('en-US'))}
                    </p>
                  </div>
                </div>
              </div>

              {/* Sub-tabs */}
              <div className="flex items-center gap-2 border-b border-slate-200">
                <button
                  type="button"
                  onClick={() => setStep2SubTab('general')}
                  className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-xs font-bold transition-colors cursor-pointer ${
                    step2SubTab === 'general'
                      ? 'border-blue-600 text-blue-700'
                      : 'border-transparent text-slate-500 hover:text-slate-800'
                  }`}
                >
                  <SlidersHorizontal className="h-4 w-4" />
                  <span>مشخصات و فیلترهای گزارش</span>
                </button>
                <button
                  type="button"
                  onClick={() => setStep2SubTab('columns')}
                  className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-xs font-bold transition-colors cursor-pointer ${
                    step2SubTab === 'columns'
                      ? 'border-blue-600 text-blue-700'
                      : 'border-transparent text-slate-500 hover:text-slate-800'
                  }`}
                >
                  <ListOrdered className="h-4 w-4" />
                  <span>ترتیب و تنظیم ستون‌ها (جابجایی با ↑ و ↓)</span>
                  <span className="rounded-full bg-blue-100 px-2 py-0.5 text-[10px] text-blue-800">
                    {toPersianDigits(columns.filter((c) => c.isVisible).length)} از {toPersianDigits(columns.length)}
                  </span>
                </button>
              </div>

              {step2SubTab === 'general' && (
                <div className="space-y-6">
                  <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">
                        عنوان گزارش در سامانه <span className="text-red-500">*</span>
                      </label>
                      <input
                        type="text"
                        value={reportTitle}
                        onChange={(e) => setReportTitle(e.target.value)}
                        className="w-full rounded-xl border border-slate-300 px-3.5 py-2 text-sm text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      />
                    </div>
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">
                        کد سیستمی گزارش (انگلیسی) <span className="text-red-500">*</span>
                      </label>
                      <input
                        type="text"
                        value={reportCode}
                        onChange={(e) => setReportCode(e.target.value.toUpperCase())}
                        dir="ltr"
                        className="w-full rounded-xl border border-slate-300 px-3.5 py-2 font-mono text-sm text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      />
                    </div>
                    <div className="sm:col-span-2">
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">شرح کاربردی گزارش (اختیاری)</label>
                      <input
                        type="text"
                        value={reportDescription}
                        onChange={(e) => setReportDescription(e.target.value)}
                        placeholder="توضیح مختصر درباره محتوا و مخاطبان گزارش..."
                        className="w-full rounded-xl border border-slate-300 px-3.5 py-2 text-sm text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      />
                    </div>
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">
                        حوزه و دسته‌بندی موضوعی گزارش <span className="text-red-500">*</span>
                      </label>
                      <select
                        value={selectedCategory ?? ''}
                        onChange={(e) => setSelectedCategory(e.target.value ? Number(e.target.value) : null)}
                        className="w-full rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-bold text-slate-800 focus:border-blue-500 focus:outline-hidden"
                        required
                      >
                        <option value="" disabled>-- انتخاب دسته‌بندی الزامی است --</option>
                        {categories.map((c) => (
                          <option key={c.id} value={c.id}>
                            {c.title}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700 flex items-center gap-1.5">
                        <Clock className="w-3.5 h-3.5 text-amber-600" />
                        <span>دوره اعتبار گزارش (TTL)</span>
                      </label>
                      <select
                        value={validityDays ?? ''}
                        onChange={(e) => setValidityDays(e.target.value ? Number(e.target.value) : null)}
                        className="w-full rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-medium text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      >
                        <option value="">نامحدود / بدون انقضا</option>
                        <option value="7">۷ روز (۱ هفته)</option>
                        <option value="30">۳۰ روز (۱ ماه)</option>
                        <option value="90">۹۰ روز (۳ ماه)</option>
                        <option value="180">۱۸۰ روز (۶ ماه)</option>
                        <option value="365">۳۶۵ روز (۱ سال)</option>
                      </select>
                    </div>

                    {/* Default Sort Field */}
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">ستون مرتب‌سازی پیش‌فرض</label>
                      <select
                        value={defaultSortField}
                        onChange={(e) => setDefaultSortField(e.target.value)}
                        className="w-full rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-medium text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      >
                        <option value="">ترتیب پیش‌فرض SQL Server</option>
                        {columns.map((c) => (
                          <option key={c.fieldName} value={c.fieldName}>
                            {c.persianLabel} ({c.originalHeader})
                          </option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label className="mb-1.5 block text-xs font-bold text-slate-700">جهت مرتب‌سازی پیش‌فرض</label>
                      <select
                        value={defaultSortDescending ? 'desc' : 'asc'}
                        onChange={(e) => setDefaultSortDescending(e.target.value === 'desc')}
                        className="w-full rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-xs font-medium text-slate-800 focus:border-blue-500 focus:outline-hidden"
                      >
                        <option value="desc">نزولی (بیشترین به کمترین)</option>
                        <option value="asc">صعودی (کمترین به بیشترین)</option>
                      </select>
                    </div>

                    {/* Role Restriction */}
                    <div className="sm:col-span-2 rounded-xl border border-slate-200 bg-slate-50/70 p-3.5 space-y-2.5">
                      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                        <label className="text-xs font-bold text-slate-800 flex items-center gap-1.5">
                          <Shield className="w-4 h-4 text-amber-600" />
                          <span>سطح دسترسی و نقش‌های مجاز</span>
                        </label>
                        <div className="flex items-center gap-3">
                          <label className="text-[11px] text-slate-700 flex items-center gap-1.5 cursor-pointer font-medium">
                            <input
                              type="radio"
                              name="sqlRoleRestriction"
                              checked={!isRoleRestricted}
                              onChange={() => setIsRoleRestricted(false)}
                              className="text-blue-600"
                            />
                            <span>عمومی (همه کاربران مجاز کاتالوگ)</span>
                          </label>
                          <label className="text-[11px] text-slate-700 flex items-center gap-1.5 cursor-pointer font-medium">
                            <input
                              type="radio"
                              name="sqlRoleRestriction"
                              checked={isRoleRestricted}
                              onChange={() => setIsRoleRestricted(true)}
                              className="text-blue-600"
                            />
                            <span>محدود به نقش‌های منتخب</span>
                          </label>
                        </div>
                      </div>
                      {isRoleRestricted && (
                        <div className="pt-2 border-t border-slate-200/80 flex flex-wrap gap-1.5">
                          {organizationalRoles.map((r) => {
                            const isSelected = selectedRoles.some((sr) => sr.toLowerCase() === r.key.toLowerCase())
                            return (
                              <button
                                key={r.key}
                                type="button"
                                onClick={() => setSelectedRoles((prev) => toggleRoleSelection(prev, r.key))}
                                className={`rounded-lg px-2.5 py-1 text-[11px] font-bold border transition-all cursor-pointer ${
                                  isSelected
                                    ? 'bg-blue-600 text-white border-blue-700'
                                    : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
                                }`}
                              >
                                {r.label}
                              </button>
                            )
                          })}
                        </div>
                      )}
                    </div>

                    {/* Office Row-Level Scoping Column */}
                    <div className="sm:col-span-2 rounded-xl border border-slate-200 bg-slate-50/70 p-3.5">
                      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                        <div>
                          <label className="text-xs font-bold text-slate-800 flex items-center gap-1.5">
                            <Building2 className="w-4 h-4 text-blue-600" />
                            <span>محدودسازی سطری بر اساس اداره کاربر (اختیاری)</span>
                          </label>
                          <p className="text-[11px] text-slate-500 mt-0.5">
                            در صورت انتخاب ستون اداره/واحد، کاربران غیرمدیر صرفاً رکوردهای ادارات مجاز خود را مشاهده خواهند کرد.
                          </p>
                        </div>
                        <select
                          value={officeScopeColumnName}
                          onChange={(e) => setOfficeScopeColumnName(e.target.value)}
                          className="sm:w-64 rounded-xl border border-slate-300 bg-white px-3 py-2 text-xs font-semibold text-slate-700"
                        >
                          <option value="">بدون محدودیت اداره (سراسری)</option>
                          {columns.map((c) => (
                            <option key={c.fieldName} value={c.fieldName}>
                              {c.persianLabel} ({c.originalHeader})
                            </option>
                          ))}
                        </select>
                      </div>
                    </div>
                  </div>

                  {/* Admin Row-Level Modification Policy */}
                  {isAdmin && (
                    <SqlRowEditPolicyEditor
                      queryMode={inspection.queryMode}
                      objectType={inspection.objectType}
                      columns={columns}
                      onColumnsChange={setColumns}
                      policy={rowEditPolicy}
                      onPolicyChange={setRowEditPolicy}
                      accentColor="blue"
                    />
                  )}

                  {/* View & Tabs Configuration */}
                  <ReportViewSettingsEditor
                    value={viewSettings}
                    onChange={setViewSettings}
                    sourceKind="SqlServer"
                    accentColor="blue"
                    columns={columns}
                  />

                  {/* Base Pre-Filters (WHERE) */}
                  <BaseFiltersEditor
                    columns={columns}
                    filters={baseFilters}
                    onChange={setBaseFilters}
                    accentColor="blue"
                  />

                  {/* Quick Filters */}
                  <div className="rounded-xl border border-slate-200 bg-slate-50/50 p-4">
                    <div className="mb-2 flex items-center justify-between">
                      <div className="flex items-center gap-2">
                        <Filter className="h-4 w-4 text-blue-600" />
                        <h4 className="text-xs font-bold text-slate-700">ستون‌های فیلتر سریع (Quick Filters)</h4>
                      </div>
                    </div>
                    <div className="flex flex-wrap gap-2 pt-1">
                      {columns.slice(0, 20).map((col) => {
                        const isSelected = quickFilterColumns.includes(col.fieldName)
                        return (
                          <button
                            key={col.fieldName}
                            type="button"
                            onClick={() => handleToggleQuickFilter(col.fieldName)}
                            className={`flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs transition-colors cursor-pointer ${
                              isSelected
                                ? 'bg-blue-600 font-semibold text-white'
                                : 'border border-slate-200 bg-white text-slate-600 hover:border-slate-300'
                            }`}
                          >
                            <span>{col.persianLabel}</span>
                            {isSelected && <CheckCircle2 className="h-3 w-3" />}
                          </button>
                        )
                      })}
                    </div>
                  </div>

                  {/* Sample Data Preview */}
                  <div>
                    <div className="mb-2 flex items-center justify-between">
                      <div className="flex items-center gap-2">
                        <Table className="h-4 w-4 text-slate-600" />
                        <h4 className="text-xs font-bold text-slate-700">
                          پیش‌نمایش رکوردهای اول از SQL Server
                        </h4>
                      </div>
                      <button
                        type="button"
                        onClick={() => setStep2SubTab('columns')}
                        className="flex items-center gap-1 text-[11px] font-semibold text-blue-600 hover:underline cursor-pointer"
                      >
                        <ListOrdered className="h-3.5 w-3.5" />
                        <span>تنظیم ستون‌ها ({toPersianDigits(columns.length)})</span>
                      </button>
                    </div>

                    <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
                      <table className="w-full text-right text-xs">
                        <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
                          <tr>
                            <th className="px-3 py-2.5 font-bold">#</th>
                            {columns.slice(0, 10).map((col) => (
                              <th key={col.fieldName} className="px-3 py-2.5 font-bold whitespace-nowrap">
                                <div>{col.persianLabel}</div>
                                <div className="mt-0.5">{getTypeBadge(col.dataType)}</div>
                              </th>
                            ))}
                            {columns.length > 10 && (
                              <th className="px-3 py-2.5 text-center text-slate-400">
                                +{toPersianDigits(columns.length - 10)} ستون دیگر...
                              </th>
                            )}
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-100 text-slate-700">
                          {inspection.sampleRows.slice(0, 5).map((row, idx) => (
                            <tr key={idx} className="hover:bg-slate-50/50">
                              <td className="px-3 py-2 text-slate-400">{toPersianDigits(idx + 1)}</td>
                              {columns.slice(0, 10).map((col) => (
                                <td key={col.fieldName} className="px-3 py-2 whitespace-nowrap font-mono text-[11px]">
                                  {row[col.fieldName] !== null && row[col.fieldName] !== undefined
                                    ? String(row[col.fieldName])
                                    : '-'}
                                </td>
                              ))}
                              {columns.length > 10 && (
                                <td className="px-3 py-2 text-center text-slate-400">...</td>
                              )}
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </div>
                </div>
              )}

              {step2SubTab === 'columns' && (
                <div className="space-y-4">
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div className="relative flex-1 min-w-[240px]">
                      <Search className="absolute right-3 top-2.5 h-4 w-4 text-slate-400" />
                      <input
                        type="text"
                        value={columnSearchQuery}
                        onChange={(e) => setColumnSearchQuery(e.target.value)}
                        placeholder="جستجوی ستون..."
                        className="w-full rounded-xl border border-slate-300 py-2 pr-9 pl-4 text-xs text-slate-700 focus:border-blue-500 focus:outline-hidden"
                      />
                    </div>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        onClick={() => setColumns((p) => p.map((c) => ({ ...c, isVisible: true })))}
                        className="flex items-center gap-1 rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-xs text-slate-600 hover:bg-slate-50 cursor-pointer"
                      >
                        <Eye className="h-3.5 w-3.5 text-blue-600" />
                        <span>نمایش همه</span>
                      </button>
                      <button
                        type="button"
                        onClick={() => setColumns((p) => p.map((c) => ({ ...c, isVisible: false })))}
                        className="flex items-center gap-1 rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-xs text-slate-600 hover:bg-slate-50 cursor-pointer"
                      >
                        <EyeOff className="h-3.5 w-3.5 text-slate-400" />
                        <span>عدم نمایش همه</span>
                      </button>
                    </div>
                  </div>

                  <div className="max-h-[380px] overflow-y-auto rounded-xl border border-slate-200 bg-white">
                    <table className="w-full text-right text-xs">
                      <thead className="sticky top-0 z-10 border-b border-slate-200 bg-slate-50 text-slate-600">
                        <tr>
                          <th className="w-12 px-3 py-2.5 text-center">ترتیب</th>
                          <th className="w-14 px-3 py-2.5 text-center">نمایش</th>
                          {isAdmin && inspection.objectType === 'TABLE' && rowEditPolicy.enabled && (
                            <th className="w-20 px-3 py-2.5 text-center">قابل ویرایش</th>
                          )}
                          <th className="px-3 py-2.5">عنوان ستون در گزارش</th>
                          <th className="px-3 py-2.5">نام ستون در SQL</th>
                          <th className="w-36 px-3 py-2.5">نوع قالب‌بندی</th>
                          <th className="w-24 px-3 py-2.5 text-center">جابجایی</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-slate-100 text-slate-700">
                        {columns
                          .filter((c) => {
                            if (!columnSearchQuery.trim()) return true
                            const q = columnSearchQuery.toLowerCase()
                            return (
                              c.persianLabel.toLowerCase().includes(q) ||
                              c.originalHeader.toLowerCase().includes(q)
                            )
                          })
                          .map((col) => {
                            const actualIdx = columns.findIndex((c) => c.fieldName === col.fieldName)
                            return (
                              <tr key={col.fieldName} className={!col.isVisible ? 'bg-slate-50/50 opacity-60' : ''}>
                                <td className="px-3 py-2 text-center font-mono text-[11px] text-slate-400">
                                  {toPersianDigits(actualIdx + 1)}
                                </td>
                                <td className="px-3 py-2 text-center">
                                  <input
                                    type="checkbox"
                                    checked={col.isVisible}
                                    onChange={() => handleToggleColumnVisibility(col.fieldName)}
                                    className="h-4 w-4 rounded border-slate-300 text-blue-600 cursor-pointer"
                                  />
                                </td>
                                {isAdmin && inspection.objectType === 'TABLE' && rowEditPolicy.enabled && (
                                  <td className="px-3 py-2 text-center">
                                    <input
                                      type="checkbox"
                                      checked={!col.isPrimaryKey && !isColumnReadOnlyInSql(col) && Boolean(col.isEditable)}
                                      disabled={Boolean(col.isPrimaryKey || isColumnReadOnlyInSql(col))}
                                      onChange={() =>
                                        setColumns((prev) =>
                                          prev.map((c) =>
                                            c.fieldName === col.fieldName ? { ...c, isEditable: !c.isEditable } : c
                                          )
                                        )
                                      }
                                      className="h-4 w-4 rounded border-slate-300 text-emerald-600 cursor-pointer disabled:opacity-40"
                                      title={col.isPrimaryKey ? 'ستون کلید اصلی قفل است' : 'اجازه ویرایش مقدار این ستون'}
                                    />
                                  </td>
                                )}
                                <td className="px-3 py-2">
                                  <input
                                    type="text"
                                    value={col.persianLabel}
                                    onChange={(e) => handleColumnLabelChange(col.fieldName, e.target.value)}
                                    className="w-full rounded-lg border border-transparent px-2 py-1 text-xs font-semibold text-slate-800 hover:border-slate-300 focus:border-blue-500 focus:bg-white focus:outline-hidden"
                                  />
                                </td>
                                <td className="px-3 py-2 font-mono text-[11px] text-slate-500" dir="ltr">
                                  {col.originalHeader}
                                </td>
                                <td className="px-3 py-2">
                                  <select
                                    value={col.dataType}
                                    onChange={(e) =>
                                      handleColumnTypeChange(col.fieldName, e.target.value as CustomDatasetDataType)
                                    }
                                    className="w-full rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs text-slate-700"
                                  >
                                    <option value="currency">مبلغ ریالی</option>
                                    <option value="year">سال (بدون کاما)</option>
                                    <option value="id">شناسه / کد</option>
                                    <option value="number">عددی</option>
                                    <option value="badge">برچسب وضعیت</option>
                                    <option value="date">تاریخ شمسی</option>
                                    <option value="string">متن</option>
                                  </select>
                                </td>
                                <td className="px-3 py-2 text-center">
                                  <div className="flex items-center justify-center gap-1">
                                    <button
                                      type="button"
                                      disabled={actualIdx === 0}
                                      onClick={() => handleMoveColumn(actualIdx, 'up')}
                                      className="rounded p-1 text-slate-400 hover:bg-blue-50 hover:text-blue-700 disabled:opacity-20 cursor-pointer"
                                    >
                                      <ArrowUp className="h-4 w-4" />
                                    </button>
                                    <button
                                      type="button"
                                      disabled={actualIdx === columns.length - 1}
                                      onClick={() => handleMoveColumn(actualIdx, 'down')}
                                      className="rounded p-1 text-slate-400 hover:bg-blue-50 hover:text-blue-700 disabled:opacity-20 cursor-pointer"
                                    >
                                      <ArrowDown className="h-4 w-4" />
                                    </button>
                                  </div>
                                </td>
                              </tr>
                            )
                          })}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}
            </div>
          )}

          {/* STEP 3: Success */}
          {step === 3 && createdReport && (
            <div className="flex flex-col items-center justify-center py-10 text-center">
              <div className="mb-4 flex h-20 w-20 items-center justify-center rounded-3xl bg-blue-100 text-blue-600 shadow-md">
                <CheckCircle2 className="h-10 w-10" />
              </div>
              <h3 className="mb-2 text-xl font-bold text-slate-800">گزارش زنده SQL Server با موفقیت ایجاد شد!</h3>
              <p className="mb-6 max-w-md text-sm text-slate-500">
                گزارش <span className="font-bold text-slate-700">«{createdReport.title}»</span> با کد{' '}
                <span className="font-mono font-bold text-blue-700">{createdReport.code}</span> آماده اجرا و نمایش در جدول است.
              </p>

              <div className="flex flex-wrap items-center justify-center gap-3">
                <button
                  type="button"
                  onClick={() => {
                    onClose()
                    router.push(`/reporting/standard/${createdReport.code}`)
                  }}
                  className="flex items-center gap-2 rounded-xl bg-blue-600 px-6 py-2.5 text-sm font-semibold text-white shadow-sm hover:bg-blue-700 transition-colors cursor-pointer"
                >
                  <Eye className="h-4 w-4" />
                  <span>مشاهده و اجرای گزارش در جدول</span>
                </button>
                <button
                  type="button"
                  onClick={() => {
                    onClose()
                    if (onOpenTweakStudio) onOpenTweakStudio(createdReport.code)
                  }}
                  className="flex items-center gap-2 rounded-xl border border-slate-300 bg-white px-5 py-2.5 text-sm font-semibold text-slate-700 hover:bg-slate-50 transition-colors cursor-pointer"
                >
                  <SlidersHorizontal className="h-4 w-4 text-blue-600" />
                  <span>سفارشی‌سازی ستون‌ها</span>
                </button>
              </div>
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="flex items-center justify-between border-t border-slate-100 bg-slate-50/50 px-6 py-4">
          {step === 1 && (
            <>
              <button
                type="button"
                onClick={onClose}
                className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-600 hover:bg-slate-50 cursor-pointer"
              >
                انصراف
              </button>
              <button
                type="button"
                disabled={
                  isInspecting ||
                  showConnForm ||
                  (queryMode === 'CustomSelect' ? !customSqlQuery.trim() : !selectedObject)
                }
                onClick={() => handleInspectSelectedObject()}
                className="flex items-center gap-2 rounded-xl bg-blue-600 px-5 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
              >
                {isInspecting ? (
                  <>
                    <Loader2 className="h-4 w-4 animate-spin" />
                    <span>در حال بررسی ساختار...</span>
                  </>
                ) : (
                  <>
                    <span>بررسی ساختار و ادامه</span>
                    <ArrowLeft className="h-4 w-4" />
                  </>
                )}
              </button>
            </>
          )}

          {step === 2 && (
            <>
              <button
                type="button"
                onClick={() => setStep(1)}
                disabled={isSubmitting}
                className="flex items-center gap-1.5 rounded-xl border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-600 hover:bg-slate-50 cursor-pointer"
              >
                <ArrowRight className="h-4 w-4" />
                <span>بازگشت</span>
              </button>
              <button
                type="button"
                onClick={handleCreateReport}
                disabled={isSubmitting || !reportTitle.trim() || !reportCode.trim()}
                className="flex items-center gap-2 rounded-xl bg-blue-600 px-6 py-2 text-sm font-semibold text-white hover:bg-blue-700 disabled:opacity-50 cursor-pointer"
              >
                {isSubmitting ? (
                  <>
                    <Loader2 className="h-4 w-4 animate-spin" />
                    <span>در حال ثبت گزارش زنده...</span>
                  </>
                ) : (
                  <>
                    <span>ایجاد و ثبت گزارش زنده</span>
                    <ArrowLeft className="h-4 w-4" />
                  </>
                )}
              </button>
            </>
          )}

          {step === 3 && (
            <div className="w-full text-left">
              <button
                type="button"
                onClick={onClose}
                className="rounded-xl bg-slate-800 px-5 py-2 text-sm font-semibold text-white hover:bg-slate-900 cursor-pointer"
              >
                بستن
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
