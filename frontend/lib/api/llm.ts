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

export interface CatalogSemanticResultItem {
  code: string
  title: string
  description: string
  score: number
}

export interface CatalogSemanticSearchResponse {
  results: CatalogSemanticResultItem[]
  model: string
}

export interface SuggestPivotResponse {
  supported: boolean
  pivotRequest: Record<string, unknown> | null
  explanationFa: string
  rejectedFields: string[]
  model: string
  durationMs: number
}

export interface ColumnMappingCandidate {
  fieldName: string
  header: string
  sample?: string
}

export interface ColumnMappingSuggestion {
  fieldName: string
  suggestedRole: string
  confidence: number
  source: 'deterministic' | 'llm'
  reasonFa: string
}

export interface SuggestColumnMappingResponse {
  mappings: ColumnMappingSuggestion[]
  deterministicCount: number
  llmSuggestedCount: number
  model: string
  durationMs: number
}

export interface RagCitation {
  sourceKey: string
  title: string
  clauseLabel: string
  excerpt: string
  score: number
}

export interface RagSearchResponse {
  citations: RagCitation[]
  answer: string | null
  warningUnmatchedNumbers: string[]
  embeddingModel: string
  chatModel: string | null
  durationMs: number
  summarizeError?: string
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

  async searchCatalog(
    query: string,
    topK = 8,
    signal?: AbortSignal
  ): Promise<CatalogSemanticSearchResponse> {
    const res = await apiClient.post<CatalogSemanticSearchResponse>(
      '/llm/catalog-search',
      { query, topK },
      { signal, timeout: 60_000 }
    )
    return res.data
  },

  async reindexCatalog(signal?: AbortSignal): Promise<{
    indexed: number
    skipped: number
    failed: number
    model: string
  }> {
    const res = await apiClient.post('/llm/catalog-reindex', {}, { signal, timeout: 180_000 })
    return res.data
  },

  async suggestPivot(
    reportCode: string,
    query: string,
    signal?: AbortSignal
  ): Promise<SuggestPivotResponse> {
    const res = await apiClient.post<SuggestPivotResponse>(
      '/llm/suggest-pivot',
      { reportCode, query },
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async suggestColumnMapping(
    columns: ColumnMappingCandidate[],
    signal?: AbortSignal
  ): Promise<SuggestColumnMappingResponse> {
    const res = await apiClient.post<SuggestColumnMappingResponse>(
      '/llm/suggest-column-mapping',
      { columns },
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async ragSearch(
    query: string,
    options?: { topK?: number; summarize?: boolean; signal?: AbortSignal }
  ): Promise<RagSearchResponse> {
    const res = await apiClient.post<RagSearchResponse>(
      '/llm/rag/search',
      { query, topK: options?.topK ?? 3, summarize: options?.summarize ?? false },
      { signal: options?.signal, timeout: 190_000 }
    )
    return res.data
  },

  async ragIndexDocument(
    docId: string,
    title: string,
    pages: Array<{ label: string; text: string }>,
    signal?: AbortSignal
  ): Promise<{ indexed: number; skipped: number; failed: number; model: string }> {
    const res = await apiClient.post(
      '/llm/rag/index-document',
      { docId, title, pages },
      { signal, timeout: 180_000 }
    )
    return res.data
  },

  async getAuditorCoaching(
    params: {
      auditorName: string
      fiscalYear?: number
      reportCode?: string
      groupBy?: string
      shamsiYear?: number
      shamsiMonth?: number
    },
    signal?: AbortSignal
  ): Promise<LlmSummaryResponse> {
    const res = await apiClient.post<LlmSummaryResponse>(
      '/llm/auditor-coaching',
      params,
      { signal, timeout: 190_000 }
    )
    return res.data
  },

  async extractDocumentMetadata(
    caseId: string,
    documentId: string,
    signal?: AbortSignal
  ): Promise<ExtractedDocumentMetadataDto> {
    const res = await apiClient.post<ExtractedDocumentMetadataDto>(
      '/llm/extract-document-metadata',
      { caseId, documentId },
      { signal, timeout: 310_000 }
    )
    return res.data
  },

  async classifyTaxDebtCredits(
    items: Array<{
      txnType?: string | null
      desc?: string | null
      settleMark?: string | null
      settleDate?: string | null
    }>,
    signal?: AbortSignal
  ): Promise<TaxDebtCreditClassificationResponse> {
    const res = await apiClient.post<TaxDebtCreditClassificationResponse>(
      '/llm/tax-debt/classify-credits',
      { items },
      { signal, timeout: 310_000 }
    )
    return res.data
  },

  async suggestTaxDebtSqlMapping(
    columns: Array<{ columnName: string; sample?: string | null }>,
    signal?: AbortSignal
  ): Promise<TaxDebtSqlMappingResponse> {
    const res = await apiClient.post<TaxDebtSqlMappingResponse>(
      '/llm/tax-debt/suggest-sql-mapping',
      { columns },
      { signal, timeout: 310_000 }
    )
    return res.data
  },

  async getPayrollCycleBriefing(
    cycleId: string,
    signal?: AbortSignal
  ): Promise<LlmSummaryResponse> {
    const res = await apiClient.post<LlmSummaryResponse>(
      '/llm/payroll/cycle-briefing',
      { cycleId },
      { signal, timeout: 310_000 }
    )
    return res.data
  },

  async askPayrollRuleQuestion(
    question: string,
    signal?: AbortSignal
  ): Promise<LlmSummaryResponse> {
    const res = await apiClient.post<LlmSummaryResponse>(
      '/llm/payroll/rule-qa',
      { question },
      { signal, timeout: 310_000 }
    )
    return res.data
  },
}

export interface TaxDebtCreditClassificationItem {
  key: string
  txnType: string | null
  desc: string | null
  suggestedCategory: 'payment' | 'offset'
  confidence: number
  source: 'deterministic' | 'llm'
  reasonFa: string
}

export interface TaxDebtCreditClassificationResponse {
  items: TaxDebtCreditClassificationItem[]
  deterministicCount: number
  llmSuggestedCount: number
  uniqueUnclassifiedCount: number
  model: string | null
  durationMs: number
}

export interface TaxDebtSqlMappingItem {
  columnName: string
  suggestedField: string
  confidence: number
  source: 'deterministic' | 'llm'
  reasonFa: string
}

export interface TaxDebtSqlMappingResponse {
  mappings: TaxDebtSqlMappingItem[]
  deterministicCount: number
  llmSuggestedCount: number
  rejectedColumns: string[]
  model: string | null
  durationMs: number
}

export interface ExtractedDocumentMetadataDto {
  letterNumber: string | null
  issueDateJalali: string | null
  issuingAuthority: string | null
  amountRials: number | null
  documentTypeSuggestion: string | null
  shortSummary: string | null
  pageCount: number
  looksScanned: boolean
  warnings: string[]
  model: string | null
  durationMs: number
  extractedByLlm: boolean
}
