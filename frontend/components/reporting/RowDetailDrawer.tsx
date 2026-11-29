'use client'

import React, { useState } from 'react'
import { X, Copy, Check, Eye, EyeOff, FileText } from 'lucide-react'
import type { ReportColumnMetadata } from '@/types/reporting'
import { toPersianDigits } from '@/lib/jalali'

interface RowDetailDrawerProps {
  isOpen: boolean
  row: Record<string, any> | null
  rowNumber?: number
  columns: ReportColumnMetadata[]
  reportTitle?: string
  onClose: () => void
}

export function RowDetailDrawer({
  isOpen,
  row,
  rowNumber,
  columns,
  reportTitle,
  onClose,
}: RowDetailDrawerProps) {
  const [copiedField, setCopiedField] = useState<string | null>(null)
  const [copiedAll, setCopiedAll] = useState(false)

  if (!isOpen || !row) return null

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
    const lines = columns.map((c) => `${c.persianLabel}: ${formatRawDisplay(row[c.fieldName], c)}`)
    try {
      await navigator.clipboard.writeText(lines.join('\n'))
      setCopiedAll(true)
      setTimeout(() => setCopiedAll(false), 1800)
    } catch {
      // Ignore clipboard failures
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/50 backdrop-blur-xs animate-in fade-in duration-150 no-print">
      <div
        className="flex h-full w-full max-w-2xl flex-col bg-white shadow-2xl ring-1 ring-slate-200 animate-in slide-in-from-left duration-200"
        dir="rtl"
      >
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-100 px-6 py-4 bg-slate-50/70">
          <div className="flex items-center gap-3 min-w-0">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-amber-600 text-white shadow-xs shrink-0">
              <FileText className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <h3 className="text-base font-bold text-slate-800 truncate">
                جزئیات کامل رکورد {rowNumber ? `#${toPersianDigits(rowNumber)}` : ''}
              </h3>
              {reportTitle && (
                <p className="text-xs text-slate-500 truncate">{reportTitle}</p>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              type="button"
              onClick={handleCopyAll}
              className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-bold text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              {copiedAll ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : <Copy className="h-3.5 w-3.5" />}
              <span>{copiedAll ? 'کپی شد' : 'کپی همه مقادیر'}</span>
            </button>
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 cursor-pointer"
            >
              <X className="h-5 w-5" />
            </button>
          </div>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto p-6">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            {columns.map((col) => {
              const rawVal = row[col.fieldName]
              const displayVal = formatRawDisplay(rawVal, col)
              const isHidden = col.isVisible === false
              return (
                <div
                  key={col.fieldName}
                  className={`rounded-xl border p-3.5 transition-colors ${
                    isHidden ? 'border-slate-200 bg-slate-50/70' : 'border-slate-200 bg-white hover:border-amber-300'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2 mb-1.5">
                    <span className="text-[11px] font-bold text-slate-500 flex items-center gap-1">
                      {isHidden ? (
                        <span title="ستون مخفی در جدول">
                          <EyeOff className="h-3 w-3 text-slate-400" />
                        </span>
                      ) : (
                        <Eye className="h-3 w-3 text-amber-500" />
                      )}
                      <span>{col.persianLabel}</span>
                    </span>
                    {displayVal !== '-' && (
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
                    )}
                  </div>
                  <div className="text-xs font-bold text-slate-800 break-words select-text" dir="auto">
                    {displayVal}
                  </div>
                </div>
              )
            })}
          </div>
        </div>

        {/* Footer */}
        <div className="border-t border-slate-100 bg-slate-50 px-6 py-3 flex justify-end">
          <button
            type="button"
            onClick={onClose}
            className="rounded-xl bg-slate-800 px-5 py-2 text-xs font-bold text-white hover:bg-slate-900 cursor-pointer"
          >
            بستن
          </button>
        </div>
      </div>
    </div>
  )
}
