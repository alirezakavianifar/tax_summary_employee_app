'use client'

import React, { useEffect, useState, useCallback, useLayoutEffect, useRef } from 'react'
import { usePathname, useRouter } from 'next/navigation'
import {
  X,
  ChevronLeft,
  ChevronRight,
  Lightbulb,
  CheckCircle2,
  Compass,
} from 'lucide-react'
import { useHelp } from '@/contexts/HelpContext'

interface TargetRect {
  top: number
  left: number
  width: number
  height: number
}

const SPOTLIGHT_PADDING = 8
const POPOVER_GAP = 14
const POPOVER_WIDTH = 340
const VIEWPORT_MARGIN = 16

function findVisibleTarget(targetKey?: string): HTMLElement | null {
  if (!targetKey || typeof document === 'undefined') return null
  const el = document.querySelector<HTMLElement>(`[data-tour="${targetKey}"]`)
  if (!el) return null
  const rect = el.getBoundingClientRect()
  if (rect.width === 0 || rect.height === 0) return null
  const style = window.getComputedStyle(el)
  if (style.display === 'none' || style.visibility === 'hidden') return null
  return el
}

function toPersianDigits(num: number): string {
  return String(num).replace(/\d/g, (d) => '۰۱۲۳۴۵۶۷۸۹'[Number(d)])
}

export default function InteractiveTourOverlay() {
  const { activeTour, currentStepIndex, nextStep, prevStep, endTour } = useHelp()
  const router = useRouter()
  const pathname = usePathname()

  const [targetRect, setTargetRect] = useState<TargetRect | null>(null)
  const [isWaitingForRoute, setIsWaitingForRoute] = useState(false)
  const [popoverSize, setPopoverSize] = useState({ width: POPOVER_WIDTH, height: 220 })
  const popoverRef = useRef<HTMLDivElement>(null)
  const directionRef = useRef<'forward' | 'backward'>('forward')

  const step = activeTour?.steps[currentStepIndex] ?? null

  // Handle cross-page navigation if the active step specifies a different route
  useEffect(() => {
    if (!activeTour || !step?.route) {
      setIsWaitingForRoute(false)
      return
    }
    const normalizedCurrent = pathname.replace(/\/+$/, '') || '/'
    const normalizedTarget = step.route.replace(/\/+$/, '') || '/'
    if (normalizedCurrent !== normalizedTarget) {
      setIsWaitingForRoute(true)
      setTargetRect(null)
      router.push(step.route)
    } else {
      setIsWaitingForRoute(false)
    }
  }, [activeTour, step, pathname, router])

  const measureTarget = useCallback(() => {
    if (!step?.target) {
      setTargetRect(null)
      return
    }
    const el = findVisibleTarget(step.target)
    if (!el) {
      setTargetRect(null)
      return
    }
    const rect = el.getBoundingClientRect()
    setTargetRect({
      top: Math.max(0, rect.top - SPOTLIGHT_PADDING),
      left: Math.max(0, rect.left - SPOTLIGHT_PADDING),
      width: rect.width + SPOTLIGHT_PADDING * 2,
      height: rect.height + SPOTLIGHT_PADDING * 2,
    })
  }, [step])

  // Locate target element (polling briefly for route transitions/hydration) and scroll it into view
  useEffect(() => {
    if (!activeTour || !step || isWaitingForRoute) return

    if (!step.target) {
      setTargetRect(null)
      return
    }

    let cancelled = false
    let attempts = 0
    const maxAttempts = 16

    const locate = () => {
      if (cancelled) return
      const el = findVisibleTarget(step.target)
      if (el) {
        el.scrollIntoView({ behavior: 'smooth', block: 'center', inline: 'nearest' })
        // Re-measure after smooth scroll settles
        window.setTimeout(() => {
          if (!cancelled) measureTarget()
        }, 250)
        measureTarget()
        return
      }
      attempts += 1
      if (attempts < maxAttempts) {
        window.setTimeout(locate, 120)
      } else if (step.optional) {
        // Gracefully skip hidden or role-restricted targets
        if (directionRef.current === 'backward' && currentStepIndex > 0) {
          prevStep()
        } else {
          nextStep()
        }
      } else {
        setTargetRect(null)
      }
    }

    locate()

    return () => {
      cancelled = true
    }
  }, [activeTour, step, isWaitingForRoute, currentStepIndex, measureTarget, nextStep, prevStep])

  // Keep spotlight aligned on resize and scroll
  useEffect(() => {
    if (!activeTour || !step?.target || isWaitingForRoute) return

    const handleUpdate = () => measureTarget()
    window.addEventListener('resize', handleUpdate)
    window.addEventListener('scroll', handleUpdate, true)

    return () => {
      window.removeEventListener('resize', handleUpdate)
      window.removeEventListener('scroll', handleUpdate, true)
    }
  }, [activeTour, step, isWaitingForRoute, measureTarget])

  // Measure popover card dimensions for viewport clamping
  useLayoutEffect(() => {
    if (!popoverRef.current) return
    const rect = popoverRef.current.getBoundingClientRect()
    if (rect.width > 0 && rect.height > 0) {
      setPopoverSize({ width: rect.width, height: rect.height })
    }
  }, [activeTour, currentStepIndex, targetRect])

  // Keyboard navigation (RTL-aware: ArrowLeft = Next, ArrowRight = Previous, Escape = Close)
  useEffect(() => {
    if (!activeTour) return

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        e.preventDefault()
        endTour(false)
      } else if (e.key === 'ArrowLeft') {
        e.preventDefault()
        directionRef.current = 'forward'
        nextStep()
      } else if (e.key === 'ArrowRight') {
        e.preventDefault()
        directionRef.current = 'backward'
        prevStep()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [activeTour, nextStep, prevStep, endTour])

  if (!activeTour || !step) return null

  const isFirst = currentStepIndex === 0
  const isLast = currentStepIndex === activeTour.steps.length - 1
  const totalSteps = activeTour.steps.length
  const progressPercent = Math.round(((currentStepIndex + 1) / totalSteps) * 100)

  const computePopoverStyle = (): React.CSSProperties => {
    if (typeof window === 'undefined' || !targetRect || step.placement === 'center') {
      return {
        top: '50%',
        left: '50%',
        transform: 'translate(-50%, -50%)',
        width: `min(${POPOVER_WIDTH}px, calc(100vw - ${VIEWPORT_MARGIN * 2}px))`,
      }
    }

    const vw = window.innerWidth
    const vh = window.innerHeight
    const cardW = Math.min(POPOVER_WIDTH, vw - VIEWPORT_MARGIN * 2)
    const cardH = popoverSize.height || 220

    let top = targetRect.top + targetRect.height + POPOVER_GAP
    let left = targetRect.left + targetRect.width / 2 - cardW / 2

    const preferred = step.placement ?? 'bottom'

    if (preferred === 'top') {
      top = targetRect.top - cardH - POPOVER_GAP
      if (top < VIEWPORT_MARGIN) {
        top = targetRect.top + targetRect.height + POPOVER_GAP
      }
    } else if (preferred === 'left') {
      left = targetRect.left - cardW - POPOVER_GAP
      top = targetRect.top + targetRect.height / 2 - cardH / 2
      if (left < VIEWPORT_MARGIN) {
        left = targetRect.left + targetRect.width + POPOVER_GAP
      }
    } else if (preferred === 'right') {
      left = targetRect.left + targetRect.width + POPOVER_GAP
      top = targetRect.top + targetRect.height / 2 - cardH / 2
      if (left + cardW > vw - VIEWPORT_MARGIN) {
        left = targetRect.left - cardW - POPOVER_GAP
      }
    } else {
      // bottom (default), flip to top if insufficient space below
      if (top + cardH > vh - VIEWPORT_MARGIN && targetRect.top - cardH - POPOVER_GAP >= VIEWPORT_MARGIN) {
        top = targetRect.top - cardH - POPOVER_GAP
      }
    }

    // Clamp cleanly inside viewport bounds
    left = Math.max(VIEWPORT_MARGIN, Math.min(left, vw - cardW - VIEWPORT_MARGIN))
    top = Math.max(VIEWPORT_MARGIN, Math.min(top, vh - cardH - VIEWPORT_MARGIN))

    return {
      top: `${top}px`,
      left: `${left}px`,
      width: `${cardW}px`,
    }
  }

  return (
    <div
      className="fixed inset-0 z-[100] no-print print:hidden"
      role="dialog"
      aria-modal="true"
      aria-label={step.title}
    >
      {/* Dimmed Backdrop with optional SVG Spotlight Cutout */}
      <svg
        className="fixed inset-0 w-full h-full pointer-events-auto"
        onClick={() => endTour(false)}
      >
        <defs>
          <mask id="help-spotlight-mask">
            <rect x="0" y="0" width="100%" height="100%" fill="white" />
            {targetRect && (
              <rect
                x={targetRect.left}
                y={targetRect.top}
                width={targetRect.width}
                height={targetRect.height}
                rx="14"
                ry="14"
                fill="black"
              />
            )}
          </mask>
        </defs>
        <rect
          x="0"
          y="0"
          width="100%"
          height="100%"
          fill="rgba(15, 23, 42, 0.58)"
          mask="url(#help-spotlight-mask)"
        />
      </svg>

      {/* Highlight ring around target */}
      {targetRect && (
        <div
          className="fixed pointer-events-none rounded-[14px] ring-2 ring-primary-400 shadow-[0_0_0_4px_rgba(59,130,246,0.28)] transition-all duration-200"
          style={{
            top: targetRect.top,
            left: targetRect.left,
            width: targetRect.width,
            height: targetRect.height,
          }}
        />
      )}

      {/* RTL Popover Card */}
      <div
        ref={popoverRef}
        style={computePopoverStyle()}
        className="fixed z-[101] bg-white rounded-2xl shadow-2xl border border-gray-200/90 overflow-hidden transition-all duration-200"
        dir="rtl"
      >
        {/* Top Progress Bar */}
        <div className="h-1 bg-gray-100 w-full">
          <div
            className="h-full bg-gradient-to-l from-primary-600 to-indigo-500 transition-all duration-300"
            style={{ width: `${progressPercent}%` }}
          />
        </div>

        <div className="p-4 sm:p-5">
          {/* Header */}
          <div className="flex items-start justify-between gap-2 mb-2.5">
            <div className="flex items-center gap-2 min-w-0">
              <div className="w-7 h-7 rounded-lg bg-primary-50 text-primary-600 flex items-center justify-center flex-shrink-0">
                <Compass className="w-4 h-4" />
              </div>
              <div className="min-w-0">
                <span className="block text-[10px] font-bold text-primary-600 truncate">
                  {activeTour.title}
                </span>
                <span className="block text-[10px] text-gray-400 font-medium">
                  مرحله {toPersianDigits(currentStepIndex + 1)} از {toPersianDigits(totalSteps)}
                </span>
              </div>
            </div>
            <button
              type="button"
              onClick={() => endTour(false)}
              aria-label="بستن تور آموزشی"
              className="p-1.5 rounded-lg text-gray-400 hover:text-gray-700 hover:bg-gray-100 transition-colors"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          {/* Body */}
          <h3 className="text-sm font-black text-gray-900 mb-1.5 leading-snug">
            {step.title}
          </h3>
          <p className="text-xs text-gray-600 leading-relaxed">
            {isWaitingForRoute ? 'در حال انتقال به صفحه مربوطه...' : step.content}
          </p>

          {step.tip && !isWaitingForRoute && (
            <div className="mt-3 flex items-start gap-2 p-2.5 rounded-xl bg-amber-50 border border-amber-200/70 text-[11px] text-amber-900 leading-relaxed">
              <Lightbulb className="w-3.5 h-3.5 text-amber-600 flex-shrink-0 mt-0.5" />
              <span>{step.tip}</span>
            </div>
          )}

          {/* Footer Controls */}
          <div className="mt-4 pt-3 border-t border-gray-100 flex items-center justify-between gap-2">
            <button
              type="button"
              onClick={() => endTour(false)}
              className="text-[11px] font-medium text-gray-400 hover:text-gray-700 transition-colors"
            >
              رد کردن تور
            </button>

            <div className="flex items-center gap-1.5">
              {!isFirst && (
                <button
                  type="button"
                  onClick={() => {
                    directionRef.current = 'backward'
                    prevStep()
                  }}
                  className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg border border-gray-200 text-xs font-bold text-gray-700 hover:bg-gray-50 transition-colors"
                >
                  <ChevronRight className="w-3.5 h-3.5" />
                  قبلی
                </button>
              )}

              <button
                type="button"
                onClick={() => {
                  directionRef.current = 'forward'
                  nextStep()
                }}
                className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-primary-600 hover:bg-primary-700 text-white text-xs font-bold shadow-sm transition-colors"
              >
                {isLast ? (
                  <>
                    <CheckCircle2 className="w-3.5 h-3.5" />
                    پایان
                  </>
                ) : (
                  <>
                    بعدی
                    <ChevronLeft className="w-3.5 h-3.5" />
                  </>
                )}
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}
