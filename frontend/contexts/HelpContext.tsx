'use client'

import React, {
  createContext,
  useContext,
  useState,
  useEffect,
  useCallback,
  useMemo,
} from 'react'
import { useAuth } from './AuthContext'
import { getTourById } from '@/lib/help/helpRegistry'
import {
  EMPTY_HELP_PROGRESS,
  type HelpProgressState,
  type HelpTourDefinition,
} from '@/types/help'

interface HelpContextType {
  isDrawerOpen: boolean
  activeArticleId: string | null
  activeTour: HelpTourDefinition | null
  currentStepIndex: number
  progress: HelpProgressState
  openDrawer: (articleId?: string | null) => void
  closeDrawer: () => void
  toggleDrawer: () => void
  startTour: (tourId: string) => void
  nextStep: () => void
  prevStep: () => void
  goToStep: (index: number) => void
  endTour: (completed?: boolean) => void
  dismissNudge: (moduleKey: string) => void
  isNudgeDismissed: (moduleKey: string) => boolean
  toggleChecklistItem: (itemId: string) => void
  isTourCompleted: (tourId: string) => boolean
  resetProgress: () => void
}

const HelpContext = createContext<HelpContextType | undefined>(undefined)

function getStorageKey(userId?: string): string {
  return `tax_help_progress_${userId || 'guest'}`
}

function readStoredProgress(userId?: string): HelpProgressState {
  if (typeof window === 'undefined') return EMPTY_HELP_PROGRESS
  try {
    const raw = window.localStorage.getItem(getStorageKey(userId))
    if (!raw) return EMPTY_HELP_PROGRESS
    const parsed = JSON.parse(raw) as Partial<HelpProgressState>
    return {
      completedTourIds: Array.isArray(parsed.completedTourIds) ? parsed.completedTourIds : [],
      dismissedNudgeModuleKeys: Array.isArray(parsed.dismissedNudgeModuleKeys)
        ? parsed.dismissedNudgeModuleKeys
        : [],
      completedChecklistIds: Array.isArray(parsed.completedChecklistIds)
        ? parsed.completedChecklistIds
        : [],
    }
  } catch {
    return EMPTY_HELP_PROGRESS
  }
}

function writeStoredProgress(userId: string | undefined, state: HelpProgressState) {
  if (typeof window === 'undefined') return
  try {
    window.localStorage.setItem(getStorageKey(userId), JSON.stringify(state))
  } catch {
    // Ignore storage quota / privacy mode errors
  }
}

function isEditableElement(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false
  const tag = target.tagName.toLowerCase()
  return (
    tag === 'input' ||
    tag === 'textarea' ||
    tag === 'select' ||
    target.isContentEditable
  )
}

export function HelpProvider({ children }: { children: React.ReactNode }) {
  const { user, isAuthenticated } = useAuth()
  const [isDrawerOpen, setIsDrawerOpen] = useState(false)
  const [activeArticleId, setActiveArticleId] = useState<string | null>(null)
  const [activeTourId, setActiveTourId] = useState<string | null>(null)
  const [currentStepIndex, setCurrentStepIndex] = useState(0)
  const [progress, setProgress] = useState<HelpProgressState>(EMPTY_HELP_PROGRESS)

  useEffect(() => {
    setProgress(readStoredProgress(user?.id))
  }, [user?.id])

  const persistProgress = useCallback(
    (updater: (prev: HelpProgressState) => HelpProgressState) => {
      setProgress((prev) => {
        const next = updater(prev)
        writeStoredProgress(user?.id, next)
        return next
      })
    },
    [user?.id]
  )

  const activeTour = useMemo(
    () => (activeTourId ? getTourById(activeTourId) ?? null : null),
    [activeTourId]
  )

  const openDrawer = useCallback((articleId?: string | null) => {
    setActiveArticleId(articleId ?? null)
    setIsDrawerOpen(true)
  }, [])

  const closeDrawer = useCallback(() => {
    setIsDrawerOpen(false)
    setActiveArticleId(null)
  }, [])

  const toggleDrawer = useCallback(() => {
    setIsDrawerOpen((prev) => !prev)
  }, [])

  const startTour = useCallback((tourId: string) => {
    const tour = getTourById(tourId)
    if (!tour || tour.steps.length === 0) return
    setIsDrawerOpen(false)
    setActiveArticleId(null)
    setCurrentStepIndex(0)
    setActiveTourId(tourId)
  }, [])

  const endTour = useCallback(
    (completed = false) => {
      if (completed && activeTourId) {
        persistProgress((prev) => ({
          ...prev,
          completedTourIds: prev.completedTourIds.includes(activeTourId)
            ? prev.completedTourIds
            : [...prev.completedTourIds, activeTourId],
        }))
      }
      setActiveTourId(null)
      setCurrentStepIndex(0)
    },
    [activeTourId, persistProgress]
  )

  const nextStep = useCallback(() => {
    if (!activeTour) return
    if (currentStepIndex >= activeTour.steps.length - 1) {
      endTour(true)
      return
    }
    setCurrentStepIndex((prev) => prev + 1)
  }, [activeTour, currentStepIndex, endTour])

  const prevStep = useCallback(() => {
    setCurrentStepIndex((prev) => Math.max(0, prev - 1))
  }, [])

  const goToStep = useCallback(
    (index: number) => {
      if (!activeTour) return
      const bounded = Math.max(0, Math.min(index, activeTour.steps.length - 1))
      setCurrentStepIndex(bounded)
    },
    [activeTour]
  )

  const dismissNudge = useCallback(
    (moduleKey: string) => {
      persistProgress((prev) => ({
        ...prev,
        dismissedNudgeModuleKeys: prev.dismissedNudgeModuleKeys.includes(moduleKey)
          ? prev.dismissedNudgeModuleKeys
          : [...prev.dismissedNudgeModuleKeys, moduleKey],
      }))
    },
    [persistProgress]
  )

  const isNudgeDismissed = useCallback(
    (moduleKey: string) => progress.dismissedNudgeModuleKeys.includes(moduleKey),
    [progress.dismissedNudgeModuleKeys]
  )

  const toggleChecklistItem = useCallback(
    (itemId: string) => {
      persistProgress((prev) => {
        const exists = prev.completedChecklistIds.includes(itemId)
        return {
          ...prev,
          completedChecklistIds: exists
            ? prev.completedChecklistIds.filter((id) => id !== itemId)
            : [...prev.completedChecklistIds, itemId],
        }
      })
    },
    [persistProgress]
  )

  const isTourCompleted = useCallback(
    (tourId: string) => progress.completedTourIds.includes(tourId),
    [progress.completedTourIds]
  )

  const resetProgress = useCallback(() => {
    persistProgress(() => EMPTY_HELP_PROGRESS)
  }, [persistProgress])

  // Global keyboard shortcuts: F1 or Shift+? opens contextual help drawer
  useEffect(() => {
    if (!isAuthenticated) return

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'F1') {
        e.preventDefault()
        if (!activeTourId) toggleDrawer()
        return
      }
      if (e.key === '?' && e.shiftKey && !isEditableElement(e.target)) {
        e.preventDefault()
        if (!activeTourId) toggleDrawer()
        return
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [isAuthenticated, activeTourId, toggleDrawer])

  const value = useMemo<HelpContextType>(
    () => ({
      isDrawerOpen,
      activeArticleId,
      activeTour,
      currentStepIndex,
      progress,
      openDrawer,
      closeDrawer,
      toggleDrawer,
      startTour,
      nextStep,
      prevStep,
      goToStep,
      endTour,
      dismissNudge,
      isNudgeDismissed,
      toggleChecklistItem,
      isTourCompleted,
      resetProgress,
    }),
    [
      isDrawerOpen,
      activeArticleId,
      activeTour,
      currentStepIndex,
      progress,
      openDrawer,
      closeDrawer,
      toggleDrawer,
      startTour,
      nextStep,
      prevStep,
      goToStep,
      endTour,
      dismissNudge,
      isNudgeDismissed,
      toggleChecklistItem,
      isTourCompleted,
      resetProgress,
    ]
  )

  return <HelpContext.Provider value={value}>{children}</HelpContext.Provider>
}

export function useHelp(): HelpContextType {
  const ctx = useContext(HelpContext)
  if (!ctx) {
    throw new Error('useHelp must be used within a HelpProvider')
  }
  return ctx
}
