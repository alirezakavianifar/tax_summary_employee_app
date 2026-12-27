import { apiClient } from './client'

export interface LlmHealthResponse {
  enabled: boolean
  healthy: boolean
  model: string
  embeddingModel: string
}

export interface DraftStatusResponse {
  draft: string
  warningUnmatchedNumbers: string[]
  model: string
  durationMs: number
}

export type JustificationSectionKey =
  | 'auditExaminationFindings'
  | 'legalGroundsAndReasoning'
  | 'inquiriesAndDebtClearanceSummary'
  | 'receiptsVerificationNotes'
  | 'auditorConclusion'

export interface DraftJustificationSectionResponse {
  section: JustificationSectionKey
  draft: string
  warningUnmatchedNumbers: string[]
  model: string
  durationMs: number
}

export interface KpiMetricItem {
  label: string
  value: string
}

export interface LlmSummaryResponse {
  summary: string
  cached: boolean
  warningUnmatchedNumbers: string[]
  model: string
  durationMs: number
}

export interface LlmActionResult<T = string> {
  success: boolean
  data?: T
  error?: string
  warningUnmatchedNumbers?: string[]
  cached?: boolean
}

const OFFLINE_FALLBACK: LlmHealthResponse = {
  enabled: false,
  healthy: false,
  model: '',
  embeddingModel: '',
}

const HEALTH_CACHE_TTL_MS = 60_000

let cachedHealth: { data: LlmHealthResponse; expiresAt: number } | null = null
let inFlightHealth: Promise<LlmHealthResponse> | null = null

/**
 * Client for local offline Ollama endpoints exposed strictly through the ASP.NET Core backend.
 * Never calls 127.0.0.1:11434 directly from the browser.
 */
export const llmApi = {
  async getHealth(options?: {
    force?: boolean
    signal?: AbortSignal
  }): Promise<LlmHealthResponse> {
    const now = Date.now()
    if (!options?.force && cachedHealth && cachedHealth.expiresAt > now) {
      return cachedHealth.data
    }

    if (!options?.force && inFlightHealth) {
      return inFlightHealth
    }

    const request = apiClient
      .get<LlmHealthResponse>('/llm/health', { signal: options?.signal })
      .then((res) => {
        const data: LlmHealthResponse = {
          enabled: Boolean(res.data?.enabled),
          healthy: Boolean(res.data?.healthy),
          model: res.data?.model ?? '',
          embeddingModel: res.data?.embeddingModel ?? '',
        }
        cachedHealth = { data, expiresAt: Date.now() + HEALTH_CACHE_TTL_MS }
        return data
      })
      .catch(() => {
        cachedHealth = {
          data: OFFLINE_FALLBACK,
          expiresAt: Date.now() + 15_000,
        }
        return OFFLINE_FALLBACK
      })
      .finally(() => {
        inFlightHealth = null
      })

    if (!options?.signal) {
      inFlightHealth = request
    }

    return request
  },

  clearHealthCache(): void {
    cachedHealth = null
    inFlightHealth = null
  },

  async draftStatus(reportId: string, signal?: AbortSignal): Promise<DraftStatusResponse> {
    const res = await apiClient.post<DraftStatusResponse>(
      '/llm/draft-status',
      { reportId },
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async draftJustificationSection(
    caseId: string,
    section: JustificationSectionKey,
    signal?: AbortSignal
  ): Promise<DraftJustificationSectionResponse> {
    const res = await apiClient.post<DraftJustificationSectionResponse>(
      '/llm/draft-justification-section',
      { caseId, section },
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async summarizeAuditLog(
    auditLogId: string,
    signal?: AbortSignal
  ): Promise<LlmSummaryResponse> {
    const res = await apiClient.post<LlmSummaryResponse>(
      '/llm/summarize-audit-log',
      { auditLogId },
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async summarizeKpi(
    title: string,
    metrics: KpiMetricItem[],
    signal?: AbortSignal
  ): Promise<LlmSummaryResponse> {
    const res = await apiClient.post<LlmSummaryResponse>(
      '/llm/summarize-kpi',
      { title, metrics },
      { signal, timeout: 190_000 }
    )
    return res.data
  },
}
