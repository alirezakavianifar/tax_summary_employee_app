'use client'

import React, { useState, useEffect, useRef } from 'react'
import { Check, Pencil, RotateCcw, X } from 'lucide-react'

interface InlineEditableTextProps {
  value: string
  defaultValue: string
  isEditMode: boolean
  onSave: (nextValue: string) => Promise<void> | void
  className?: string
  inputClassName?: string
  placeholder?: string
  allowEmpty?: boolean
  maxLength?: number
  asSpan?: boolean
}

export function InlineEditableText({
  value,
  defaultValue,
  isEditMode,
  onSave,
  className = '',
  inputClassName = '',
  placeholder,
  allowEmpty = true,
  maxLength = 180,
}: InlineEditableTextProps) {
  const [editing, setEditing] = useState(false)
  const [draft, setDraft] = useState(value)
  const [saving, setSaving] = useState(false)
  const inputRef = useRef<HTMLInputElement | null>(null)

  useEffect(() => {
    if (!editing) setDraft(value)
  }, [value, editing])

  useEffect(() => {
    if (editing) {
      const t = window.setTimeout(() => {
        inputRef.current?.focus()
        inputRef.current?.select()
      }, 20)
      return () => window.clearTimeout(t)
    }
  }, [editing])

  useEffect(() => {
    if (!isEditMode && editing) {
      setEditing(false)
      setDraft(value)
    }
  }, [isEditMode, editing, value])

  if (!isEditMode) {
    return <span className={className}>{value}</span>
  }

  const commit = async (nextRaw: string) => {
    const trimmed = nextRaw.trim()
    if (!allowEmpty && !trimmed) {
      setEditing(false)
      setDraft(value)
      return
    }
    if (trimmed === value.trim()) {
      setEditing(false)
      return
    }
    try {
      setSaving(true)
      await onSave(trimmed)
      setEditing(false)
    } catch {
      // Keep editor open on failure so user can retry
    } finally {
      setSaving(false)
    }
  }

  const isCustomized = value.trim() !== defaultValue.trim()

  if (editing) {
    return (
      <span
        className="inline-flex items-center gap-1 align-middle"
        onClick={(e) => e.stopPropagation()}
        onMouseDown={(e) => e.stopPropagation()}
      >
        <input
          ref={inputRef}
          type="text"
          value={draft}
          maxLength={maxLength}
          disabled={saving}
          placeholder={placeholder || defaultValue}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={(e) => {
            e.stopPropagation()
            if (e.key === 'Enter') {
              e.preventDefault()
              void commit(draft)
            } else if (e.key === 'Escape') {
              e.preventDefault()
              setEditing(false)
              setDraft(value)
            }
          }}
          className={`px-2 py-0.5 text-xs font-bold text-slate-900 bg-white border border-amber-400 rounded-md shadow-xs focus:outline-none focus:ring-2 focus:ring-amber-500/40 min-w-[110px] ${inputClassName}`}
        />
        <span
          role="button"
          tabIndex={0}
          onClick={(e) => {
            e.stopPropagation()
            void commit(draft)
          }}
          onKeyDown={(e) => {
            if (e.key === 'Enter' || e.key === ' ') {
              e.preventDefault()
              e.stopPropagation()
              void commit(draft)
            }
          }}
          title="ذخیره (Enter)"
          className="p-0.5 rounded bg-emerald-600 hover:bg-emerald-700 text-white cursor-pointer shrink-0"
        >
          <Check className="w-3 h-3" />
        </span>
        <span
          role="button"
          tabIndex={0}
          onClick={(e) => {
            e.stopPropagation()
            setEditing(false)
            setDraft(value)
          }}
          onKeyDown={(e) => {
            if (e.key === 'Enter' || e.key === ' ') {
              e.preventDefault()
              e.stopPropagation()
              setEditing(false)
              setDraft(value)
            }
          }}
          title="انصراف (Esc)"
          className="p-0.5 rounded bg-slate-200 hover:bg-slate-300 text-slate-700 cursor-pointer shrink-0"
        >
          <X className="w-3 h-3" />
        </span>
        {isCustomized && (
          <span
            role="button"
            tabIndex={0}
            onClick={(e) => {
              e.stopPropagation()
              void commit('')
            }}
            onKeyDown={(e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault()
                e.stopPropagation()
                void commit('')
              }
            }}
            title="بازگردانی به متن پیش‌فرض"
            className="p-0.5 rounded bg-amber-100 hover:bg-amber-200 text-amber-800 cursor-pointer shrink-0"
          >
            <RotateCcw className="w-3 h-3" />
          </span>
        )}
      </span>
    )
  }

  return (
    <span
      role="button"
      tabIndex={0}
      onClick={(e) => {
        e.preventDefault()
        e.stopPropagation()
        setEditing(true)
      }}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault()
          e.stopPropagation()
          setEditing(true)
        }
      }}
      title="کلیک برای ویرایش متن"
      className={`inline-flex items-center gap-1 rounded px-1 -mx-1 border border-dashed border-amber-400/80 bg-amber-50/40 hover:bg-amber-100/70 text-inherit cursor-text transition-colors ${className}`}
    >
      <span>{value}</span>
      <Pencil className="w-2.5 h-2.5 text-amber-600 shrink-0 opacity-80" />
    </span>
  )
}
