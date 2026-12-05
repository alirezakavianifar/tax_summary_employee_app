'use client'

import React, { createContext, useContext, useState, useEffect, useCallback } from 'react'
import { systemSettingsApi } from '@/lib/api/systemSettings'
import { getApiUrl } from '@/lib/api/config'
import type {
  ReportFreshnessPolicy,
  ReportVisualPolicy,
  SystemSettingsDto,
  UpdateSystemSettingsPayload,
} from '@/types/systemSettings'
import {
  DEFAULT_CATEGORY_BAR_CONFIG,
  DEFAULT_REPORT_VISUAL_POLICY,
} from '@/lib/constants/reportVisuals'

interface BrandingContextType {
  branding: SystemSettingsDto
  collapsedMenuExpandMode: 'click' | 'hover'
  showReportingSubNav: boolean
  reportVisualPolicy: ReportVisualPolicy
  reportFreshnessPolicy: ReportFreshnessPolicy
  prefersReducedMotion: boolean
  loading: boolean
  error: string | null
  resolvedLogoUrl: string
  refreshBranding: () => Promise<void>
  updateBranding: (payload: UpdateSystemSettingsPayload) => Promise<void>
  setCollapsedMenuExpandMode: (mode: 'click' | 'hover') => Promise<void>
  setShowReportingSubNav: (visible: boolean) => Promise<void>
  updateReportingCatalogHeader: (title: string, subtitle: string) => Promise<void>
  updateReportVisualPolicy: (policy: ReportVisualPolicy) => Promise<void>
  updateReportFreshnessPolicy: (policy: ReportFreshnessPolicy) => Promise<void>
  uploadLogo: (file: File) => Promise<void>
  resetBranding: () => Promise<void>
}

const DEFAULT_REPORT_FRESHNESS_POLICY: ReportFreshnessPolicy = {
  enabled: true,
  excelDefaultIntervalDays: 14,
  sqlServerDefaultIntervalDays: 30,
  systemDefaultIntervalDays: 30,
  warningLeadDays: 3,
  ttlWarningLeadDays: 5,
}

const DEFAULT_BRANDING: SystemSettingsDto = {
  id: '',
  settingKey: 'Branding',
  organizationName: 'اداره کل امور مالیاتی استان خوزستان',
  systemTitle: 'سامانه یکپارچه امور سازمانی و مالیاتی',
  logoPath: '/images/Intamedia_Logo.png',
  reportingModuleTitle: 'سامانه آمار و هوش تجاری',
  reportingModuleSubtitle: 'اداره کل امور مالیاتی استان خوزستان',
  reportingCatalogTitle: 'کاتالوگ گزارش‌های مصوب و پایگاه‌های داده',
  reportingCatalogSubtitle: 'مجموعه گزارش‌های استاندارد سازمانی و مجموعه داده‌های بارگذاری شده از اکسل با امکان فیلتر، سفارشی‌سازی و مدیریت چرخه عمر',
  footerCopyrightText: 'تمامی حقوق محفوظ است.',
  footerVersionText: 'v2.0',
  footerBadgeText: 'سامانه رسمی',
  footerLinksJson: '[{"id":"link-about","title":"راهنمای سامانه","url":"/about","isExternal":false,"isVisible":true,"order":1},{"id":"link-intamedia","title":"پرتال سازمان امور مالیاتی","url":"https://www.intamedia.ir","isExternal":true,"isVisible":true,"order":2},{"id":"link-mytax","title":"درگاه ملی خدمات مالیاتی","url":"https://my.tax.gov.ir","isExternal":true,"isVisible":true,"order":3}]',
  footerLinks: [
    { id: 'link-about', title: 'راهنمای سامانه', url: '/about', isExternal: false, isVisible: true, order: 1 },
    { id: 'link-intamedia', title: 'پرتال سازمان امور مالیاتی', url: 'https://www.intamedia.ir', isExternal: true, isVisible: true, order: 2 },
    { id: 'link-mytax', title: 'درگاه ملی خدمات مالیاتی', url: 'https://my.tax.gov.ir', isExternal: true, isVisible: true, order: 3 },
  ],
  collapsedMenuExpandMode: 'click',
  showReportingSubNav: true,
  reportVisualPolicy: DEFAULT_REPORT_VISUAL_POLICY,
  reportFreshnessPolicy: DEFAULT_REPORT_FRESHNESS_POLICY,
  updatedAt: new Date().toISOString(),
  updatedBy: null,
}

const BrandingContext = createContext<BrandingContextType | undefined>(undefined)

export function resolveLogoUrl(logoPath?: string | null): string {
  if (!logoPath) return '/images/Intamedia_Logo.png'
  if (logoPath.startsWith('http://') || logoPath.startsWith('https://')) return logoPath
  if (logoPath.startsWith('/uploads/')) {
    const apiBase = getApiUrl()
    return `${apiBase}${logoPath}`
  }
  return logoPath
}

function normalizePolicy(raw?: Partial<ReportVisualPolicy> | null): ReportVisualPolicy {
  const base = DEFAULT_REPORT_VISUAL_POLICY
  if (!raw) return base
  return {
    ...base,
    ...raw,
    allowedThemes: Array.isArray(raw.allowedThemes) && raw.allowedThemes.length > 0 ? raw.allowedThemes : base.allowedThemes,
    allowedEffects: Array.isArray(raw.allowedEffects) && raw.allowedEffects.length > 0 ? raw.allowedEffects : base.allowedEffects,
    systemDefault: { ...base.systemDefault, ...(raw.systemDefault || {}) },
    excelDefault: { ...base.excelDefault, ...(raw.excelDefault || {}) },
    sqlServerDefault: { ...base.sqlServerDefault, ...(raw.sqlServerDefault || {}) },
    presetDefault: { ...base.presetDefault, ...(raw.presetDefault || {}) },
    categoryBar: { ...DEFAULT_CATEGORY_BAR_CONFIG, ...(raw.categoryBar || {}) },
  }
}

function normalizeBranding(data: SystemSettingsDto): SystemSettingsDto {
  let links = data.footerLinks
  if ((!links || links.length === 0) && data.footerLinksJson) {
    try {
      links = JSON.parse(data.footerLinksJson)
    } catch {
      links = DEFAULT_BRANDING.footerLinks
    }
  }
  let policy = data.reportVisualPolicy
  if (!policy && data.reportVisualPolicyJson) {
    try {
      policy = JSON.parse(data.reportVisualPolicyJson)
    } catch {
      policy = DEFAULT_REPORT_VISUAL_POLICY
    }
  }
  let freshnessPolicy = data.reportFreshnessPolicy
  if (!freshnessPolicy && data.reportFreshnessPolicyJson) {
    try {
      freshnessPolicy = JSON.parse(data.reportFreshnessPolicyJson)
    } catch {
      freshnessPolicy = DEFAULT_REPORT_FRESHNESS_POLICY
    }
  }
  return {
    ...data,
    reportingCatalogTitle: data.reportingCatalogTitle || DEFAULT_BRANDING.reportingCatalogTitle,
    reportingCatalogSubtitle: data.reportingCatalogSubtitle ?? DEFAULT_BRANDING.reportingCatalogSubtitle,
    footerCopyrightText: data.footerCopyrightText ?? DEFAULT_BRANDING.footerCopyrightText,
    footerVersionText: data.footerVersionText ?? DEFAULT_BRANDING.footerVersionText,
    footerBadgeText: data.footerBadgeText ?? DEFAULT_BRANDING.footerBadgeText,
    footerLinks: links ?? DEFAULT_BRANDING.footerLinks,
    collapsedMenuExpandMode: data.collapsedMenuExpandMode === 'hover' ? 'hover' : 'click',
    showReportingSubNav: data.showReportingSubNav !== false,
    reportVisualPolicy: normalizePolicy(policy),
    reportFreshnessPolicy: { ...DEFAULT_REPORT_FRESHNESS_POLICY, ...(freshnessPolicy || {}) },
  }
}

export function BrandingProvider({ children }: { children: React.ReactNode }) {
  const [branding, setBranding] = useState<SystemSettingsDto>(DEFAULT_BRANDING)
  const [prefersReducedMotion, setPrefersReducedMotion] = useState(false)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (typeof window === 'undefined' || !window.matchMedia) return
    const mq = window.matchMedia('(prefers-reduced-motion: reduce)')
    const sync = () => setPrefersReducedMotion(mq.matches)
    sync()
    mq.addEventListener?.('change', sync)
    return () => mq.removeEventListener?.('change', sync)
  }, [])

  const refreshBranding = useCallback(async () => {
    try {
      setLoading(true)
      setError(null)
      const data = await systemSettingsApi.getBrandingSettings()
      if (data) {
        setBranding(normalizeBranding(data))
      }
    } catch (err: any) {
      console.warn('Could not fetch dynamic branding from API, falling back to default:', err?.message)
      // Keep DEFAULT_BRANDING
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    refreshBranding()
  }, [refreshBranding])

  const updateBranding = useCallback(async (payload: UpdateSystemSettingsPayload) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateBrandingSettings(payload)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره تغییرات برندینگ'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const setCollapsedMenuExpandMode = useCallback(async (mode: 'click' | 'hover') => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateMenuExpandMode(mode)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره حالت باز شدن منو'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const setShowReportingSubNav = useCallback(async (visible: boolean) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateReportingSubNav(visible)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره وضعیت نمایش نوار ناوبری گزارش‌ها'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const updateReportingCatalogHeader = useCallback(async (title: string, subtitle: string) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateReportingCatalogHeader(title, subtitle)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره عنوان و توضیحات کاتالوگ گزارش‌ها'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const updateReportVisualPolicy = useCallback(async (policy: ReportVisualPolicy) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateReportVisualPolicy(policy)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره تنظیمات جلوه‌های بصری گزارش‌ها'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const updateReportFreshnessPolicy = useCallback(async (policy: ReportFreshnessPolicy) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.updateReportFreshnessPolicy(policy)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در ذخیره تنظیمات پایش تازگی گزارش‌ها'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const uploadLogo = useCallback(async (file: File) => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.uploadLogo(file)
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در بارگذاری لوگو'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const resetBranding = useCallback(async () => {
    try {
      setLoading(true)
      setError(null)
      const updated = await systemSettingsApi.resetBrandingSettings()
      setBranding(normalizeBranding(updated))
    } catch (err: any) {
      const msg = err?.response?.data?.error || err?.message || 'خطا در بازنشانی تنظیمات برندینگ'
      setError(msg)
      throw new Error(msg)
    } finally {
      setLoading(false)
    }
  }, [])

  const resolvedLogoUrl = resolveLogoUrl(branding.logoPath)

  return (
    <BrandingContext.Provider
      value={{
        branding,
        collapsedMenuExpandMode: branding.collapsedMenuExpandMode ?? 'click',
        showReportingSubNav: branding.showReportingSubNav !== false,
        reportVisualPolicy: normalizePolicy(branding.reportVisualPolicy),
        reportFreshnessPolicy: {
          ...DEFAULT_REPORT_FRESHNESS_POLICY,
          ...(branding.reportFreshnessPolicy || {}),
        },
        prefersReducedMotion,
        loading,
        error,
        resolvedLogoUrl,
        refreshBranding,
        updateBranding,
        setCollapsedMenuExpandMode,
        setShowReportingSubNav,
        updateReportingCatalogHeader,
        updateReportVisualPolicy,
        updateReportFreshnessPolicy,
        uploadLogo,
        resetBranding,
      }}
    >
      {children}
    </BrandingContext.Provider>
  )
}

export function useBranding(): BrandingContextType {
  const context = useContext(BrandingContext)
  if (!context) {
    return {
      branding: DEFAULT_BRANDING,
      collapsedMenuExpandMode: 'click',
      showReportingSubNav: true,
      reportVisualPolicy: DEFAULT_REPORT_VISUAL_POLICY,
      reportFreshnessPolicy: DEFAULT_REPORT_FRESHNESS_POLICY,
      prefersReducedMotion: false,
      loading: false,
      error: null,
      resolvedLogoUrl: '/images/Intamedia_Logo.png',
      refreshBranding: async () => {},
      updateBranding: async () => {},
      setCollapsedMenuExpandMode: async () => {},
      setShowReportingSubNav: async () => {},
      updateReportingCatalogHeader: async () => {},
      updateReportVisualPolicy: async () => {},
      updateReportFreshnessPolicy: async () => {},
      uploadLogo: async () => {},
      resetBranding: async () => {},
    }
  }
  return context
}

