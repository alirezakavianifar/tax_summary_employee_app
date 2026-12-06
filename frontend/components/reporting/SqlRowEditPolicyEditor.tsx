push 'use client'

import React, { useEffect, useMemo, useState } from 'react'
import {
  Edit3,
  PlusSquare,
  Trash2,
  ShieldCheck,
  Users,
  Lock,
  Search,
  Check,
  AlertTriangle,
  Info,
  RefreshCw,
  Columns3,
  X,
} from 'lucide-react'
import type { SqlQueryMode, SqlRowEditPolicy } from '@/types/sqlServerReport'
import type { CustomDatasetColumn } from '@/types/customDataset'
import { useOrganizationalRoles } from '@/hooks/useOrganizationalRoles'
import { toggleRoleSelection } from '@/lib/constants/menuRoles'
import { usersApi } from '@/lib/api/users'
import { getRolePersianName, getUserDisplayName, type User } from '@/types/auth'
import { toPersianDigits } from '@/lib/jalali'

export const EMPTY_SQL_ROW_EDIT_POLICY: SqlRowEditPolicy = {
  enabled: false,
  allowUpdate: true,
  allowInsert: false,
  allowDelete: false,
  primaryKeyColumns: [],
  allowedRoles: [],
  allowedUserIds: [],
}

const READ_ONLY_SQL_TYPES = new Set([
  'timestamp',
  'rowversion',
  'varbinary',
  'binary',
  'image',
  'sql_variant',
  'hierarchyid',
  'geometry',
  'geography',
])

export function isColumnReadOnlyInSql(col: CustomDatasetColumn): boolean {
  if (col.isIdentity || col.isComputed) return true
  if (col.sqlDataType && READ_ONLY_SQL_TYPES.has(col.sqlDataType.trim().toLowerCase())) return true
  return false
}

interface SqlRowEditPolicyEditorProps {
  queryMode?: SqlQueryMode
  objectType?: 'TABLE' | 'VIEW' | 'QUERY'
  columns: CustomDatasetColumn[]
  onColumnsChange: (columns: CustomDatasetColumn[]) => void
  policy: SqlRowEditPolicy
  onPolicyChange: (policy: SqlRowEditPolicy) => void
  accentColor?: 'blue' | 'purple'
  onRequestSyncSchema?: () => void
}

export function SqlRowEditPolicyEditor({
  queryMode = 'TableOrView',
  objectType = 'TABLE',
  columns,
  onColumnsChange,
  policy,
  onPolicyChange,
  accentColor = 'blue',
  onRequestSyncSchema,
}: SqlRowEditPolicyEditorProps) {
  const { organizationalRoles } = useOrganizationalRoles({ alwaysRefreshOnMount: true })
  const [users, setUsers] = useState<User[]>([])
  const [loadingUsers, setLoadingUsers] = useState(false)
  const [userLoadError, setUserLoadError] = useState<string | null>(null)
  const [userSearch, setUserSearch] = useState('')
  const [colSearch, setColSearch] = useState('')

  const detectedPkColumns = useMemo(() => {
    const fromCols = columns.filter((c) => c.isPrimaryKey).map((c) => c.originalHeader)
    if (fromCols.length > 0) return fromCols
    return policy.primaryKeyColumns || []
  }, [columns, policy.primaryKeyColumns])

  const isTable = queryMode === 'TableOrView' && objectType === 'TABLE'
  const hasPrimaryKey = detectedPkColumns.length > 0
  const isEligible = isTable && hasPrimaryKey

  useEffect(() => {
    if (!policy.enabled || users.length > 0) return
    let active = true
    setLoadingUsers(true)
    setUserLoadError(null)
    usersApi
      .getUsers()
      .then((list) => {
        if (!active) return
        setUsers((list || []).filter((u) => u.isActive))
      })
      .catch(() => {
        if (!active) return
        setUserLoadError('امکان دریافت فهرست کاربران وجود ندارد.')
      })
      .finally(() => {
        if (active) setLoadingUsers(false)
      })
    return () => {
      active = false
    }
  }, [policy.enabled, users.length])

  const toggleEnabled = (checked: boolean) => {
    const nextPolicy: SqlRowEditPolicy = {
      ...policy,
      enabled: checked,
      primaryKeyColumns: detectedPkColumns,
      allowUpdate: checked && !policy.allowUpdate && !policy.allowInsert && !policy.allowDelete ? true : policy.allowUpdate,
    }
    onPolicyChange(nextPolicy)

    // When enabling for the first time and no columns are editable yet, default non-PK/non-identity columns to editable
    if (checked && !columns.some((c) => c.isEditable)) {
      onColumnsChange(
        columns.map((c) => ({
          ...c,
          isEditable: !c.isPrimaryKey && !isColumnReadOnlyInSql(c),
        }))
      )
    }
  }

  const toggleUser = (userId: string) => {
    const current = policy.allowedUserIds || []
    const next = current.includes(userId)
      ? current.filter((id) => id !== userId)
      : [...current, userId]
    onPolicyChange({ ...policy, allowedUserIds: next })
  }

  const toggleColumnEditable = (fieldName: string) => {
    onColumnsChange(
      columns.map((c) => {
        if (c.fieldName !== fieldName) return c
        if (c.isPrimaryKey || isColumnReadOnlyInSql(c)) return { ...c, isEditable: false }
        return { ...c, isEditable: !c.isEditable }
      })
    )
  }

  const setAllColumnsEditable = (editable: boolean) => {
    onColumnsChange(
      columns.map((c) => ({
        ...c,
        isEditable: editable ? !c.isPrimaryKey && !isColumnReadOnlyInSql(c) : false,
      }))
    )
  }

  const filteredUsers = useMemo(() => {
    const q = userSearch.trim().toLowerCase()
    if (!q) return users.slice(0, 30)
    return users
      .filter((u) => {
        const display = getUserDisplayName(u).toLowerCase()
        const roleFa = getRolePersianName(u.role).toLowerCase()
        return (
          display.includes(q) ||
          u.username.toLowerCase().includes(q) ||
          roleFa.includes(q)
        )
      })
      .slice(0, 30)
  }, [users, userSearch])

  const selectedUsers = useMemo(() => {
    const idSet = new Set(policy.allowedUserIds || [])
    return users.filter((u) => idSet.has(u.id))
  }, [users, policy.allowedUserIds])

  const filteredColumns = useMemo(() => {
    const q = colSearch.trim().toLowerCase()
    if (!q) return columns
    return columns.filter(
      (c) =>
        c.persianLabel.toLowerCase().includes(q) ||
        c.originalHeader.toLowerCase().includes(q)
    )
  }, [columns, colSearch])

  const editableCount = columns.filter((c) => c.isEditable && !c.isPrimaryKey && !isColumnReadOnlyInSql(c)).length

  const borderActive = accentColor === 'purple' ? 'border-purple-300 bg-purple-50/40' : 'border-blue-300 bg-blue-50/40'
  const pillActive = accentColor === 'purple' ? 'bg-purple-600 text-white border-purple-700' : 'bg-blue-600 text-white border-blue-700'
  const toggleAccent = accentColor === 'purple' ? 'text-purple-600 focus:ring-purple-500' : 'text-blue-600 focus:ring-blue-500'

  if (!isTable) {
    return (
      <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 flex items-start gap-2.5 text-xs text-slate-600">
        <Info className="w-4 h-4 text-slate-400 shrink-0 mt-0.5" />
        <div>
          <div className="font-bold text-slate-700">تغییر مستقیم سطرها غیرفعال است</div>
          <p className="mt-0.5 text-[11px] text-slate-500">
            امکان ویرایش، افزودن یا حذف سطرها صرفاً برای گزارش‌های متصل به جدول مستقیم SQL Server (Table) پشتیبانی می‌شود و در نماها (View) یا کوئری سفارشی SELECT قابل فعال‌سازی نیست.
          </p>
        </div>
      </div>
    )
  }

  if (!hasPrimaryKey) {
    return (
      <div className="rounded-xl border border-amber-200 bg-amber-50/60 p-4 flex flex-wrap items-center justify-between gap-3 text-xs text-amber-900">
        <div className="flex items-start gap-2.5">
          <AlertTriangle className="w-4 h-4 text-amber-600 shrink-0 mt-0.5" />
          <div>
            <div className="font-bold">امکان فعال‌سازی تغییر سطرها وجود ندارد (کلید اصلی شناسایی نشد)</div>
            <p className="mt-0.5 text-[11px] text-amber-800">
              برای ویرایش و حذف امن سطرها، جدول SQL Server باید دارای Primary Key باشد.
            </p>
          </div>
        </div>
        {onRequestSyncSchema && (
          <button
            type="button"
            onClick={onRequestSyncSchema}
            className="inline-flex items-center gap-1.5 rounded-lg bg-amber-600 px-3 py-1.5 text-[11px] font-bold text-white hover:bg-amber-700 cursor-pointer"
          >
            <RefreshCw className="w-3.5 h-3.5" />
            <span>همگام‌سازی و شناسایی کلید اصلی</span>
          </button>
        )}
      </div>
    )
  }

  return (
    <div className={`rounded-xl border p-4 space-y-4 transition-colors ${policy.enabled ? borderActive : 'border-slate-200 bg-slate-50/70'}`}>
      {/* Master Mode Selector */}
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div>
          <div className="text-xs font-bold text-slate-800 flex items-center gap-1.5">
            <Edit3 className={`w-4 h-4 ${accentColor === 'purple' ? 'text-purple-600' : 'text-blue-600'}`} />
            <span>اعطای مجوز تغییر داده‌های جدول SQL Server به کاربران</span>
          </div>
          <p className="text-[11px] text-slate-500 mt-0.5">
            کلید اصلی شناسایی‌شده:{' '}
            <span className="font-mono font-bold text-slate-700" dir="ltr">
              {detectedPkColumns.join(', ')}
            </span>
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <label
            className={`text-[11px] flex items-center gap-1.5 cursor-pointer rounded-xl border px-3 py-1.5 font-bold transition-colors ${!policy.enabled
                ? 'border-slate-400 bg-white text-slate-800 shadow-2xs'
                : 'border-slate-200 bg-white/60 text-slate-500 hover:bg-white'
              }`}
          >
            <input
              type="radio"
              name="sqlRowEditEnabledMode"
              checked={!policy.enabled}
              onChange={() => toggleEnabled(false)}
              disabled={!isEligible}
              className={toggleAccent}
            />
            <span>فقط خواندنی (Read-Only)</span>
          </label>
          <label
            className={`text-[11px] flex items-center gap-1.5 cursor-pointer rounded-xl border px-3 py-1.5 font-bold transition-colors ${policy.enabled
                ? accentColor === 'purple'
                  ? 'border-purple-500 bg-purple-600 text-white shadow-xs'
                  : 'border-blue-500 bg-blue-600 text-white shadow-xs'
                : 'border-slate-200 bg-white text-slate-700 hover:border-blue-300 hover:bg-blue-50/40'
              }`}
          >
            <input
              type="radio"
              name="sqlRowEditEnabledMode"
              checked={policy.enabled}
              onChange={() => toggleEnabled(true)}
              disabled={!isEligible}
              className="accent-white"
            />
            <span>فعال‌سازی تغییر سطرها (ویرایش / افزودن / حذف)</span>
          </label>
        </div>
      </div>

      {!policy.enabled && (
        <p className="text-[11px] text-slate-500 pt-1 border-t border-slate-200/70">
          برای انتخاب عملیات مجاز (UPDATE / INSERT / DELETE)، تعیین نقش‌ها و کاربران مجاز و مشخص کردن ستون‌های قابل ویرایش، گزینه{' '}
          <button
            type="button"
            onClick={() => toggleEnabled(true)}
            className={`font-bold underline cursor-pointer ${accentColor === 'purple' ? 'text-purple-700' : 'text-blue-700'}`}
          >
            «فعال‌سازی تغییر سطرها»
          </button>{' '}
          را انتخاب کنید.
        </p>
      )}

      {policy.enabled && (
        <div className="space-y-4 pt-2 border-t border-slate-200/80 animate-in fade-in duration-150">
          {/* 1. Allowed CRUD Operations */}
          <div className="space-y-2">
            <span className="text-[11px] font-bold text-slate-700 block">عملیات مجاز روی سطرها:</span>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-2 text-xs">
              <label className={`flex items-center gap-2 rounded-xl border p-2.5 cursor-pointer transition-colors ${policy.allowUpdate ? 'bg-white border-emerald-400 text-emerald-900 font-bold shadow-2xs' : 'bg-white/70 border-slate-200 text-slate-600'
                }`}>
                <input
                  type="checkbox"
                  checked={policy.allowUpdate}
                  onChange={(e) => onPolicyChange({ ...policy, allowUpdate: e.target.checked })}
                  className="h-4 w-4 rounded border-slate-300 text-emerald-600 cursor-pointer"
                />
                <Edit3 className="w-3.5 h-3.5 text-emerald-600 shrink-0" />
                <span>ویرایش سطر (UPDATE)</span>
              </label>

              <label className={`flex items-center gap-2 rounded-xl border p-2.5 cursor-pointer transition-colors ${policy.allowInsert ? 'bg-white border-blue-400 text-blue-900 font-bold shadow-2xs' : 'bg-white/70 border-slate-200 text-slate-600'
                }`}>
                <input
                  type="checkbox"
                  checked={policy.allowInsert}
                  onChange={(e) => onPolicyChange({ ...policy, allowInsert: e.target.checked })}
                  className="h-4 w-4 rounded border-slate-300 text-blue-600 cursor-pointer"
                />
                <PlusSquare className="w-3.5 h-3.5 text-blue-600 shrink-0" />
                <span>افزودن سطر (INSERT)</span>
              </label>

              <label className={`flex items-center gap-2 rounded-xl border p-2.5 cursor-pointer transition-colors ${policy.allowDelete ? 'bg-white border-rose-400 text-rose-900 font-bold shadow-2xs' : 'bg-white/70 border-slate-200 text-slate-600'
                }`}>
                <input
                  type="checkbox"
                  checked={policy.allowDelete}
                  onChange={(e) => onPolicyChange({ ...policy, allowDelete: e.target.checked })}
                  className="h-4 w-4 rounded border-slate-300 text-rose-600 cursor-pointer"
                />
                <Trash2 className="w-3.5 h-3.5 text-rose-600 shrink-0" />
                <span>حذف سطر (DELETE)</span>
              </label>
            </div>
          </div>

          {/* 2. Allowed Roles */}
          <div className="rounded-xl border border-slate-200 bg-white p-3 space-y-2">
            <div className="flex items-center justify-between">
              <span className="text-[11px] font-bold text-slate-700 flex items-center gap-1.5">
                <ShieldCheck className="w-3.5 h-3.5 text-amber-600" />
                <span>نقش‌های سازمانی مجاز برای تغییر سطرها:</span>
              </span>
              <span className="text-[10px] text-slate-500">مدیر ارشد (Admin) همیشه دسترسی دارد</span>
            </div>
            <div className="flex flex-wrap gap-1.5">
              {organizationalRoles.map((r) => {
                const isSelected = (policy.allowedRoles || []).some(
                  (sr) => sr.toLowerCase() === r.key.toLowerCase()
                )
                return (
                  <button
                    key={r.key}
                    type="button"
                    onClick={() =>
                      onPolicyChange({
                        ...policy,
                        allowedRoles: toggleRoleSelection(policy.allowedRoles || [], r.key),
                      })
                    }
                    className={`inline-flex items-center gap-1 rounded-lg px-2.5 py-1 text-[11px] font-bold border transition-colors cursor-pointer ${isSelected ? pillActive : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100'
                      }`}
                  >
                    <span>{r.label}</span>
                    {isSelected && <Check className="w-3 h-3" />}
                  </button>
                )
              })}
            </div>
          </div>

          {/* 3. Specific Allowed Users */}
          <div className="rounded-xl border border-slate-200 bg-white p-3 space-y-2.5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-[11px] font-bold text-slate-700 flex items-center gap-1.5">
                <Users className="w-3.5 h-3.5 text-indigo-600" />
                <span>کاربران خاص مجاز (اختیاری — علاوه بر نقش‌های بالا):</span>
              </span>
              <span className="text-[10px] font-bold text-indigo-700 bg-indigo-50 px-2 py-0.5 rounded-full">
                {toPersianDigits((policy.allowedUserIds || []).length)} کاربر منتخب
              </span>
            </div>

            {selectedUsers.length > 0 && (
              <div className="flex flex-wrap gap-1.5">
                {selectedUsers.map((u) => (
                  <span
                    key={u.id}
                    className="inline-flex items-center gap-1 rounded-lg bg-indigo-50 border border-indigo-200 px-2 py-1 text-[11px] font-semibold text-indigo-900"
                  >
                    <span>{getUserDisplayName(u)}</span>
                    <span className="text-[10px] text-indigo-600">({getRolePersianName(u.role)})</span>
                    <button
                      type="button"
                      onClick={() => toggleUser(u.id)}
                      className="text-indigo-500 hover:text-rose-600 cursor-pointer"
                    >
                      <X className="w-3 h-3" />
                    </button>
                  </span>
                ))}
              </div>
            )}

            <div className="relative">
              <Search className="absolute right-2.5 top-2 h-3.5 w-3.5 text-slate-400" />
              <input
                type="text"
                value={userSearch}
                onChange={(e) => setUserSearch(e.target.value)}
                placeholder="جستجوی نام، نام کاربری یا نقش کاربر..."
                className="w-full rounded-lg border border-slate-200 py-1.5 pr-8 pl-3 text-[11px] text-slate-700 focus:border-blue-500 focus:outline-hidden"
              />
            </div>

            {loadingUsers ? (
              <div className="text-[11px] text-slate-400 py-2">در حال بارگذاری فهرست کاربران...</div>
            ) : userLoadError ? (
              <div className="text-[11px] text-rose-600 py-1">{userLoadError}</div>
            ) : (
              <div className="max-h-36 overflow-y-auto divide-y divide-slate-100 rounded-lg border border-slate-100">
                {filteredUsers.map((u) => {
                  const checked = (policy.allowedUserIds || []).includes(u.id)
                  return (
                    <label
                      key={u.id}
                      className={`flex items-center justify-between gap-2 px-2.5 py-1.5 text-[11px] cursor-pointer hover:bg-slate-50 ${checked ? 'bg-indigo-50/50' : ''
                        }`}
                    >
                      <div className="flex items-center gap-2 min-w-0">
                        <input
                          type="checkbox"
                          checked={checked}
                          onChange={() => toggleUser(u.id)}
                          className="h-3.5 w-3.5 rounded border-slate-300 text-indigo-600 cursor-pointer"
                        />
                        <span className="font-semibold text-slate-800 truncate">{getUserDisplayName(u)}</span>
                        <span className="font-mono text-[10px] text-slate-400" dir="ltr">
                          @{u.username}
                        </span>
                      </div>
                      <span className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[10px] text-slate-600 shrink-0">
                        {getRolePersianName(u.role)}
                      </span>
                    </label>
                  )
                })}
              </div>
            )}
          </div>

          {/* 4. Editable Columns Selector */}
          <div className="rounded-xl border border-slate-200 bg-white p-3 space-y-2.5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-[11px] font-bold text-slate-700 flex items-center gap-1.5">
                <Columns3 className="w-3.5 h-3.5 text-emerald-600" />
                <span>ستون‌های قابل ویرایش ({toPersianDigits(editableCount)} ستون انتخاب‌شده):</span>
              </span>
              <div className="flex items-center gap-1.5">
                <button
                  type="button"
                  onClick={() => setAllColumnsEditable(true)}
                  className="rounded-lg border border-emerald-200 bg-emerald-50 px-2 py-1 text-[10px] font-bold text-emerald-700 hover:bg-emerald-100 cursor-pointer"
                >
                  انتخاب همه ستون‌های مجاز
                </button>
                <button
                  type="button"
                  onClick={() => setAllColumnsEditable(false)}
                  className="rounded-lg border border-slate-200 bg-slate-50 px-2 py-1 text-[10px] font-bold text-slate-600 hover:bg-slate-100 cursor-pointer"
                >
                  لغو همه
                </button>
              </div>
            </div>

            <div className="relative">
              <Search className="absolute right-2.5 top-2 h-3.5 w-3.5 text-slate-400" />
              <input
                type="text"
                value={colSearch}
                onChange={(e) => setColSearch(e.target.value)}
                placeholder="جستجوی ستون..."
                className="w-full rounded-lg border border-slate-200 py-1.5 pr-8 pl-3 text-[11px] text-slate-700 focus:border-blue-500 focus:outline-hidden"
              />
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-1.5 max-h-44 overflow-y-auto p-0.5">
              {filteredColumns.map((col) => {
                const locked = Boolean(col.isPrimaryKey || isColumnReadOnlyInSql(col))
                const checked = !locked && Boolean(col.isEditable)
                const lockLabel = col.isPrimaryKey
                  ? 'کلید اصلی'
                  : col.isIdentity
                    ? 'Identity'
                    : col.isComputed
                      ? 'محاسباتی'
                      : 'فقط‌خواندنی'

                return (
                  <label
                    key={col.fieldName}
                    className={`flex items-center justify-between gap-2 rounded-lg border px-2.5 py-1.5 text-[11px] ${locked
                        ? 'border-slate-200 bg-slate-50 text-slate-400 cursor-not-allowed'
                        : checked
                          ? 'border-emerald-300 bg-emerald-50/60 text-emerald-950 font-semibold cursor-pointer'
                          : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer'
                      }`}
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <input
                        type="checkbox"
                        checked={checked}
                        disabled={locked}
                        onChange={() => toggleColumnEditable(col.fieldName)}
                        className="h-3.5 w-3.5 rounded border-slate-300 text-emerald-600 cursor-pointer disabled:opacity-50"
                      />
                      <span className="truncate">{col.persianLabel}</span>
                    </div>
                    {locked ? (
                      <span className="inline-flex items-center gap-0.5 rounded bg-slate-200/80 px-1.5 py-0.5 text-[9px] font-bold text-slate-600 shrink-0">
                        <Lock className="w-2.5 h-2.5" />
                        <span>{lockLabel}</span>
                      </span>
                    ) : (
                      <span className="font-mono text-[9px] text-slate-400 shrink-0" dir="ltr">
                        {col.sqlDataType || col.originalHeader}
                      </span>
                    )}
                  </label>
                )
              })}
            </div>
          </div>

          <div className="flex items-start gap-2 rounded-lg bg-amber-50/80 border border-amber-200 px-3 py-2 text-[11px] text-amber-900">
            <Info className="w-3.5 h-3.5 text-amber-600 shrink-0 mt-0.5" />
            <span>
              توجه: نام کاربری ذخیره‌شده در اتصال SQL Server باید در سرور مقصد دارای مجوز نوشتن (UPDATE / INSERT / DELETE) روی این جدول باشد. تمامی تغییرات در تاریخچه ممیزی سامانه (Audit Logs) ثبت می‌شوند.
            </span>
          </div>
        </div>
      )}
    </div>
  )
}
