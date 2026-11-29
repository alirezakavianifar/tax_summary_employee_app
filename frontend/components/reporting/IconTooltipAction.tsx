'use client'

import React from 'react'
import Link from 'next/link'

export interface FloatingTooltipBadgeProps {
  label: string
  /** Show tooltip whenever a child control (e.g. a `<select>`) is focused. */
  showOnFocusWithin?: boolean
  /** Optional class override for positioning or visibility suppression (e.g. while a menu is open). */
  className?: string
}

/**
 * Dark pill tooltip anchored above a `group/action` parent trigger on hover or keyboard focus.
 */
export function FloatingTooltipBadge({
  label,
  showOnFocusWithin = false,
  className = '',
}: FloatingTooltipBadgeProps) {
  const focusWithinClasses = showOnFocusWithin
    ? 'group-focus-within/action:opacity-100 group-focus-within/action:translate-y-0'
    : ''

  return (
    <span
      role="tooltip"
      className={`pointer-events-none absolute bottom-full left-1/2 -translate-x-1/2 mb-2 px-2.5 py-1 rounded-lg bg-slate-900 text-white text-[11px] font-bold whitespace-nowrap shadow-lg opacity-0 translate-y-1 group-hover/action:opacity-100 group-hover/action:translate-y-0 group-focus-visible/action:opacity-100 group-focus-visible/action:translate-y-0 ${focusWithinClasses} transition-all duration-150 z-40 ${className}`}
    >
      {label}
      <span className="absolute top-full left-1/2 -translate-x-1/2 border-4 border-transparent border-t-slate-900" />
    </span>
  )
}

export interface IconTooltipActionProps {
  label: string
  ariaLabel?: string
  ariaExpanded?: boolean
  size?: 'sm' | 'md'
  className: string
  children: React.ReactNode
  onClick?: () => void
  href?: string
  asStatus?: boolean
  disabled?: boolean
}

/**
 * Compact icon-only action control (button, link, or status badge) with an instant
 * floating Persian tooltip on hover/focus, saving horizontal space with zero layout shift.
 */
export function IconTooltipAction({
  label,
  ariaLabel,
  ariaExpanded,
  size = 'sm',
  className,
  children,
  onClick,
  href,
  asStatus = false,
  disabled = false,
}: IconTooltipActionProps) {
  const sizeClass = size === 'md' ? 'w-9 h-9' : 'w-8 h-8'
  const baseClass = `group/action relative inline-flex items-center justify-center ${sizeClass} rounded-xl transition-all shrink-0 focus:outline-none focus-visible:ring-2`

  const tooltip = <FloatingTooltipBadge label={label} />

  if (asStatus) {
    return (
      <span
        tabIndex={0}
        aria-label={ariaLabel || label}
        className={`${baseClass} focus-visible:ring-emerald-500/40 ${className}`}
      >
        {children}
        {tooltip}
      </span>
    )
  }

  if (href) {
    return (
      <Link
        href={href}
        aria-label={ariaLabel || label}
        className={`${baseClass} focus-visible:ring-amber-500/40 ${className}`}
      >
        {children}
        {tooltip}
      </Link>
    )
  }

  return (
    <button
      type="button"
      onClick={onClick}
      disabled={disabled}
      aria-label={ariaLabel || label}
      aria-expanded={ariaExpanded}
      className={`${baseClass} ${disabled ? 'opacity-50 cursor-not-allowed' : 'cursor-pointer'} focus-visible:ring-amber-500/40 ${className}`}
    >
      {children}
      {!disabled && tooltip}
    </button>
  )
}
