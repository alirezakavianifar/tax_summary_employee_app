'use client'

import React, { useState, useEffect } from 'react'
import { Building2, CreditCard, FolderOpen, Calendar, Pencil, Check, X, RefreshCw, Loader2 } from 'lucide-react'
import { toPersianDigits } from '@/lib/jalali'
import type { TaxStatementDossierDetail, UpdateTaxStatementIdentityPayload } from '@/types/taxDebt'

interface TaxDebtDossierCardProps {
  dossier: TaxStatementDossierDetail | null
  yearsSpan: string
  totalRows: number
  isSavingIdentity?: boolean
  isRefreshingSql?: boolean
  onSaveIdentity: (payload: UpdateTaxStatementIdentityPayload) => Promise<void>
  onRefreshSql?: () => Promise<void>
}

export function TaxDebtDossierCard({
  dossier,
  yearsSpan,
  totalRows,
  isSavingIdentity = false,
  isRefreshingSql = false,
  onSaveIdentity,
  onRefreshSql,
}: TaxDebtDossierCardProps) {
  const [editing, setEditing] = useState(false)
  const [name, setName] = useState('')
  const [nationalId, setNationalId] = useState('')
  const [taxSource, setTaxSource] = useState('')

  useEffect(() => {
    setName(dossier?.taxpayerName || '')
    setNationalId(dossier?.nationalId || '')
    setTaxSource(dossier?.taxSource || '')
    setEditing(false)
  }, [dossier?.id, dossier?.taxpayerName, dossier?.nationalId, dossier?.taxSource])

  const handleSave = async () => {
    await onSaveIdentity({
      taxpayerName: name.trim() || 'پرونده مالیاتی بارگذاری‌شده',
      nationalId: nationalId.trim() || null,
      economicCode: dossier?.economicCode || null,
      taxSource: taxSource.trim() || null,
      taxOffice: dossier?.taxOffice || null,
    })
    setEditing(false)
  }

  return (
    <section className="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden mb-5 print:shadow-none print:border-slate-300">
      <div className="h-1 bg-gradient-to-l from-slate-900 via-blue-700 via-teal-600 to-amber-500" />
      <div className="p-4 sm:px-6 grid grid-cols-1 md:grid-cols-2 lg:grid-cols-12 gap-4 items-center">
        <div className="lg:col-span-4 flex flex-col gap-1">
          <span className="text-[11.5px] font-semibold text-slate-500 flex items-center gap-1.5">
            <Building2 className="w-3.5 h-3.5 text-blue-600" />
            نام شرکت / مؤدی مالیاتی
          </span>
          {editing ? (
            <input
              type="text"
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="px-2.5 py-1.5 text-sm font-bold border border-amber-400 bg-amber-50/70 rounded-lg focus:outline-none focus:ring-2 focus:ring-amber-400"
              placeholder="نام شرکت یا مؤدی..."
            />
          ) : (
            <span className="text-sm font-extrabold text-slate-900">
              {dossier ? dossier.taxpayerName : '— (بدون فایل) —'}
            </span>
          )}
        </div>

        <div className="lg:col-span-2 flex flex-col gap-1 lg:border-r lg:border-slate-200 lg:pr-4">
          <span className="text-[11.5px] font-semibold text-slate-500 flex items-center gap-1.5">
            <CreditCard className="w-3.5 h-3.5 text-slate-500" />
            شناسه / شماره ملی
          </span>
          {editing ? (
            <input
              type="text"
              value={nationalId}
              onChange={(e) => setNationalId(e.target.value)}
              dir="ltr"
              className="px-2.5 py-1.5 text-sm font-bold border border-amber-400 bg-amber-50/70 rounded-lg text-left focus:outline-none focus:ring-2 focus:ring-amber-400"
              placeholder="شناسه ملی..."
            />
          ) : (
            <span className="text-sm font-extrabold text-slate-900 tabular-nums">
              {dossier?.nationalId ? toPersianDigits(dossier.nationalId) : '—'}
            </span>
          )}
        </div>

        <div className="lg:col-span-3 flex flex-col gap-1 lg:border-r lg:border-slate-200 lg:pr-4">
          <span className="text-[11.5px] font-semibold text-slate-500 flex items-center gap-1.5">
            <FolderOpen className="w-3.5 h-3.5 text-teal-600" />
            منبع مالیاتی
          </span>
          {editing ? (
            <input
              type="text"
              value={taxSource}
              onChange={(e) => setTaxSource(e.target.value)}
              className="px-2.5 py-1.5 text-sm font-bold border border-amber-400 bg-amber-50/70 rounded-lg focus:outline-none focus:ring-2 focus:ring-amber-400"
              placeholder="مثلاً: مالیات بر درآمد شرکت‌ها"
            />
          ) : (
            <span className="text-sm font-extrabold text-slate-900">
              {dossier?.taxSource || '—'}
            </span>
          )}
        </div>

        <div className="lg:col-span-1 flex flex-col gap-1 lg:border-r lg:border-slate-200 lg:pr-4">
          <span className="text-[11.5px] font-semibold text-slate-500 flex items-center gap-1.5">
            <Calendar className="w-3.5 h-3.5 text-amber-600" />
            بازه سنوات
          </span>
          <span className="text-sm font-extrabold text-slate-900">
            {yearsSpan && yearsSpan !== '—' ? toPersianDigits(yearsSpan) : '—'}
          </span>
        </div>

        <div className="lg:col-span-2 flex flex-wrap items-center justify-end gap-2 print:hidden">
          {dossier ? (
            <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-[11px] font-bold bg-emerald-50 text-emerald-700 border border-emerald-200">
              پرونده فعال ({toPersianDigits(totalRows)} سند)
            </span>
          ) : (
            <span className="inline-flex items-center px-2.5 py-1 rounded-full text-[11px] font-bold bg-amber-50 text-amber-800 border border-amber-200">
              در انتظار بارگذاری داده
            </span>
          )}

          {dossier && (
            <div className="flex items-center gap-1.5">
              {dossier.sourceType === 4 && onRefreshSql && (
                <button
                  type="button"
                  onClick={onRefreshSql}
                  disabled={isRefreshingSql}
                  title="به‌روزرسانی داده‌ها از SQL Server"
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-bold bg-cyan-50 text-cyan-700 hover:bg-cyan-100 border border-cyan-200 disabled:opacity-50"
                >
                  {isRefreshingSql ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <RefreshCw className="w-3.5 h-3.5" />}
                  <span>همگام‌سازی SQL</span>
                </button>
              )}

              {editing ? (
                <>
                  <button
                    type="button"
                    onClick={handleSave}
                    disabled={isSavingIdentity}
                    className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-bold bg-emerald-600 text-white hover:bg-emerald-700 disabled:opacity-50"
                  >
                    {isSavingIdentity ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Check className="w-3.5 h-3.5" />}
                    <span>ذخیره</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setEditing(false)}
                    className="inline-flex items-center p-1.5 rounded-lg text-xs font-bold bg-slate-100 text-slate-600 hover:bg-slate-200"
                  >
                    <X className="w-3.5 h-3.5" />
                  </button>
                </>
              ) : (
                <button
                  type="button"
                  onClick={() => setEditing(true)}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-bold bg-white text-slate-700 hover:bg-slate-50 border border-slate-300"
                >
                  <Pencil className="w-3.5 h-3.5" />
                  <span>ویرایش مشخصات</span>
                </button>
              )}
            </div>
          )}
        </div>
      </div>
    </section>
  )
}
