'use client'

import React, { useEffect, useRef, useState } from 'react'
import { Loader2, Sparkles, X } from 'lucide-react'
import { useMenuSettings } from '@/contexts/MenuSettingsContext'
import { llmApi, LlmHealthResponse } from '@/lib/api/llm'

export interface AiActionButtonProps {
  actionKey: string
  label: string
  onRun: (signal: AbortSignal) => Promise<void>
  hideWhenUnavailable?: boolean
  disabled?: boolean
  size?: 'sm' | 'md'
  className?: string
  title?: string
}

function isAbortError(err: unknown): boolean {
  if (!err || typeof err !== 'object') return false
  const e = err as { name?: string; code?: string }
  return e.name === 'AbortError' || e.name === 'CanceledError' || e.code === 'ERR_CANCELED'
}

/**
 * Reusable RBAC-gated button for embedded local offline LLM micro-actions.
 * - Checks MenuSettings permission (`actionKey`)
 * - Checks backend-cached `/api/llm/health` (never hits Ollama directly)
 * - Shows calm CPU-processing state with explicit Cancel (`AbortController`)
 */
export function AiActionButton({
  actionKey,
  label,
  onRun,
  hideWhenUnavailable = true,
  disabled = false,
  size = 'sm',
  className = '',
  title,
}: AiActionButtonProps) {
  const { isActionVisible } = useMenuSettings()
  const hasPermission = isActionVisible(actionKey)

  const [health, setHealth] = useState<LlmHealthResponse | null>(null)
  const [isRunning, setIsRunning] = useState(false)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const abortRef = useRef<AbortController | null>(null)

  useEffect(() => {
    if (!hasPermission) return
    let active = true
    llmApi.getHealth().then((res) => {
      if (active) setHealth(res)
    })
    return () => {
      active = false
      abortRef.current?.abort()
    }
  }, [hasPermission])

  if (!hasPermission) return null

  const isAvailable = Boolean(health?.enabled && health?.healthy)
  if (!isAvailable && hideWhenUnavailable) return null

  const handleClick = async () => {
    if (isRunning || disabled || !isAvailable) return
    setErrorMessage(null)
    const controller = new AbortController()
    abortRef.current = controller
    setIsRunning(true)
    try {
      await onRun(controller.signal)
    } catch (err) {
      if (!isAbortError(err)) {
        const msg =
          (err as { response?: { data?: { error?: string; message?: string } }; message?: string })
            ?.response?.data?.error ||
          (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
          'سرویس هوش مصنوعی محلی موقتاً در دسترس نیست.'
        setErrorMessage(msg)
      }
    } finally {
      if (abortRef.current === controller) {
        abortRef.current = null
      }
      setIsRunning(false)
    }
  }

  const handleCancel = () => {
    abortRef.current?.abort()
  }

  const sizeClasses =
    size === 'sm' ? 'px-2.5 py-1 text-xs gap-1.5' : 'px-3.5 py-2 text-sm gap-2'

  return (
    <div className="inline-flex flex-col items-start gap-1">
      <div className="inline-flex items-center gap-1.5">
        <button
          type="button"
          onClick={handleClick}
          disabled={disabled || isRunning || !isAvailable}
          title={
            !isAvailable
              ? 'سرویس هوش مصنوعی آفلاین فعال نیست'
              : title || 'پردازش روی سرور داخلی بدون ارسال اطلاعات به خارج'
          }
          className={`inline-flex items-center font-bold rounded-lg border transition-colors ${sizeClasses} ${
            isAvailable && !disabled
              ? 'bg-indigo-50 text-indigo-800 border-indigo-200 hover:bg-indigo-100 cursor-pointer'
              : 'bg-slate-100 text-slate-400 border-slate-200 cursor-not-allowed'
          } ${className}`}
        >
          {isRunning ? (
            <>
              <Loader2 className="w-3.5 h-3.5 animate-spin shrink-0" />
              <span>در حال پردازش روی سرور داخلی...</span>
            </>
          ) : (
            <>
              <Sparkles className="w-3.5 h-3.5 shrink-0" />
              <span>{label}</span>
            </>
          )}
        </button>

        {isRunning && (
          <button
            type="button"
            onClick={handleCancel}
            className="inline-flex items-center gap-1 px-2 py-1 text-xs font-medium text-rose-700 bg-rose-50 border border-rose-200 rounded-lg hover:bg-rose-100 cursor-pointer"
            title="لغو پردازش"
          >
            <X className="w-3.5 h-3.5" />
            <span>لغو</span>
          </button>
        )}
      </div>

      {errorMessage && (
        <span className="text-[11px] text-rose-700" role="alert">
          {errorMessage}
        </span>
      )}
    </div>
  )
}
