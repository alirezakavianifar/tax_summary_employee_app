'use client'

import React, { useEffect, useState } from 'react'
import {
  X,
  Copy,
  Check,
  Eye,
  EyeOff,
  FileText,
  Pencil,
  Trash2,
  Save,
  PlusCircle,
  Lock,
  Loader2,
  AlertCircle,
} from 'lucide-react'
import type { ReportColumnMetadata } from '@/types/reporting'
import type { SqlRowEditCapabilities } from '@/types/sqlServerReport'
import { toPersianDigits } from '@/lib/jalali'

export type RowDrawerMode = 'view' | 'edit' | 'create'

interface RowDetailDrawerProps {
  isOpen: boolean
  mode?: RowDrawerMode
  row: Record<string, any> | null
  rowNumber?: number
  columns: ReportColumnMetadata[]
  reportTitle?: string
  rowEditCapabilities?: SqlRowEditCapabilities | null
  onClose: () => void
  onModeChange?: (mode: RowDrawerMode) => void
  onUpdateRow?: (keyValues: Record<string, any>, changes: Record<string, any>) => Promise<Record<string, any> | void>
  onInsertRow?: (values: Record<string, any>) => Promise<void>
  onDeleteRow?: (keyValues: Record<string, any>) => Promise<void>
}

export function RowDetailDrawer({
  isOpen,
  mode = 'view',
  row,
  rowNumber,
  columns,
  reportTitle,
  rowEditCapabilities,
  onClose,
  onModeChange,
  onUpdateRow,
  onInsertRow,
  onDeleteRow,
}: RowDetailDrawerProps) {
  const [copiedField, setCopiedField] = useState<string | null>(null)
  const [copiedAll, setCopiedAll] = useState(false)
  const [draftValues, setDraftValues] = useState<Record<string, any>>({})
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [mutationError, setMutationError] = useState<string | null>(null)
  const [confirmDelete, setConfirmDelete] = useState(false)

  useEffect(() => {
    if (!isOpen) {
      setMutationError(null)
      setConfirmDelete(false)
      return
    }
    setMutationError(null)
    setConfirmDelete(false)

    if (mode === 'create') {
      const initial: Record<string, any> = {}
      columns.forEach((c) => {
        initial[c.fieldName] = ''
      })
      setDraftValues(initial)
    } else if (row) {
      const initial: Record<string, any> = {}
      columns.forEach((c) => {
        const val = row[c.fieldName]
        initial[c.fieldName] = val === null || val === undefined ? '' : String(val)
      })
      setDraftValues(initial)
    }
  }, [isOpen, mode, row, columns])

  if (!isOpen || (mode !== 'create' && !row)) return null

  const canUpdate = Boolean(rowEditCapabilities?.canUpdate && onUpdateRow)
  const canDelete = Boolean(rowEditCapabilities?.canDelete && onDeleteRow)
  const pkFields = rowEditCapabilities?.primaryKeyFields || []

  const formatRawDisplay = (val: any, col: ReportColumnMetadata): string => {
    if (val === null || val === undefined || val === '') return '-'
    const dt = col.dataType?.toLowerCase()
    if (dt === 'currency' || dt === 'number') {
      const n = typeof val === 'number' ? val : Number(val)
      if (Number.isFinite(n)) {
        if (dt === 'number' && (col.fieldName.toLowerCase().includes('year') || col.persianLabel.includes('سال'))) {
          return toPersianDigits(String(val))
        }
        return n.toLocaleString('fa-IR')
      }
    }
    if (dt === 'year' || dt === 'id' || dt === 'code') {
      return toPersianDigits(String(val))
    }
    return String(val)
  }

  const handleCopyField = async (fieldName: string, text: string) => {
    try {
      await navigator.clipboard.writeText(text)
      setCopiedField(fieldName)
      setTimeout(() => setCopiedField(null), 1500)
    } catch {
      // Ignore clipboard failures
    }
  }

  const handleCopyAll = async () => {
    if (!row) return
    const lines = columns.map((c) => `${c.persianLabel}: ${formatRawDisplay(row[c.fieldName], c)}`)
    try {
      await navigator.clipboard.writeText(lines.join('\n'))
      setCopiedAll(true)
      setTimeout(() => setCopiedAll(false), 1800)
    } catch {
      // Ignore clipboard failures
    }
  }

  const buildKeyValues = (): Record<string, any> | null => {
    if (!row || pkFields.length === 0) return null
    const keys: Record<string, any> = {}
    for (const pk of pkFields) {
      keys[pk] = row[pk]
    }
    return keys
  }

  const isFieldEditableInCurrentMode = (col: ReportColumnMetadata): boolean => {
    if (col.isIdentity || col.isComputed) return false
    if (mode === 'edit') {
      return Boolean(col.isEditable && !col.isPrimaryKey)
    }
    if (mode === 'create') {
      return Boolean(col.isEditable || col.isPrimaryKey)
    }
    return false
  }

  const handleSaveEdit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!row || !onUpdateRow) return
    const keyValues = buildKeyValues()
    if (!keyValues) {
      setMutationError('کلید اصلی این سطر در داده‌های گزارش یافت نشد.')
      return
    }

    const changes: Record<string, any> = {}
    for (const col of columns) {
      if (!isFieldEditableInCurrentMode(col)) continue
      const initialStr = row[col.fieldName] === null || row[col.fieldName] === undefined ? '' : String(row[col.fieldName])
      const nextStr = draftValues[col.fieldName] === null || draftValues[col.fieldName] === undefined ? '' : String(draftValues[col.fieldName])
      if (initialStr !== nextStr) {
        changes[col.fieldName] = nextStr === '' ? null : nextStr
      }
    }

    if (Object.keys(changes).length === 0) {
      setMutationError('هیچ تغییری در مقادیر سطر اعمال نشده است.')
      return
    }

    setIsSubmitting(true)
    setMutationError(null)
    try {
      await onUpdateRow(keyValues, changes)
      onModeChange?.('view')
    } catch (err: any) {
      setMutationError(err?.response?.data?.error || err?.message || 'خطا در ذخیره تغییرات سطر')
    } finally {
      setIsSubmitting(false)
    }
  }

  const handleSaveCreate = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!onInsertRow) return

    const payload: Record<string, any> = {}
    for (const col of columns) {
      if (!isFieldEditableInCurrentMode(col)) continue
      const valStr = draftValues[col.fieldName] === null || draftValues[col.fieldName] === undefined ? '' : String(draftValues[col.fieldName]).trim()
      if (valStr === '') {
        if (col.isNullable === false) {
          setMutationError(`وارد کردن مقدار برای فیلد الزامی «${col.persianLabel}» ضروری است.`)
          return
        }
        continue
      }
      payload[col.fieldName] = valStr
    }

    if (Object.keys(payload).length === 0) {
      setMutationError('حداقل یک فیلد برای ثبت سطر جدید وارد کنید.')
      return
    }

    setIsSubmitting(true)
    setMutationError(null)
    try {
      await onInsertRow(payload)
      onClose()
    } catch (err: any) {
      setMutationError(err?.response?.data?.error || err?.message || 'خطا در ثبت سطر جدید')
    } finally {
      setIsSubmitting(false)
    }
  }

  const handleConfirmDelete = async () => {
    if (!onDeleteRow) return
    const keyValues = buildKeyValues()
    if (!keyValues) {
      setMutationError('کلید اصلی این سطر در داده‌های گزارش یافت نشد.')
      return
    }

    setIsSubmitting(true)
    setMutationError(null)
    try {
      await onDeleteRow(keyValues)
      onClose()
    } catch (err: any) {
      setMutationError(err?.response?.data?.error || err?.message || 'خطا در حذف سطر')
    } finally {
      setIsSubmitting(false)
    }
  }

  const renderFieldInput = (col: ReportColumnMetadata) => {
    const val = draftValues[col.fieldName] ?? ''
    const sqlLower = col.sqlDataType?.toLowerCase()
    const dt = col.dataType?.toLowerCase()

    if (sqlLower === 'bit') {
      return (
        <select
          value={val}
          onChange={(e) => setDraftValues((p) => ({ ...p, [col.fieldName]: e.target.value }))}
          className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-semibold text-slate-800 focus:border-blue-500 focus:outline-hidden"
        >
          {col.isNullable !== false && <option value="">نامشخص (NULL)</option>}
          <option value="بله">بله</option>
          <option value="خیر">خیر</option>
        </select>
      )
    }

    if (dt === 'date') {
      return (
        <input
          type="text"
          dir="ltr"
          value={val}
          placeholder="1405/09/15"
          onChange={(e) => setDraftValues((p) => ({ ...p, [col.fieldName]: e.target.value }))}
          className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 font-mono text-xs text-slate-800 focus:border-blue-500 focus:outline-hidden"
        />
      )
    }

    if (dt === 'currency' || dt === 'number' || dt === 'year') {
      return (
        <input
          type="text"
          dir="ltr"
          inputMode="decimal"
          value={val}
          onChange={(e) => setDraftValues((p) => ({ ...p, [col.fieldName]: e.target.value }))}
          className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 font-mono text-xs text-slate-800 focus:border-blue-500 focus:outline-hidden"
        />
      )
    }

    if ((col.maxLength && col.maxLength > 150) || (typeof val === 'string' && val.length > 90)) {
      return (
        <textarea
          rows={2}
          maxLength={col.maxLength ?? undefined}
          value={val}
          dir="auto"
          onChange={(e) => setDraftValues((p) => ({ ...p, [col.fieldName]: e.target.value }))}
          className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs text-slate-800 focus:border-blue-500 focus:outline-hidden"
        />
      )
    }

    return (
      <input
        type="text"
        maxLength={col.maxLength ?? undefined}
        value={val}
        dir="auto"
        onChange={(e) => setDraftValues((p) => ({ ...p, [col.fieldName]: e.target.value }))}
        className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs text-slate-800 focus:border-blue-500 focus:outline-hidden"
      />
    )
  }

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/50 backdrop-blur-xs animate-in fade-in duration-150 no-print">
      <form
        onSubmit={mode === 'create' ? handleSaveCreate : mode === 'edit' ? handleSaveEdit : (e) => e.preventDefault()}
        className="flex h-full w-full max-w-2xl flex-col bg-white shadow-2xl ring-1 ring-slate-200 animate-in slide-in-from-left duration-200"
        dir="rtl"
      >
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-100 px-6 py-4 bg-slate-50/70">
          <div className="flex items-center gap-3 min-w-0">
            <div
              className={`flex h-10 w-10 items-center justify-center rounded-xl text-white shadow-xs shrink-0 ${
                mode === 'create' ? 'bg-blue-600' : mode === 'edit' ? 'bg-emerald-600' : 'bg-amber-600'
              }`}
            >
              {mode === 'create' ? (
                <PlusCircle className="h-5 w-5" />
              ) : mode === 'edit' ? (
                <Pencil className="h-5 w-5" />
              ) : (
                <FileText className="h-5 w-5" />
              )}
            </div>
            <div className="min-w-0">
              <h3 className="text-base font-bold text-slate-800 truncate">
                {mode === 'create'
                  ? 'افزودن سطر جدید در جدول SQL Server'
                  : mode === 'edit'
                  ? `ویرایش رکورد ${rowNumber ? `#${toPersianDigits(rowNumber)}` : ''}`
                  : `جزئیات کامل رکورد ${rowNumber ? `#${toPersianDigits(rowNumber)}` : ''}`}
              </h3>
              {reportTitle && (
                <p className="text-xs text-slate-500 truncate">{reportTitle}</p>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            {mode === 'view' && (
              <>
                {canUpdate && (
                  <button
                    type="button"
                    onClick={() => onModeChange?.('edit')}
                    className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-emerald-700 cursor-pointer shadow-xs"
                  >
                    <Pencil className="h-3.5 w-3.5" />
                    <span>ویرایش سطر</span>
                  </button>
                )}
                {canDelete && (
                  <button
                    type="button"
                    onClick={() => setConfirmDelete(true)}
                    className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50 px-3 py-1.5 text-xs font-bold text-rose-700 hover:bg-rose-100 cursor-pointer"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                    <span>حذف</span>
                  </button>
                )}
                <button
                  type="button"
                  onClick={handleCopyAll}
                  className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  {copiedAll ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
                  <span>{copiedAll ? 'کپی شد' : 'کپی'}</span>
                </button>
              </>
            )}
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 cursor-pointer"
            >
              <X className="h-5 w-5" />
            </button>
          </div>
        </div>

        {/* Delete Confirmation Banner */}
        {confirmDelete && mode === 'view' && (
          <div className="border-b border-rose-200 bg-rose-50 px-6 py-3 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2 text-xs font-bold text-rose-900">
              <AlertCircle className="h-4 w-4 text-rose-600 shrink-0" />
              <span>آیا از حذف دائمی این سطر در پایگاه داده SQL Server اطمینان دارید؟</span>
            </div>
            <div className="flex items-center gap-2">
              <button
                type="button"
                disabled={isSubmitting}
                onClick={() => setConfirmDelete(false)}
                className="rounded-lg border border-slate-300 bg-white px-3 py-1 text-xs font-semibold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                انصراف
              </button>
              <button
                type="button"
                disabled={isSubmitting}
                onClick={handleConfirmDelete}
                className="inline-flex items-center gap-1.5 rounded-lg bg-rose-600 px-3.5 py-1 text-xs font-bold text-white hover:bg-rose-700 disabled:opacity-50 cursor-pointer"
              >
                {isSubmitting && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                <span>تایید حذف نهایی</span>
              </button>
            </div>
          </div>
        )}

        {/* Body */}
        <div className="flex-1 overflow-y-auto p-6 space-y-4">
          {mutationError && (
            <div className="flex items-center gap-2.5 rounded-xl border border-rose-200 bg-rose-50 p-3.5 text-xs font-semibold text-rose-700">
              <AlertCircle className="h-4 w-4 shrink-0 text-rose-600" />
              <span>{mutationError}</span>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            {columns.map((col) => {
              const rawVal = row ? row[col.fieldName] : null
              const displayVal = formatRawDisplay(rawVal, col)
              const isHidden = col.isVisible === false
              const editableNow = isFieldEditableInCurrentMode(col)

              return (
                <div
                  key={col.fieldName}
                  className={`rounded-xl border p-3.5 transition-colors ${
                    editableNow
                      ? 'border-emerald-200 bg-emerald-50/20'
                      : isHidden
                      ? 'border-slate-200 bg-slate-50/70'
                      : 'border-slate-200 bg-white hover:border-amber-300'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2 mb-1.5">
                    <span className="text-[11px] font-bold text-slate-600 flex items-center gap-1">
                      {isHidden ? (
                        <span title="ستون مخفی در جدول">
                          <EyeOff className="h-3 w-3 text-slate-400" />
                        </span>
                      ) : (
                        <Eye className="h-3 w-3 text-amber-500" />
                      )}
                      <span>{col.persianLabel}</span>
                      {editableNow && col.isNullable === false && (
                        <span className="text-rose-500">*</span>
                      )}
                    </span>

                    {mode !== 'view' ? (
                      editableNow ? (
                        <span className="rounded bg-emerald-100 px-1.5 py-0.5 text-[9px] font-bold text-emerald-800">
                          قابل ویرایش
                        </span>
                      ) : (
                        <span className="inline-flex items-center gap-0.5 rounded bg-slate-100 px-1.5 py-0.5 text-[9px] font-bold text-slate-500">
                          <Lock className="h-2.5 w-2.5" />
                          <span>
                            {col.isIdentity
                              ? 'تولید خودکار'
                              : col.isPrimaryKey
                              ? 'کلید اصلی'
                              : 'قفل'}
                          </span>
                        </span>
                      )
                    ) : (
                      displayVal !== '-' && (
                        <button
                          type="button"
                          onClick={() => handleCopyField(col.fieldName, String(rawVal ?? displayVal))}
                          className="p-1 rounded hover:bg-slate-100 text-slate-400 hover:text-slate-700 cursor-pointer"
                          title="کپی مقدار"
                        >
                          {copiedField === col.fieldName ? (
                            <Check className="h-3 w-3 text-emerald-600" />
                          ) : (
                            <Copy className="h-3 w-3" />
                          )}
                        </button>
                      )
                    )}
                  </div>

                  {editableNow ? (
                    renderFieldInput(col)
                  ) : mode === 'create' && col.isIdentity ? (
                    <div className="text-[11px] italic text-slate-400">
                      تولید خودکار توسط SQL Server پس از ثبت
                    </div>
                  ) : (
                    <div className="text-xs font-bold text-slate-800 break-words select-text" dir="auto">
                      {mode === 'create' ? '-' : displayVal}
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        </div>

        {/* Footer */}
        <div className="border-t border-slate-100 bg-slate-50 px-6 py-3 flex items-center justify-between gap-3">
          {mode === 'view' ? (
            <div className="w-full flex justify-end">
              <button
                type="button"
                onClick={onClose}
                className="rounded-xl bg-slate-800 px-5 py-2 text-xs font-bold text-white hover:bg-slate-900 cursor-pointer"
              >
                بستن
              </button>
            </div>
          ) : (
            <>
              <button
                type="button"
                disabled={isSubmitting}
                onClick={() => {
                  if (mode === 'edit' && onModeChange) onModeChange('view')
                  else onClose()
                }}
                className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                انصراف
              </button>
              <button
                type="submit"
                disabled={isSubmitting}
                className={`inline-flex items-center gap-1.5 rounded-xl px-5 py-2 text-xs font-bold text-white shadow-xs disabled:opacity-50 cursor-pointer ${
                  mode === 'create' ? 'bg-blue-600 hover:bg-blue-700' : 'bg-emerald-600 hover:bg-emerald-700'
                }`}
              >
                {isSubmitting ? (
                  <>
                    <Loader2 className="h-4 w-4 animate-spin" />
                    <span>در حال ذخیره در SQL Server...</span>
                  </>
                ) : (
                  <>
                    <Save className="h-4 w-4" />
                    <span>{mode === 'create' ? 'ثبت سطر جدید' : 'ذخیره تغییرات'}</span>
                  </>
                )}
              </button>
            </>
          )}
        </div>
      </form>
    </div>
  )
}

