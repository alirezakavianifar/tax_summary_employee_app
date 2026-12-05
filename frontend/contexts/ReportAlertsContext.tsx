'use client'

import React, { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import { useAuth } from './AuthContext'
import { reportingApi } from '@/lib/api/reporting'
import { sqlServerReportApi } from '@/lib/api/sqlServerReport'
import type { AdminReportFreshnessSummary } from '@/types/reporting'

interface ReportAlertsContextType {
  summary: AdminReportFreshnessSummary | null
  isLoading: boolean
  busyCode: string | null
  error: string | null
  refreshAlerts: (force?: boolean) => Promise<void>
  markRefreshed: (code: string) => Promise<void>
  snoozeReport: (code: string, days: number) => Promise<void>
  exemptReport: (code: string) => Promise<void>
  syncSqlSchema: (code: string) => Promise<void>
}

const ReportAlertsContext = createContext<ReportAlertsContextType | undefined>(undefined)

const FOCUS_REFRESH_THROTTLE_MS = 60_000

export function ReportAlertsProvider({ children }: { children: React.ReactNode }) {
  const { user, isAuthenticated } = useAuth()
  const isAdmin = isAuthenticated && user?.role === 'Admin'

  const [summary, setSummary] = useState<AdminReportFreshnessSummary | null>(null)
  const [isLoading, setIsLoading] = useState(false)
  const [busyCode, setBusyCode] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const lastFetchAtRef = useRef<number>(0)

  const refreshAlerts = useCallback(
    async (force = true) => {
      if (!isAdmin) {
        setSummary(null)
        return
      }

      const now = Date.now()
      if (!force && now - lastFetchAtRef.current < FOCUS_REFRESH_THROTTLE_MS) {
        return
      }

      try {
        setIsLoading(true)
        setError(null)
        const data = await reportingApi.getAdminFreshnessAlerts()
        setSummary(data)
        lastFetchAtRef.current = Date.now()
      } catch (err: any) {
        setError(err?.response?.data?.error || 'خطا در بررسی وضعیت تازگی گزارش‌ها')
      } finally {
        setIsLoading(false)
      }
    },
    [isAdmin]
  )

  useEffect(() => {
    if (isAdmin) {
      refreshAlerts(true)
    } else {
      setSummary(null)
      lastFetchAtRef.current = 0
    }
  }, [isAdmin, refreshAlerts])

  useEffect(() => {
    if (!isAdmin || typeof window === 'undefined') return
    const handleFocus = () => {
      refreshAlerts(false)
    }
    window.addEventListener('focus', handleFocus)
    return () => window.removeEventListener('focus', handleFocus)
  }, [isAdmin, refreshAlerts])

  const markRefreshed = useCallback(
    async (code: string) => {
      try {
        setBusyCode(code)
        await reportingApi.markReportRefreshed(code)
        await refreshAlerts(true)
      } finally {
        setBusyCode(null)
      }
    },
    [refreshAlerts]
  )

  const snoozeReport = useCallback(
    async (code: string, days: number) => {
      try {
        setBusyCode(code)
        await reportingApi.updateReportFreshnessSettings(code, { snoozeDays: days })
        await refreshAlerts(true)
      } finally {
        setBusyCode(null)
      }
    },
    [refreshAlerts]
  )

  const exemptReport = useCallback(
    async (code: string) => {
      try {
        setBusyCode(code)
        await reportingApi.updateReportFreshnessSettings(code, { refreshIntervalDays: 0 })
        await refreshAlerts(true)
      } finally {
        setBusyCode(null)
      }
    },
    [refreshAlerts]
  )

  const syncSqlSchema = useCallback(
    async (code: string) => {
      try {
        setBusyCode(code)
        await sqlServerReportApi.syncSchema(code)
        await refreshAlerts(true)
      } finally {
        setBusyCode(null)
      }
    },
    [refreshAlerts]
  )

  return (
    <ReportAlertsContext.Provider
      value={{
        summary,
        isLoading,
        busyCode,
        error,
        refreshAlerts,
        markRefreshed,
        snoozeReport,
        exemptReport,
        syncSqlSchema,
      }}
    >
      {children}
    </ReportAlertsContext.Provider>
  )
}

export function useReportAlerts(): ReportAlertsContextType {
  const ctx = useContext(ReportAlertsContext)
  if (!ctx) {
    return {
      summary: null,
      isLoading: false,
      busyCode: null,
      error: null,
      refreshAlerts: async () => {},
      markRefreshed: async () => {},
      snoozeReport: async () => {},
      exemptReport: async () => {},
      syncSqlSchema: async () => {},
    }
  }
  return ctx
}
