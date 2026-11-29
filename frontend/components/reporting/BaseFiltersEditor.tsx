'use client'

import React from 'react'
import { Plus, Trash2, Filter } from 'lucide-react'
import type { CustomDatasetColumn } from '@/types/customDataset'
import type { BaseFilterCondition } from '@/types/sqlServerReport'

interface BaseFiltersEditorProps {
  columns: CustomDatasetColumn[]
  filters: BaseFilterCondition[]
  onChange: (next: BaseFilterCondition[]) => void
  accentColor?: 'blue' | 'purple'
}

const OPERATORS: { value: BaseFilterCondition['operator']; label: string; needsValue: boolean }[] = [
  { value: 'equals', label: 'برابر با (=)', needsValue: true },
  { value: 'notequals', label: 'مخالف با (≠)', needsValue: true },
  { value: 'contains', label: 'شامل متن', needsValue: true },
  { value: 'startswith', label: 'شروع با', needsValue: true },
  { value: 'greaterthan', label: 'بزرگتر از (>)', needsValue: true },
  { value: 'greaterorequal', label: 'بزرگتر مساوی (≥)', needsValue: true },
  { value: 'lessthan', label: 'کوچکتر از (<)', needsValue: true },
  { value: 'lessorequal', label: 'کوچکتر مساوی (≤)', needsValue: true },
  { value: 'isnull', label: 'خالی باشد (NULL)', needsValue: false },
  { value: 'isnotnull', label: 'خالی نباشد', needsValue: false },
]

export function BaseFiltersEditor({
  columns,
  filters,
  onChange,
  accentColor = 'blue',
}: BaseFiltersEditorProps) {
  const handleAdd = () => {
    const defaultField = columns[0]?.fieldName || ''
    if (!defaultField) return
    onChange([...filters, { fieldName: defaultField, operator: 'equals', value: '' }])
  }

  const handleUpdate = (idx: number, patch: Partial<BaseFilterCondition>) => {
    const next = filters.map((item, i) => (i === idx ? { ...item, ...patch } : item))
    onChange(next)
  }

  const handleRemove = (idx: number) => {
    onChange(filters.filter((_, i) => i !== idx))
  }

  const btnColor =
    accentColor === 'purple'
      ? 'bg-purple-50 text-purple-700 border-purple-200 hover:bg-purple-100'
      : 'bg-blue-50 text-blue-700 border-blue-200 hover:bg-blue-100'

  return (
    <div className="rounded-xl border border-slate-200 bg-slate-50/60 p-4 space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <Filter className="h-4 w-4 text-blue-600" />
          <div>
            <h4 className="text-xs font-bold text-slate-800">شروط پیش‌فرض و ثابت گزارش (Base WHERE Filters)</h4>
            <p className="text-[11px] text-slate-500">
              این شروط به‌صورت خودکار در تمام اجراهای گزارش روی سرور SQL اعمال می‌شوند.
            </p>
          </div>
        </div>
        <button
          type="button"
          onClick={handleAdd}
          disabled={columns.length === 0}
          className={`inline-flex items-center gap-1 rounded-lg border px-2.5 py-1.5 text-xs font-bold transition-colors cursor-pointer disabled:opacity-50 ${btnColor}`}
        >
          <Plus className="h-3.5 w-3.5" />
          <span>افزودن شرط</span>
        </button>
      </div>

      {filters.length === 0 ? (
        <div className="text-[11px] text-slate-400 py-1">
          شرط ثابتی تعریف نشده است (همه رکوردهای جدول/نما نمایش داده می‌شوند).
        </div>
      ) : (
        <div className="space-y-2">
          {filters.map((f, idx) => {
            const opMeta = OPERATORS.find((o) => o.value === f.operator)
            const needsVal = opMeta ? opMeta.needsValue : true
            return (
              <div key={idx} className="grid grid-cols-1 sm:grid-cols-12 gap-2 items-center bg-white p-2 rounded-xl border border-slate-200">
                <select
                  value={f.fieldName}
                  onChange={(e) => handleUpdate(idx, { fieldName: e.target.value })}
                  className="sm:col-span-4 rounded-lg border border-slate-200 px-2.5 py-1.5 text-xs font-semibold text-slate-700 bg-white"
                >
                  {columns.map((c) => (
                    <option key={c.fieldName} value={c.fieldName}>
                      {c.persianLabel} ({c.originalHeader})
                    </option>
                  ))}
                </select>

                <select
                  value={f.operator}
                  onChange={(e) =>
                    handleUpdate(idx, { operator: e.target.value as BaseFilterCondition['operator'] })
                  }
                  className="sm:col-span-3 rounded-lg border border-slate-200 px-2.5 py-1.5 text-xs text-slate-700 bg-white"
                >
                  {OPERATORS.map((op) => (
                    <option key={op.value} value={op.value}>
                      {op.label}
                    </option>
                  ))}
                </select>

                <input
                  type="text"
                  disabled={!needsVal}
                  value={needsVal ? f.value : ''}
                  onChange={(e) => handleUpdate(idx, { value: e.target.value })}
                  placeholder={needsVal ? 'مقدار شرط...' : 'بدون نیاز به مقدار'}
                  className="sm:col-span-4 rounded-lg border border-slate-200 px-2.5 py-1.5 text-xs text-slate-800 disabled:bg-slate-50 disabled:text-slate-400"
                />

                <div className="sm:col-span-1 flex justify-end">
                  <button
                    type="button"
                    onClick={() => handleRemove(idx)}
                    className="p-1.5 rounded-lg text-rose-500 hover:bg-rose-50 cursor-pointer"
                    title="حذف شرط"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              </div>
            )
          })}
        </div>
      )}
    </div>
  )
}
