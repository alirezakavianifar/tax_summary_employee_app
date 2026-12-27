import type { UserRole } from './auth'

export type TourPlacement = 'top' | 'bottom' | 'left' | 'right' | 'center'

export interface HelpTourStep {
  id: string
  /** Matches `data-tour="<value>"` in the DOM. Omit for centered modal-style steps. */
  target?: string
  title: string
  content: string
  tip?: string
  placement?: TourPlacement
  /** Optional route to navigate to before locating `target`. */
  route?: string
  /** If true, silently skip when target element is absent or hidden (e.g. role-gated). */
  optional?: boolean
}

export interface HelpTourDefinition {
  id: string
  moduleKey: string
  title: string
  description: string
  estimatedMinutes: number
  badgeText: string
  roles?: UserRole[]
  steps: HelpTourStep[]
}

export interface HelpGuideStep {
  title: string
  description: string
}

export interface HelpGuideArticle {
  id: string
  moduleKey: string
  /** Exact path or prefix ending with `*` (e.g. `/payroll/*`). */
  routePatterns: string[]
  title: string
  summary: string
  steps: HelpGuideStep[]
  commonMistakes: string[]
  tips: string[]
  relatedTourId?: string
  roles?: UserRole[]
}

export interface HelpFaqItem {
  id: string
  category: 'general' | 'payroll' | 'refund' | 'evaluation' | 'reporting' | 'tax-debt'
  categoryLabel: string
  question: string
  answer: string
  keywords: string[]
}

export interface HelpChecklistItem {
  id: string
  moduleKey: string
  title: string
  description: string
  tourId?: string
  href?: string
  roles?: UserRole[]
}

export interface HelpProgressState {
  completedTourIds: string[]
  dismissedNudgeModuleKeys: string[]
  completedChecklistIds: string[]
}

export const EMPTY_HELP_PROGRESS: HelpProgressState = {
  completedTourIds: [],
  dismissedNudgeModuleKeys: [],
  completedChecklistIds: [],
}
