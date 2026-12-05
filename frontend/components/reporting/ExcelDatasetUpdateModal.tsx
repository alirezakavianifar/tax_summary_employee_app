'use client'

import React, { useState, useEffect } from 'react'
import {
  X,
  UploadCloud,
  FileSpreadsheet,
  RefreshCw,
  PlusCircle,
  Loader2,
  AlertCircle,
  CheckCircle2,
} from 'lucide-react'
import { customDatasetApi } from '@/lib/api/customDataset'
import { toPersianDigits } from '@/lib/jalali'

interface ExcelDatasetUpdateModalProps {
  isOpen: boolean
  reportCode: string | null
  reportTitle?: string
  onClose: () => void
  onUpdated?: () => void
}

export function ExcelDatasetUpdateModal({
  isOpen,
  reportCode,
  reportTitle,
  onClose,
  onUpdated,
}: ExcelDatasetUpdateModalProps) {
  const [mode, setMode] = useState<'replace' | 'append'>('replace')
  const [file, setFile] = useState<File | null>(null)
  const [sheetName, setSheetName] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  useEffect(() => {
    if (isOpen) {
      setMode('replace')
      setFile(null)
      setSheetName('')
      setError(null)
      setSuccessMessage(null)
    }
  }, [isOpen, reportCode])

  if (!isOpen || !reportCode) return null

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!file) {
      setError('لطفاً یک فایل اکسل (.xlsx یا .xls) انتخاب نمایید.')
      return
    }

    try {
      setIsSubmitting(true)
      setError(null)
      setSuccessMessage(null)

      const trimmedSheet = sheetName.trim() || undefined
      if (mode === 'replace') {
        const res = await customDatasetApi.replaceRows(reportCode, file, trimmedSheet)
        setSuccessMessage(
          `داده‌های گزارش با موفقیت جایگزین شد (${toPersianDigits(res.newCount)} رکورد جدید ثبت گردید).`
        )
      } else {
        const res = await customDatasetApi.appendRows(reportCode, file, trimmedSheet)
        setSuccessMessage(
          `تعداد ${toPersianDigits(res.appendedCount)} رکورد جدید با موفقیت به گزارش افزوده شد.`
        )
      }

      if (onUpdated) onUpdated()
      setTimeout(() => {
        onClose()
      }, 1300)
    } catch (err: any) {
      setError(err?.response?.data?.error || err?.message || 'خطا در بروزرسانی داده‌های اکسل')
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 p-4 backdrop-blur-xs animate-in fade-in duration-150"
      dir="rtl"
    >
      <div className="w-full max-w-lg rounded-2xl bg-white shadow-2xl ring-1 ring-slate-200 overflow-hidden">
        <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
          <div className="flex items-center gap-3 min-w-0">
            <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700 border border-emerald-200">
              <FileSpreadsheet className="h-4 w-4" />
            </div>
            <div className="min-w-0">
              <h3 className="text-sm font-black text-slate-800 truncate">
                بروزرسانی داده‌های اکسل گزارش
              </h3>
              <p className="text-[11px] text-slate-500 mt-0.5 truncate">
                {reportTitle || reportCode}{' '}
                <span className="font-mono text-emerald-700">({reportCode})</span>
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 cursor-pointer"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

        <form onSubmit={handleSubmit} className="p-5 space-y-4">
          {error && (
            <div className="flex items-center gap-2 rounded-xl bg-rose-50 border border-rose-200 p-3 text-xs text-rose-700">
              <AlertCircle className="h-4 w-4 shrink-0" />
              <span>{error}</span>
            </div>
          )}

          {successMessage && (
            <div className="flex items-center gap-2 rounded-xl bg-emerald-50 border border-emerald-200 p-3 text-xs text-emerald-700">
              <CheckCircle2 className="h-4 w-4 shrink-0" />
              <span>{successMessage}</span>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
            <button
              type="button"
              onClick={() => setMode('replace')}
              className={`flex items-start gap-2.5 rounded-xl border p-3 text-right transition-all cursor-pointer ${
                mode === 'replace'
                  ? 'border-emerald-500 bg-emerald-50/70 ring-1 ring-emerald-500/20'
                  : 'border-slate-200 hover:bg-slate-50'
              }`}
            >
              <RefreshCw
                className={`h-4 w-4 mt-0.5 shrink-0 ${
                  mode === 'replace' ? 'text-emerald-600' : 'text-slate-400'
                }`}
              />
              <div>
                <span className="block text-xs font-bold text-slate-800">جایگزینی کامل داده‌ها</span>
                <span className="block text-[11px] text-slate-500 mt-0.5">
                  پاک‌سازی ردیف‌های قبلی و ثبت فایل جدید
                </span>
              </div>
            </button>

            <button
              type="button"
              onClick={() => setMode('append')}
              className={`flex items-start gap-2.5 rounded-xl border p-3 text-right transition-all cursor-pointer ${
                mode === 'append'
                  ? 'border-blue-500 bg-blue-50/70 ring-1 ring-blue-500/20'
                  : 'border-slate-200 hover:bg-slate-50'
              }`}
            >
              <PlusCircle
                className={`h-4 w-4 mt-0.5 shrink-0 ${
                  mode === 'append' ? 'text-blue-600' : 'text-slate-400'
                }`}
              />
              <div>
                <span className="block text-xs font-bold text-slate-800">افزودن ردیف‌های جدید</span>
                <span className="block text-[11px] text-slate-500 mt-0.5">
                  الحاق داده‌های فایل جدید به انتهای جدول فعلی
                </span>
              </div>
            </button>
          </div>

          <div>
            <label className="block text-xs font-bold text-slate-700 mb-1.5">
              انتخاب فایل اکسل بروزرسانی *
            </label>
            <label className="flex flex-col items-center justify-center rounded-xl border-2 border-dashed border-slate-300 bg-slate-50/60 p-5 text-center hover:border-emerald-400 hover:bg-emerald-50/30 transition-colors cursor-pointer">
              <UploadCloud className="h-7 w-7 text-emerald-600 mb-2" />
              {file ? (
                <span className="text-xs font-bold text-emerald-800" dir="ltr">
                  {file.name}
                </span>
              ) : (
                <span className="text-xs font-medium text-slate-600">
                  برای انتخاب فایل اکسل (.xlsx / .xls) کلیک کنید
                </span>
              )}
              <input
                type="file"
                accept=".xlsx,.xls"
                onChange={(e) => {
                  const selected = e.target.files?.[0] || null
                  setFile(selected)
                  setError(null)
                }}
                className="hidden"
              />
            </label>
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              نام برگه (Sheet) — اختیاری
            </label>
            <input
              type="text"
              value={sheetName}
              onChange={(e) => setSheetName(e.target.value)}
              placeholder="در صورت خالی بودن، برگه پیش‌فرض خوانده می‌شود"
              className="w-full rounded-xl border border-slate-300 px-3 py-2 text-xs text-slate-700 focus:border-emerald-500 focus:outline-hidden"
            />
          </div>

          <div className="flex items-center justify-between pt-2 border-t border-slate-100">
            <button
              type="button"
              onClick={onClose}
              disabled={isSubmitting}
              className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-50 cursor-pointer"
            >
              انصراف
            </button>

            <button
              type="submit"
              disabled={isSubmitting || !file}
              className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-5 py-2 text-xs font-bold text-white hover:bg-emerald-700 disabled:opacity-50 cursor-pointer shadow-xs"
            >
              {isSubmitting ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>در حال بارگذاری...</span>
                </>
              ) : (
                <>
                  <UploadCloud className="h-3.5 w-3.5" />
                  <span>{mode === 'replace' ? 'جایگزینی و بروزرسانی' : 'افزودن داده‌ها'}</span>
                </>
              )}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
