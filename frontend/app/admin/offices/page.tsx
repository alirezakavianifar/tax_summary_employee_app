'use client'

import React, { useEffect, useMemo, useState } from 'react'
import ProtectedRoute from '@/components/ProtectedRoute'
import { officesApi } from '@/lib/api/offices'
import { OfficeDto } from '@/lib/api/types'
import {
  Building2,
  Plus,
  Search,
  Edit2,
  Trash2,
  GitMerge,
  Sparkles,
  CheckCircle2,
  XCircle,
  AlertCircle,
  Loader2,
  X,
  RefreshCw,
} from 'lucide-react'

type FilterTab = 'all' | 'active' | 'inactive' | 'duplicates' | 'unused'

function totalRefs(o: OfficeDto): number {
  return (
    (o.employeeCount || 0) +
    (o.userCount || 0) +
    (o.refundCaseCount || 0) +
    (o.auditAssessmentCount || 0) +
    (o.savedPresetCount || 0)
  )
}

function toPersianDigits(num: number | string): string {
  const digits = ['۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹']
  return String(num).replace(/\d/g, (d) => digits[Number(d)])
}

function getApiError(err: unknown, fallback: string): string {
  if (typeof err === 'object' && err !== null && 'response' in err) {
    const resp = (err as { response?: { data?: { error?: string; message?: string } } }).response
    return resp?.data?.error || resp?.data?.message || fallback
  }
  return fallback
}

export default function OfficesManagementPage() {
  const [offices, setOffices] = useState<OfficeDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  const [searchTerm, setSearchTerm] = useState('')
  const [filterTab, setFilterTab] = useState<FilterTab>('all')
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set())

  // Create/Edit Modal
  const [showCreateModal, setShowCreateModal] = useState(false)
  const [createCode, setCreateCode] = useState('')
  const [createName, setCreateName] = useState('')
  const [createDescription, setCreateDescription] = useState('')
  const [savingCreate, setSavingCreate] = useState(false)

  const [editingOffice, setEditingOffice] = useState<OfficeDto | null>(null)
  const [editName, setEditName] = useState('')
  const [editDescription, setEditDescription] = useState('')
  const [editIsActive, setEditIsActive] = useState(true)
  const [savingEdit, setSavingEdit] = useState(false)

  // Toggle Active
  const [togglingId, setTogglingId] = useState<string | null>(null)

  // Delete Modal
  const [deletingOffice, setDeletingOffice] = useState<OfficeDto | null>(null)
  const [deleting, setDeleting] = useState(false)

  // Merge Modal
  const [showMergeModal, setShowMergeModal] = useState(false)
  const [mergeTargetId, setMergeTargetId] = useState<string>('')
  const [merging, setMerging] = useState(false)

  // Auto-merge
  const [autoMerging, setAutoMerging] = useState(false)

  const loadOffices = async () => {
    try {
      setLoading(true)
      setError(null)
      const data = await officesApi.getAll()
      setOffices(data || [])
      setSelectedIds((prev) => {
        const valid = new Set((data || []).map((o) => o.id))
        const next = new Set<string>()
        prev.forEach((id) => {
          if (valid.has(id)) next.add(id)
        })
        return next
      })
    } catch (err) {
      setError(getApiError(err, 'خطا در دریافت فهرست ادارات'))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadOffices()
  }, [])

  // Detect duplicate canonical keys across current offices
  const duplicateKeyCounts = useMemo(() => {
    const counts = new Map<string, number>()
    for (const o of offices) {
      if (!o.canonicalKey) continue
      const key = o.canonicalKey.toLowerCase()
      counts.set(key, (counts.get(key) || 0) + 1)
    }
    return counts
  }, [offices])

  const duplicateGroupCount = useMemo(() => {
    let g = 0
    duplicateKeyCounts.forEach((count) => {
      if (count > 1) g++
    })
    return g
  }, [duplicateKeyCounts])

  const stats = useMemo(() => {
    const active = offices.filter((o) => o.isActive).length
    const inactive = offices.length - active
    const unused = offices.filter((o) => totalRefs(o) === 0).length
    const dupRows = offices.filter(
      (o) => o.canonicalKey && (duplicateKeyCounts.get(o.canonicalKey.toLowerCase()) || 0) > 1
    ).length
    return { total: offices.length, active, inactive, unused, dupRows }
  }, [offices, duplicateKeyCounts])

  const filteredOffices = useMemo(() => {
    const q = searchTerm.trim().toLowerCase()
    return offices.filter((o) => {
      if (filterTab === 'active' && !o.isActive) return false
      if (filterTab === 'inactive' && o.isActive) return false
      if (filterTab === 'unused' && totalRefs(o) > 0) return false
      if (filterTab === 'duplicates') {
        const key = o.canonicalKey?.toLowerCase()
        if (!key || (duplicateKeyCounts.get(key) || 0) <= 1) return false
      }
      if (!q) return true
      return (
        o.code.toLowerCase().includes(q) ||
        o.name.toLowerCase().includes(q) ||
        (o.description || '').toLowerCase().includes(q)
      )
    })
  }, [offices, searchTerm, filterTab, duplicateKeyCounts])

  const selectedOffices = useMemo(
    () => offices.filter((o) => selectedIds.has(o.id)),
    [offices, selectedIds]
  )

  const toggleSelect = (id: string) => {
    setSelectedIds((prev) => {
      const next = new Set(prev)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  const toggleSelectAllFiltered = () => {
    const allFilteredSelected =
      filteredOffices.length > 0 && filteredOffices.every((o) => selectedIds.has(o.id))
    setSelectedIds((prev) => {
      const next = new Set(prev)
      if (allFilteredSelected) {
        filteredOffices.forEach((o) => next.delete(o.id))
      } else {
        filteredOffices.forEach((o) => next.add(o.id))
      }
      return next
    })
  }

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!createCode.trim() || !createName.trim()) {
      setError('کد و نام اداره الزامی است.')
      return
    }
    try {
      setSavingCreate(true)
      setError(null)
      await officesApi.create({
        code: createCode.trim(),
        name: createName.trim(),
        description: createDescription.trim() || undefined,
      })
      setShowCreateModal(false)
      setCreateCode('')
      setCreateName('')
      setCreateDescription('')
      setSuccessMessage('اداره جدید با موفقیت ایجاد شد.')
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در ایجاد اداره'))
    } finally {
      setSavingCreate(false)
    }
  }

  const openEditModal = (office: OfficeDto) => {
    setEditingOffice(office)
    setEditName(office.name)
    setEditDescription(office.description || '')
    setEditIsActive(office.isActive)
    setError(null)
  }

  const handleEdit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!editingOffice || !editName.trim()) {
      setError('نام اداره الزامی است.')
      return
    }
    try {
      setSavingEdit(true)
      setError(null)
      await officesApi.update(editingOffice.id, {
        name: editName.trim(),
        description: editDescription.trim() || undefined,
        isActive: editIsActive,
      })
      setEditingOffice(null)
      setSuccessMessage('اطلاعات اداره با موفقیت به‌روزرسانی شد.')
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در ویرایش اداره'))
    } finally {
      setSavingEdit(false)
    }
  }

  const handleToggleActive = async (office: OfficeDto) => {
    try {
      setTogglingId(office.id)
      setError(null)
      await officesApi.update(office.id, {
        name: office.name,
        description: office.description || undefined,
        isActive: !office.isActive,
      })
      setSuccessMessage(
        office.isActive
          ? `اداره «${office.name}» غیرفعال شد.`
          : `اداره «${office.name}» فعال شد.`
      )
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در تغییر وضعیت اداره'))
    } finally {
      setTogglingId(null)
    }
  }

  const handleDelete = async () => {
    if (!deletingOffice) return
    try {
      setDeleting(true)
      setError(null)
      await officesApi.remove(deletingOffice.id)
      setDeletingOffice(null)
      setSuccessMessage('اداره با موفقیت حذف شد.')
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در حذف اداره'))
    } finally {
      setDeleting(false)
    }
  }

  const openMergeModal = () => {
    if (selectedOffices.length < 2) return
    const best = [...selectedOffices].sort((a, b) => totalRefs(b) - totalRefs(a))[0]
    setMergeTargetId(best.id)
    setShowMergeModal(true)
    setError(null)
  }

  const handleMerge = async () => {
    if (!mergeTargetId || selectedOffices.length < 2) return
    const sourceOfficeIds = selectedOffices
      .filter((o) => o.id !== mergeTargetId)
      .map((o) => o.id)
    try {
      setMerging(true)
      setError(null)
      const res = await officesApi.merge({
        targetOfficeId: mergeTargetId,
        sourceOfficeIds,
      })
      setShowMergeModal(false)
      setSelectedIds(new Set())
      setSuccessMessage(
        `${toPersianDigits(res.mergedCount)} اداره با موفقیت ادغام شد (${toPersianDigits(
          res.employeesMoved
        )} کارمند، ${toPersianDigits(res.userOfficesMoved)} دسترسی کاربر).`
      )
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در ادغام ادارات'))
    } finally {
      setMerging(false)
    }
  }

  const handleAutoMerge = async () => {
    try {
      setAutoMerging(true)
      setError(null)
      const res = await officesApi.autoMergeDuplicates()
      if (res.mergedCount === 0) {
        setSuccessMessage('هیچ اداره تکراری برای ادغام خودکار یافت نشد.')
      } else {
        setSuccessMessage(
          `${toPersianDigits(res.mergedCount)} اداره تکراری به‌صورت خودکار ادغام و یکپارچه شد.`
        )
      }
      await loadOffices()
    } catch (err) {
      setError(getApiError(err, 'خطا در ادغام خودکار ادارات تکراری'))
    } finally {
      setAutoMerging(false)
    }
  }

  const allFilteredSelected =
    filteredOffices.length > 0 && filteredOffices.every((o) => selectedIds.has(o.id))

  return (
    <ProtectedRoute requiredRoles={['Admin']}>
      <div className="min-h-screen bg-slate-50/70 p-4 md:p-6 space-y-5" dir="rtl">
        {/* Header */}
        <div className="flex flex-col md:flex-row md:items-center md:justify-between gap-4 bg-white p-5 rounded-2xl border border-slate-200/80 shadow-sm">
          <div className="flex items-center gap-3">
            <div className="w-11 h-11 rounded-xl bg-teal-50 text-teal-700 border border-teal-100 flex items-center justify-center">
              <Building2 className="w-6 h-6" />
            </div>
            <div>
              <h1 className="text-xl font-bold text-slate-900">مدیریت ادارات و واحدها</h1>
              <p className="text-xs text-slate-500 mt-0.5">
                مشاهده، ویرایش، ادغام موارد تکراری و بررسی تعداد کاربران و پرونده‌های متصل به هر اداره
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {selectedOffices.length >= 2 && (
              <button
                onClick={openMergeModal}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white text-sm font-medium transition shadow-sm"
              >
                <GitMerge className="w-4 h-4" />
                ادغام {toPersianDigits(selectedOffices.length)} مورد انتخاب‌شده
              </button>
            )}

            <button
              onClick={handleAutoMerge}
              disabled={autoMerging || loading}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-indigo-50 hover:bg-indigo-100 text-indigo-700 border border-indigo-200 text-sm font-medium transition disabled:opacity-50"
            >
              {autoMerging ? (
                <Loader2 className="w-4 h-4 animate-spin" />
              ) : (
                <Sparkles className="w-4 h-4" />
              )}
              ادغام خودکار تکراری‌ها
              {duplicateGroupCount > 0 && (
                <span className="px-1.5 py-0.5 rounded-full bg-indigo-600 text-white text-[10px]">
                  {toPersianDigits(duplicateGroupCount)}
                </span>
              )}
            </button>

            <button
              onClick={loadOffices}
              disabled={loading}
              className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 text-sm transition disabled:opacity-50"
              title="به‌روزرسانی"
            >
              <RefreshCw className={`w-4 h-4 ${loading ? 'animate-spin' : ''}`} />
            </button>

            <button
              onClick={() => {
                setShowCreateModal(true)
                setError(null)
              }}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-teal-600 hover:bg-teal-700 text-white text-sm font-medium transition shadow-sm"
            >
              <Plus className="w-4 h-4" />
              اداره جدید
            </button>
          </div>
        </div>

        {/* Alerts */}
        {error && (
          <div className="flex items-start gap-2.5 p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">
            <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
            <span className="flex-1">{error}</span>
            <button onClick={() => setError(null)} className="text-rose-500 hover:text-rose-700">
              <X className="w-4 h-4" />
            </button>
          </div>
        )}
        {successMessage && (
          <div className="flex items-start gap-2.5 p-3.5 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-700 text-sm">
            <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0" />
            <span className="flex-1">{successMessage}</span>
            <button
              onClick={() => setSuccessMessage(null)}
              className="text-emerald-500 hover:text-emerald-700"
            >
              <X className="w-4 h-4" />
            </button>
          </div>
        )}

        {/* KPI Cards */}
        <div className="grid grid-cols-2 md:grid-cols-5 gap-3">
          {[
            { label: 'کل ادارات', value: stats.total, cls: 'text-slate-900 bg-white border-slate-200' },
            { label: 'فعال', value: stats.active, cls: 'text-emerald-700 bg-emerald-50/60 border-emerald-100' },
            { label: 'غیرفعال', value: stats.inactive, cls: 'text-slate-600 bg-slate-100/80 border-slate-200' },
            { label: 'گروه‌های تکراری', value: duplicateGroupCount, cls: 'text-amber-700 bg-amber-50/70 border-amber-200' },
            { label: 'بدون رکورد مرتبط', value: stats.unused, cls: 'text-sky-700 bg-sky-50/70 border-sky-100' },
          ].map((k) => (
            <div key={k.label} className={`p-3.5 rounded-xl border ${k.cls}`}>
              <div className="text-xs opacity-80">{k.label}</div>
              <div className="text-2xl font-bold mt-1">{toPersianDigits(k.value)}</div>
            </div>
          ))}
        </div>

        {/* Search & Filter Toolbar */}
        <div className="bg-white p-4 rounded-2xl border border-slate-200/80 shadow-sm flex flex-col md:flex-row gap-3 md:items-center md:justify-between">
          <div className="relative flex-1 max-w-md">
            <Search className="w-4 h-4 text-slate-400 absolute right-3 top-1/2 -translate-y-1/2" />
            <input
              type="text"
              value={searchTerm}
              onChange={(e) => setSearchTerm(e.target.value)}
              placeholder="جستجو بر اساس کد، نام یا توضیحات اداره..."
              className="w-full pr-9 pl-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
            />
          </div>

          <div className="flex flex-wrap items-center gap-1.5">
            {(
              [
                ['all', `همه (${toPersianDigits(stats.total)})`],
                ['active', `فعال (${toPersianDigits(stats.active)})`],
                ['inactive', `غیرفعال (${toPersianDigits(stats.inactive)})`],
                ['duplicates', `دارای تکرار (${toPersianDigits(stats.dupRows)})`],
                ['unused', `بدون رکورد (${toPersianDigits(stats.unused)})`],
              ] as [FilterTab, string][]
            ).map(([tab, label]) => (
              <button
                key={tab}
                onClick={() => setFilterTab(tab)}
                className={`px-3 py-1.5 rounded-lg text-xs font-medium transition ${
                  filterTab === tab
                    ? 'bg-teal-600 text-white shadow-sm'
                    : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                }`}
              >
                {label}
              </button>
            ))}
          </div>
        </div>

        {/* Table */}
        <div className="bg-white rounded-2xl border border-slate-200/80 shadow-sm overflow-hidden">
          {loading ? (
            <div className="p-12 flex flex-col items-center justify-center gap-3 text-slate-500">
              <Loader2 className="w-7 h-7 animate-spin text-teal-600" />
              <span className="text-sm">در حال بارگذاری ادارات...</span>
            </div>
          ) : filteredOffices.length === 0 ? (
            <div className="p-12 text-center text-slate-500 text-sm">
              هیچ اداره‌ای مطابق فیلتر انتخاب‌شده یافت نشد.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-sm">
                <thead className="bg-slate-50 border-b border-slate-200 text-slate-600 text-xs">
                  <tr>
                    <th className="p-3 w-10 text-center">
                      <input
                        type="checkbox"
                        checked={allFilteredSelected}
                        onChange={toggleSelectAllFiltered}
                        className="rounded border-slate-300 text-teal-600 focus:ring-teal-500"
                      />
                    </th>
                    <th className="p-3 text-right font-semibold">کد</th>
                    <th className="p-3 text-right font-semibold">نام اداره</th>
                    <th className="p-3 text-center font-semibold">وضعیت</th>
                    <th className="p-3 text-center font-semibold">کارمند</th>
                    <th className="p-3 text-center font-semibold">کاربر</th>
                    <th className="p-3 text-center font-semibold">استرداد</th>
                    <th className="p-3 text-center font-semibold">حسابرسی</th>
                    <th className="p-3 text-center font-semibold">عملیات</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {filteredOffices.map((office) => {
                    const isDup =
                      !!office.canonicalKey &&
                      (duplicateKeyCounts.get(office.canonicalKey.toLowerCase()) || 0) > 1
                    const refs = totalRefs(office)
                    const checked = selectedIds.has(office.id)

                    return (
                      <tr
                        key={office.id}
                        className={`transition hover:bg-slate-50/80 ${
                          checked ? 'bg-teal-50/40' : isDup ? 'bg-amber-50/30' : ''
                        }`}
                      >
                        <td className="p-3 text-center">
                          <input
                            type="checkbox"
                            checked={checked}
                            onChange={() => toggleSelect(office.id)}
                            className="rounded border-slate-300 text-teal-600 focus:ring-teal-500"
                          />
                        </td>
                        <td className="p-3 font-mono text-xs text-slate-800 whitespace-nowrap">
                          {office.code}
                          {office.isAuditGroup && (
                            <span className="mr-1.5 inline-block px-1.5 py-0.5 rounded bg-slate-100 text-slate-600 text-[10px]">
                              گروه
                            </span>
                          )}
                        </td>
                        <td className="p-3 text-slate-900">
                          <div className="flex items-center gap-2 flex-wrap">
                            <span className="font-medium">{office.name}</span>
                            {isDup && (
                              <span className="px-1.5 py-0.5 rounded-full bg-amber-100 text-amber-800 text-[10px] font-medium">
                                کاندید ادغام
                              </span>
                            )}
                          </div>
                          {office.description && (
                            <div className="text-[11px] text-slate-400 mt-0.5">
                              {office.description}
                            </div>
                          )}
                        </td>
                        <td className="p-3 text-center">
                          <button
                            onClick={() => handleToggleActive(office)}
                            disabled={togglingId === office.id}
                            className={`inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-medium transition ${
                              office.isActive
                                ? 'bg-emerald-50 text-emerald-700 hover:bg-emerald-100'
                                : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                            }`}
                            title="تغییر وضعیت فعال/غیرفعال"
                          >
                            {togglingId === office.id ? (
                              <Loader2 className="w-3 h-3 animate-spin" />
                            ) : office.isActive ? (
                              <CheckCircle2 className="w-3 h-3" />
                            ) : (
                              <XCircle className="w-3 h-3" />
                            )}
                            {office.isActive ? 'فعال' : 'غیرفعال'}
                          </button>
                        </td>
                        <td className="p-3 text-center text-xs text-slate-700">
                          {toPersianDigits(office.employeeCount || 0)}
                        </td>
                        <td className="p-3 text-center text-xs text-slate-700">
                          {toPersianDigits(office.userCount || 0)}
                        </td>
                        <td className="p-3 text-center text-xs text-slate-700">
                          {toPersianDigits(office.refundCaseCount || 0)}
                        </td>
                        <td className="p-3 text-center text-xs text-slate-700">
                          {toPersianDigits(office.auditAssessmentCount || 0)}
                        </td>
                        <td className="p-3">
                          <div className="flex items-center justify-center gap-1.5">
                            <button
                              onClick={() => openEditModal(office)}
                              className="p-1.5 rounded-lg text-slate-600 hover:text-teal-700 hover:bg-teal-50 transition"
                              title="ویرایش"
                            >
                              <Edit2 className="w-4 h-4" />
                            </button>
                            <button
                              onClick={() => setDeletingOffice(office)}
                              className={`p-1.5 rounded-lg transition ${
                                refs > 0
                                  ? 'text-slate-300 hover:text-amber-600 hover:bg-amber-50'
                                  : 'text-slate-600 hover:text-rose-700 hover:bg-rose-50'
                              }`}
                              title={refs > 0 ? 'دارای رکورد مرتبط (غیرقابل حذف مستقیم)' : 'حذف'}
                            >
                              <Trash2 className="w-4 h-4" />
                            </button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Create Modal */}
        {showCreateModal && (
          <div className="fixed inset-0 z-50 bg-slate-900/40 backdrop-blur-[1px] flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl shadow-xl border border-slate-200 w-full max-w-md p-5 space-y-4">
              <div className="flex items-center justify-between">
                <h2 className="text-base font-bold text-slate-900">ایجاد اداره جدید</h2>
                <button
                  onClick={() => setShowCreateModal(false)}
                  className="p-1 rounded-lg text-slate-400 hover:text-slate-600"
                >
                  <X className="w-5 h-5" />
                </button>
              </div>
              <form onSubmit={handleCreate} className="space-y-3">
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">کد اداره *</label>
                  <input
                    type="text"
                    required
                    value={createCode}
                    onChange={(e) => setCreateCode(e.target.value)}
                    placeholder="مثال: 160100"
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">نام اداره *</label>
                  <input
                    type="text"
                    required
                    value={createName}
                    onChange={(e) => setCreateName(e.target.value)}
                    placeholder="مثال: اداره امور مالیاتی ۱ اهواز"
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">توضیحات</label>
                  <textarea
                    value={createDescription}
                    onChange={(e) => setCreateDescription(e.target.value)}
                    rows={2}
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
                  />
                </div>
                <div className="flex justify-end gap-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setShowCreateModal(false)}
                    className="px-4 py-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 text-sm"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={savingCreate}
                    className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-teal-600 hover:bg-teal-700 text-white text-sm font-medium disabled:opacity-50"
                  >
                    {savingCreate && <Loader2 className="w-4 h-4 animate-spin" />}
                    ثبت اداره
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}

        {/* Edit Modal */}
        {editingOffice && (
          <div className="fixed inset-0 z-50 bg-slate-900/40 backdrop-blur-[1px] flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl shadow-xl border border-slate-200 w-full max-w-md p-5 space-y-4">
              <div className="flex items-center justify-between">
                <h2 className="text-base font-bold text-slate-900">ویرایش اداره</h2>
                <button
                  onClick={() => setEditingOffice(null)}
                  className="p-1 rounded-lg text-slate-400 hover:text-slate-600"
                >
                  <X className="w-5 h-5" />
                </button>
              </div>
              <form onSubmit={handleEdit} className="space-y-3">
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">
                    کد اداره (ثابت)
                  </label>
                  <input
                    type="text"
                    value={editingOffice.code}
                    disabled
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 bg-slate-50 text-slate-500 text-sm font-mono"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">نام اداره *</label>
                  <input
                    type="text"
                    required
                    value={editName}
                    onChange={(e) => setEditName(e.target.value)}
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">توضیحات</label>
                  <textarea
                    value={editDescription}
                    onChange={(e) => setEditDescription(e.target.value)}
                    rows={2}
                    className="w-full px-3 py-2 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-teal-500/30 focus:border-teal-500"
                  />
                </div>
                <label className="inline-flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={editIsActive}
                    onChange={(e) => setEditIsActive(e.target.checked)}
                    className="rounded border-slate-300 text-teal-600 focus:ring-teal-500"
                  />
                  اداره فعال باشد
                </label>
                <div className="flex justify-end gap-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setEditingOffice(null)}
                    className="px-4 py-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 text-sm"
                  >
                    انصراف
                  </button>
                  <button
                    type="submit"
                    disabled={savingEdit}
                    className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-teal-600 hover:bg-teal-700 text-white text-sm font-medium disabled:opacity-50"
                  >
                    {savingEdit && <Loader2 className="w-4 h-4 animate-spin" />}
                    ذخیره تغییرات
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}

        {/* Delete Modal */}
        {deletingOffice && (
          <div className="fixed inset-0 z-50 bg-slate-900/40 backdrop-blur-[1px] flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl shadow-xl border border-slate-200 w-full max-w-md p-5 space-y-4">
              <div className="flex items-center justify-between">
                <h2 className="text-base font-bold text-slate-900">حذف اداره</h2>
                <button
                  onClick={() => setDeletingOffice(null)}
                  className="p-1 rounded-lg text-slate-400 hover:text-slate-600"
                >
                  <X className="w-5 h-5" />
                </button>
              </div>
              {totalRefs(deletingOffice) > 0 ? (
                <div className="p-3.5 rounded-xl bg-amber-50 border border-amber-200 text-amber-800 text-sm space-y-1.5">
                  <p className="font-semibold">این اداره دارای رکورد مرتبط است و قابل حذف مستقیم نیست:</p>
                  <p className="text-xs">
                    کارمند: {toPersianDigits(deletingOffice.employeeCount || 0)} | کاربر:{' '}
                    {toPersianDigits(deletingOffice.userCount || 0)} | استرداد:{' '}
                    {toPersianDigits(deletingOffice.refundCaseCount || 0)} | حسابرسی:{' '}
                    {toPersianDigits(deletingOffice.auditAssessmentCount || 0)}
                  </p>
                  <p className="text-xs">
                    برای جمع‌آوری آن، ابتدا اداره را غیرفعال کنید یا همراه با اداره مقصد انتخاب کرده و ادغام نمایید.
                  </p>
                </div>
              ) : (
                <p className="text-sm text-slate-600">
                  آیا از حذف کامل اداره «<span className="font-semibold">{deletingOffice.name}</span>» ({deletingOffice.code}) مطمئن هستید؟ این عملیات برگشت‌پذیر نیست.
                </p>
              )}
              <div className="flex justify-end gap-2">
                <button
                  onClick={() => setDeletingOffice(null)}
                  className="px-4 py-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 text-sm"
                >
                  بستن
                </button>
                {totalRefs(deletingOffice) === 0 && (
                  <button
                    onClick={handleDelete}
                    disabled={deleting}
                    className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white text-sm font-medium disabled:opacity-50"
                  >
                    {deleting && <Loader2 className="w-4 h-4 animate-spin" />}
                    تایید حذف
                  </button>
                )}
              </div>
            </div>
          </div>
        )}

        {/* Merge Modal */}
        {showMergeModal && selectedOffices.length >= 2 && (
          <div className="fixed inset-0 z-50 bg-slate-900/40 backdrop-blur-[1px] flex items-center justify-center p-4">
            <div className="bg-white rounded-2xl shadow-xl border border-slate-200 w-full max-w-lg p-5 space-y-4">
              <div className="flex items-center justify-between">
                <h2 className="text-base font-bold text-slate-900">ادغام ادارات انتخاب‌شده</h2>
                <button
                  onClick={() => setShowMergeModal(false)}
                  className="p-1 rounded-lg text-slate-400 hover:text-slate-600"
                >
                  <X className="w-5 h-5" />
                </button>
              </div>
              <p className="text-xs text-slate-600">
                اداره <span className="font-semibold">مقصد (باقی‌مانده)</span> را انتخاب کنید. تمامی کارمندان، دسترسی کاربران، پرونده‌های استرداد، حسابرسی و قالب‌های گزارش از سایر موارد انتخاب‌شده به آن منتقل و موارد مبدا حذف خواهند شد.
              </p>
              <div className="space-y-2 max-h-64 overflow-y-auto">
                {selectedOffices.map((o) => {
                  const selected = mergeTargetId === o.id
                  return (
                    <label
                      key={o.id}
                      className={`flex items-center justify-between gap-3 p-3 rounded-xl border cursor-pointer transition ${
                        selected
                          ? 'border-teal-500 bg-teal-50/60'
                          : 'border-slate-200 hover:bg-slate-50'
                      }`}
                    >
                      <div className="flex items-center gap-2.5 min-w-0">
                        <input
                          type="radio"
                          name="mergeTarget"
                          checked={selected}
                          onChange={() => setMergeTargetId(o.id)}
                          className="text-teal-600 focus:ring-teal-500"
                        />
                        <div className="min-w-0">
                          <div className="text-sm font-medium text-slate-900 truncate">
                            {o.name}
                          </div>
                          <div className="text-[11px] text-slate-500 font-mono">{o.code}</div>
                        </div>
                      </div>
                      <span className="text-[11px] text-slate-500 shrink-0">
                        {toPersianDigits(totalRefs(o))} رکورد
                      </span>
                    </label>
                  )
                })}
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setShowMergeModal(false)}
                  className="px-4 py-2 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 text-sm"
                >
                  انصراف
                </button>
                <button
                  onClick={handleMerge}
                  disabled={merging || !mergeTargetId}
                  className="inline-flex items-center gap-1.5 px-4 py-2 rounded-xl bg-amber-600 hover:bg-amber-700 text-white text-sm font-medium disabled:opacity-50"
                >
                  {merging && <Loader2 className="w-4 h-4 animate-spin" />}
                  تایید و ادغام
                </button>
              </div>
            </div>
          </div>
        )}
      </div>
    </ProtectedRoute>
  )
}
