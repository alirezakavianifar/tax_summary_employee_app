# LLM & Chatbot Integration Analysis — Tax Summary Employee Platform

> **Scope:** Strategic, architectural, and module-by-module analysis of integrating a **strictly offline, CPU-only Large Language Model (LLM) powered by Ollama** into the Tax Summary Employee Platform (`سامانه یکپارچه امور سازمانی و مالیاتی اداره کل امور مالیاتی`).
> **Constraints:** Zero outbound internet on production Windows Server 2019/2022, **no GPU (CPU-only inference)**, **~18 GB total RAM / 10 vCPUs**, sensitive taxpayer/employee PII, English documentation.
> **Installed Baseline:** `qwen3:14b` (`bdbd181c33f2`, **9.3 GB**) + `qwen3-embedding:0.6b` (`ac6da0dfba84`, **639 MB**) in `E:\Ollama\Models` on **Ollama `0.40.26`** (see [`.agents/skills/tax-ollama-llm/SKILL.md`](file:///e:/projects/tax_summary_employee_app/.agents/skills/tax-ollama-llm/SKILL.md)).
> **Status:** Analysis & Reference Blueprint (no application source code modified).

---

## Table of Contents

1. [Executive Summary & CPU-Only Reality Check](#1-executive-summary--cpu-only-reality-check)
2. [Codebase Baseline & Key Architectural Findings](#2-codebase-baseline--key-architectural-findings)
3. [Core UX Pattern: Embedded Micro-Features vs. Global Chatbot](#3-core-ux-pattern-embedded-micro-features-vs-global-chatbot)
4. [Module-by-Module LLM Opportunity Breakdown](#4-module-by-module-llm-opportunity-breakdown)
   - [4.1 Executive Reporting, Dynamic Datasets & BI (`/reporting`)](#41-executive-reporting-dynamic-datasets--bi-reporting)
   - [4.2 Mechanized Tax Refunds (`/refunds`, Articles 242 & 243 ق.م.م)](#42-mechanized-tax-refunds-refunds-articles-242--243-قمم)
   - [4.3 Tax Debt & Statement Analysis (`/tax-debt`)](#43-tax-debt--statement-analysis-tax-debt)
   - [4.4 Auditor Performance & SRS v1.0 (`/admin/auditor-metrics`)](#44-auditor-performance--srs-v10-adminauditor-metrics)
   - [4.5 Employee Performance & Evaluation (`/reports`)](#45-employee-performance--evaluation-reports)
   - [4.6 Collaborative Payroll & Overtime (`/payroll`)](#46-collaborative-payroll--overtime-payroll)
   - [4.7 Administration, Security & Onboarding (`/admin`)](#47-administration-security--onboarding-admin)
5. [Where LLMs Should NOT Be Used (Anti-Patterns)](#5-where-llms-should-not-be-used-anti-patterns)
6. [Target Offline Reference Architecture (Ollama + ASP.NET Core 8)](#6-target-offline-reference-architecture-ollama--aspnet-core-8)
7. [Security, Privacy & Deployment Prerequisites](#7-security-privacy--deployment-prerequisites)
8. [Prioritized Phased Roadmap & Success Metrics](#8-prioritized-phased-roadmap--success-metrics)
9. [Appendix A — Sample Persian Prompts & JSON Schemas (Top 3 Use Cases)](#appendix-a--sample-persian-prompts--json-schemas-top-3-use-cases)
10. [Appendix B — CPU-Only Ollama Model Sizing, RAM, Latency & Tuning](#appendix-b--cpu-only-ollama-model-sizing-ram-latency--tuning)
11. [Appendix C — Air-Gapped Ollama Transfer, Runbook & Starter Code Blueprint](#appendix-c--air-gapped-ollama-transfer-runbook--starter-code-blueprint)

---

## 1. Executive Summary & CPU-Only Reality Check

### Verdict
This platform is an **exceptionally strong candidate for selective, hybrid (deterministic + small offline LLM) augmentation**, especially where staff currently perform repetitive Persian mapping, drafting, explanation, and search tasks around well-built numerical engines.

However, because production runs **strictly offline on CPU-only Windows Server hardware (~18 GB RAM)**, **design discipline is decisive**:
- **Installed two-model baseline (`E:\Ollama\Models`):** **`qwen3:14b`** (unified model for both structured JSON and formal Persian prose, always with `"think": false`) + **`qwen3-embedding:0.6b`** (compact 639 MB multilingual embedding model for instant CPU-side search and RAG).
- **High-value sweet spot:** Compact prompts (`num_ctx: 2048–4096`), structured JSON outputs (`format` schema constrained, `"think": false`), short Persian drafts (`128–512` tokens), and **embedding-based retrieval/search** (`qwen3-embedding:0.6b`, near-instant on CPU).
- **Trade-off with `qwen3:14b` on CPU:** Higher Persian accuracy and stronger NL→T-SQL/pivot reasoning than 3B–4B models, at the cost of slower CPU decoding and ~10.5–12.5 GB RAM usage. Enforce serialized concurrency (`OLLAMA_NUM_PARALLEL=1`), generous HTTP timeouts (`180–300 s`), `keep_alive: "5m"`–`"10m"`, and cancelable UI states.
- **Poor fit on CPU-only:** Heavy open-ended multi-turn chat across dozens of concurrent users, sending raw multi-thousand-row tables into context, or running large Vision-Language Models (VLMs) on scanned multi-page PDFs (use **local Tesseract `fas` OCR** first, then pass extracted text to `qwen3:14b`).

### Executive Priority Matrix (All 7 Modules)

| Module | Top Offline LLM Benefit | CPU Suitability | Adoption Ease | Hallucination Risk | Recommended Phase |
|---|---|---|---|---|---|
| **Reporting & BI (`/reporting`)** | NL → structured Pivot/Filter/Builder JSON; hybrid Persian header mapper; compact KPI narrative; catalog semantic search | **High** (JSON & short summaries) | High | Low–Medium (validated schemas) | **Phase 1–2 (Highest ROI)** |
| **Tax Refunds (`/refunds`)** | Grounded `گزارش توجیهی` prose upgrade; pre-Stage-6 completeness review; Art. 242/243 RAG Q&A; OCR+text inquiry extraction | **High** for drafting/RAG; **Medium** for PDFs (needs Tesseract) | High | Medium (mitigated by fact injection) | **Phase 1–2 (Highest Time Saved/Case)** |
| **Employee Reports (`/reports`)** | Upgrading `StringBuilder` `statusDescription` to formal natural Persian; NL employee search; dossier summary | **Very High** (short output) | Very High | Low (numeric facts injected) | **Phase 1 (Quick Win)** |
| **Tax Debt (`/tax-debt`)** | Credit/offset classification fallback; 18-field SQL header mapping; plain-Persian late-penalty briefings | **High** (small row/header batches) | High | Low (engine stays authoritative) | **Phase 2** |
| **Auditor Metrics (`/admin/auditor-metrics`)** | 360° coaching & penalty-attribution prose; NL what-if rule params; fuzzy `300Parvande` match suggestions | **High** (single-auditor summary) | High | Low–Medium | **Phase 2** |
| **Admin & Security (`/admin`)** | Readable Persian summaries of `AuditLogInterceptor` JSON diffs; RBAC/menu permission explainer; UI help bot | **Very High** (small JSON diffs) | High | Low | **Phase 1–2** |
| **Collaborative Payroll (`/payroll`)** | Pre-finalization outlier summary; `rejectionReason` / `officerNotes` drafting; active rule Q&A; Excel column assist | **High** | Medium | Low (math stays deterministic) | **Phase 3** |

---

## 2. Codebase Baseline & Key Architectural Findings

A full read-only survey of the backend (`28` concrete controllers, `46` domain entities) and frontend (`40+` App Router pages) established four critical baseline facts:

1. **Zero AI/ML/LLM Libraries Today — Strong Deterministic Core:**
   No LLM SDKs, vector stores, OCR libraries, or edit-distance fuzzy matchers exist anywhere in `Backend/`, `frontend/`, `scripts/`, or `add_to/`. Instead, the app already provides clean, trustworthy deterministic engines that an LLM should **call or augment, never replace**:
   - **Calculation engines:** [`RefundCalculationEngine.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Application/Services/RefundCalculationEngine.cs), [`TaxDebtCalculationEngine.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Application/Services/TaxDebt/TaxDebtCalculationEngine.cs), `AuditorPerformanceService.cs`, `PayrollValidationRules`.
   - **Query/Pivot engines:** `PivotReportingService.cs`, `ReportBuilderEngine.cs`, [`DynamicExpressionBuilder.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Application/Services/Reporting/DynamicExpressionBuilder.cs), `SqlServerReportService.cs` (with `ForbiddenSqlKeywordsRegex`).
   - **Existing heuristic Persian mappers (brittle edge cases):**
     - [`SemanticAuditFieldMapper.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Infrastructure/Services/Reporting/SemanticAuditFieldMapper.cs) — ordered `Contains` rules over normalized Persian headers for 19–21 audit/decree semantic roles.
     - `TaxpayerDrilldownFieldResolver.cs` & `frontend/lib/reporting/taxpayerDrilldownPresets.ts` — synonym matching and `IsGroupAStatus` keyword checks.
     - [`TaxDebtAnalysisService.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Infrastructure/Services/TaxDebt/TaxDebtAnalysisService.cs#L1250) (`AutoSuggestMapping`) — exact/partial normalized lookup against `CanonicalSqlAliases`.
     - `frontend/lib/taxDebtEngine.ts` (`classifyCredit`, `DEBT_TYPE_RENAME`) — regex/dictionary classification of payment vs. offset entries.
   - **Existing deterministic text/narrative generators (rigid prose):**
     - [`Employee.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Domain/Entities/Employee.cs#L185) (`GenerateStatusDescription`) — `StringBuilder` narrative template.
     - [`TaxRefundService.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Application/Services/TaxRefundService.cs#L1404) (`BuildJustificationReportDto`) — static legal draft builder for `گزارش توجیهی`.
   - **Coordinate-based PDF parser (text-only, no OCR):**
     - `TaxStatementPdfParser.cs` (`UglyToad.PdfPig`) — relies on X-coordinate bands and Y-anchors for `tax.gov.ir` `TAC.SL16` statements.
   - **Adjacent non-LLM gap discovered:**
     - [`ReportExportService.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Infrastructure/Services/Reporting/ReportExportService.cs#L44) (`ExportToPdfAsync`) is currently a stub returning a Persian "not active" message (not an LLM problem, worth tracking separately).

2. **Air-Gapped Intranet Hosting & Minimal Update Packaging:**
   - [`appsettings.json`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/appsettings.json) binds to `http://0.0.0.0:5000` with LAN origin `10.52.0.114` and SQLite `./taxsummary.db`.
   - `build_deployment.ps1 -UpdateOnly` ships only compiled app binaries and Next.js standalone files, preserving `taxsummary.db`, `dataprotection-keys`, and `wwwroot/uploads`.
   - Ollama and its model files **must live outside** `deployment_update.zip` so regular updates remain ~4 MB and fast.

3. **High-Sensitivity Data Footprint:**
   - Stores employee `NationalId`, `PersonnelNumber`, photos, leave/overtime/delay records, payroll bonuses, taxpayer `TIN` (`تین سنیم`), `EconomicCode`, `ShebaNumber` (IBAN), mobile numbers, debt inquiries, refund payouts, DPAPI-encrypted SQL Server credentials (`SqlConnectionCredentialProtector.cs`), and tax evasion/audit scores.
   - Strictly offline local inference (`127.0.0.1:11434`) guarantees **zero external data egress**.

4. **Pre-Existing Hardening Discrepancy Identified:**
   - [`Program.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/Program.cs#L93-L101) still uses `policy.SetIsOriginAllowed(_ => true).AllowAnyMethod().AllowAnyHeader().AllowCredentials()` even though [`security.md`](file:///e:/projects/tax_summary_employee_app/security.md) marks CORS hardening as completed.
   - [`appsettings.json`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/appsettings.json#L6-L8) retains a hardcoded fallback `JwtSettings:SecretKey` and `AllowedHosts: "*"`.

---

## 3. Core UX Pattern: Embedded Micro-Features vs. Global Chatbot

For a **CPU-only offline** enterprise tax system, choosing the right interaction pattern matters more than choosing the biggest model.

| Dimension | Embedded In-Context Micro-Features *(Recommended First)* | Global Role-Aware Chatbot Drawer *(Phase 2+)* |
|---|---|---|
| **User Experience** | One-click Persian buttons placed right where friction happens (e.g., *"تولید پیش‌نویس رسمی"*, *"پیشنهاد نگاشت ستون‌ها"*, *"توضیح این خلاصه"*, *"توضیح تغییرات لاگ"*) | Floating RTL slide-over drawer accessible across routes |
| **Prompt Overhead & CPU Speed** | Tiny, tightly scoped system prompt + compact JSON output (`80–350` tokens → fast on CPU) | Larger tool-definition context + multi-turn history (slower on CPU, higher RAM) |
| **Hallucination Surface** | Very small — backend injects verified facts and validates JSON schema | Broader — requires strict tool routing, RBAC filtering, and citation rules |
| **Staff Adoption** | High — zero prompt-engineering skill required from auditors or office heads | Lower unless backed by starter prompt chips per page |
| **Offline Degradation** | Graceful — falls back to existing deterministic button/template with a single notice | Needs clean "offline assistant unavailable" banner |

**Recommendation:** Ship **embedded one-click micro-features first** (Phase 1), add **semantic catalog/circular search powered by CPU-fast embeddings** (`bge-m3` / `qwen3-embedding:0.6b`), and introduce a **scoped single-turn/short-history Assistant Drawer** in Phase 2 strictly backed by typed read-only backend endpoints.

---

## 4. Module-by-Module LLM Opportunity Breakdown

### 4.1 Executive Reporting, Dynamic Datasets & BI (`/reporting`)
**Priority: P1 — Highest Overall ROI**

| Use Case | Current Pain Point | LLM Value & Workflow | CPU Feasibility & Guardrail |
|---|---|---|---|
| **1. NL → Structured Pivot / Filter / Builder Spec** | Users must manually navigate `PivotFieldPanel.tsx` (1,032 lines), `ReportBuilderPage`, or `ReportFilterBar` to choose rows, columns, aggregations, `ShowAs`, and Jalali date filters. | Translates Persian requests (e.g., *"جمع مالیات تشخیصی ادارات خوزستان در سال ۱۴۰۳ به تفکیک منبع"*) into **validated JSON** matching `PivotRequestDto`, `ReportBuilderRequestDto`, or filter DTOs—never raw SQL. | **High:** Small JSON output constrained via Ollama `format` schema; validate every field name against column metadata allowlist before calling `PivotReportingService` / `ReportBuilderEngine`. |
| **2. Hybrid Semantic Header & Schema Mapper** | `SemanticAuditFieldMapper.cs` and `TaxpayerDrilldownFieldResolver.cs` rely on ordered `Contains` rules. Abbreviated, typoed, or new Sanim headers fall through unmapped and require manual editing in `ExcelReportUploadModal.tsx` / `ReportTweakDrawer.tsx`. | Run deterministic rules **first**. Send *only unmapped/low-confidence column headers* (+ 1–2 redacted sample values) to Ollama to suggest the semantic role & Persian label. | **Very High:** Tiny prompt (<400 tokens), fast even on a 3B–4B CPU model; always shown as a suggested mapping for human confirmation. |
| **3. Report Catalog Semantic Search** | `/reporting/standard` grows across system, Excel (`cd_*`), and SQL Server reports. Exact keyword search misses conceptual matches. | Embed report title, description, category, and column labels into SQLite on create/update using **`qwen3-embedding:0.6b` or `bge-m3`**. Answer *"کدام گزارش پرونده‌های توافقی ماده ۲۳۸ را دارد؟"* instantly with RBAC filtering. | **Instant on CPU:** Embedding search requires **no generative decoding** and respects `ReportDefinition` role restrictions. |
| **4. Executive KPI & Anomaly Briefing** | `ReportingDashboardPage`, `CombinedExecutiveKpiView`, `ReportExecutiveKpiTab`, and `SqlServerSummaryTab` present dense numbers/charts without narrative interpretation. | Backend computes top/bottom offices, YoY deltas, and stale reports (`ReportFreshnessEvaluator.cs`). Small LLM turns those **pre-computed numbers** into a 4–6 bullet Persian executive briefing. | **High:** Never feed raw rows; feed ~15–25 pre-aggregated KPI lines. Cache summary per dataset refresh (`LastDataRefreshedAt`). |
| **5. Read-Only SQL `SELECT` Draft Helper** | `SqlServerReportModal.tsx` (1,706 lines) requires Admins to write raw T-SQL `SELECT` queries manually. | Given *only* table/column schema metadata (no row values), drafts a read-only `SELECT` query in T-SQL. | **Good with `qwen3:14b` (`think: false`):** Noticeably stronger T-SQL accuracy than 3B–4B models. Always enforce `ForbiddenSqlKeywordsRegex`, dry-run `TOP 10`, and require Admin review before saving. |

### 4.2 Mechanized Tax Refunds (`/refunds`, Articles 242 & 243 ق.م.م)
**Priority: P1 — Highest Time Savings per Dossier**

| Use Case | Current Pain Point | LLM Value & Workflow | CPU Feasibility & Guardrail |
|---|---|---|---|
| **1. Co-Author for `گزارش توجیهی` (Justification Report)** | `TaxRefundService.BuildJustificationReportDto` (L1404) fills rigid templates across the 5-tab `JustificationReportEditorModal.tsx` (`auditExaminationFindings`, `legalGroundsAndReasoning`, `inquiriesAndDebtClearanceSummary`, `receiptsVerificationNotes`, `auditorConclusion`). | Generates cohesive, formal administrative Persian paragraphs incorporating exact calculated values, debt clearance results, and receipt references—editable directly in the 5 tabs. | **High (per-tab generation):** Generate **one section at a time** (~120–250 tokens, `"think": false`) so CPU latency stays predictable on `qwen3:14b`. Inject all numbers, dates, and IBANs strictly from `RefundCalculationEngine`; verify numeric fidelity via regex post-check before displaying. |
| **2. Pre-Approval Completeness & Consistency Check** | Before Stage 6 (`OfficeHeadApproved`, where cases become **immutable**), reviewers must manually read `refundReason`, inquiry `description`, `transitionNotes`, and `WorkflowReturnModal` reasons. | Flags contradictions or missing details (e.g., *"علت درخواست استرداد با شرح نامه استعلام بدهی هم‌خوانی ندارد یا شماره نامه ذکر نشده"*), producing a compact advisory checklist. | **High:** Short text input, structured JSON checklist output. Strictly advisory—never blocks or triggers state transitions automatically. |
| **3. Local RAG Q&A on Art. 242/243 & Circulars** | Staff consult Direct Taxes Act articles, internal circulars, and `TaxSource` / `FinalityStage` legal descriptions outside the app. | Offline embedding index (`bge-m3` / `qwen3-embedding:0.6b`) over approved official PDFs/DOCX circulars. Returns exact source clauses/page numbers first; optionally synthesizes a short answer. | **High:** Retrieval-first UX returns relevant legal excerpts in `<1 s` even while the CPU LLM summarizes (or even if generation is disabled). Mandatory citation check. |
| **4. Supporting PDF Metadata Extraction** | `DocumentUploadModal.tsx` stores up to 25 MB PDFs with manual `title`/`description` entry and manual transcription into `InquiriesEditor.tsx`. | **Two-stage non-VLM CPU pipeline:** (1) Text PDFs via `UglyToad.PdfPig` (already installed!) or scanned PDFs via local **Tesseract OCR (`fas`)**; (2) Small LLM extracts structured JSON (`letterNumber`, `shamsiDate`, `issuingOffice`, `debtAmountRials`) to pre-fill forms. | **Medium (requires OCR binary for scans):** Avoid VLMs on CPU-only servers. Always display extracted fields beside `PdfViewerModal.tsx` for human confirmation. |
| **5. Conversational Refund Queue Triage** | Filtering stalled cases across 8 stages and offices takes multiple clicks. | Translates *"پرونده‌های معطل در مرحله استعلام بدهی بالای ۳۰ روز"* into standard `TaxRefundsController` filter parameters. | **High:** Same NL → JSON filter pattern as Reporting. |

### 4.3 Tax Debt & Statement Analysis (`/tax-debt`)
**Priority: P2 — Strongest Classification & Explanation Impact**

| Use Case | Current Pain Point | LLM Value & Workflow | CPU Feasibility & Guardrail |
|---|---|---|---|
| **1. Ambiguous Credit / Debt-Type Classification Fallback** | `frontend/lib/taxDebtEngine.ts` uses hardcoded regex/dictionaries (`classifyCredit`, `DEBT_TYPE_RENAME`) to distinguish `payment` vs. `offset` (`تهاتر`) and normalize debt categories. Unknown descriptions slip through. | Run deterministic regex first. Batch *only unclassified unique description strings* (deduplicated!) to Ollama to propose `payment` / `offset` / `other` + confidence + short rationale. | **Very High:** Deduplicating descriptions typically shrinks hundreds of rows to 5–15 short strings per file. |
| **2. 18-Field SQL Column Mapping Assistant** | `TaxDebtAnalysisService.AutoSuggestMapping` (L1250) struggles on custom third-party SQL tables feeding `TaxDebtImportModal.tsx`. | Hybrid fallback mapping unmapped SQL columns to the 18 canonical fields (`CANONICAL_MAPPING_FIELDS`). | **Very High:** Tiny JSON schema output; user confirms before saving `TaxSqlStatementSource`. |
| **3. Plain-Persian Taxpayer Debt & Penalty Briefing** | `TaxDebtGroupedTable.tsx` and `TaxDebtPenaltyTable.tsx` expose raw yearly breakdowns and Art. 190 / VAT day-by-day penalties that require effort to explain to managers or taxpayers. | Summarizes pre-computed `TaxDebtCalculationEngine` figures into a concise Persian brief (*"بیشترین جریمه دیرکرد مربوط به سال عملکرد ۱۴۰۱ به دلیل فاصله زمانی بین تاریخ سررسید تا اولین تهاتر است"*). | **High:** Grounded strictly in computed DTO totals; never recalculates penalties inside the LLM. |
| **4. Layout-Changed / Scanned Statement Fallback** | `TaxStatementPdfParser.cs` uses fixed X-coordinate bands for `TAC.SL16`. Format changes break parsing. | Reserve for future **OCR + targeted regex/LLM repair** when coordinate extraction fails—do not replace `PdfPig` for valid digital statements. | **Low–Medium on CPU:** Keep `PdfPig` as primary path; log failed layouts cleanly. |

### 4.4 Auditor Performance & SRS v1.0 (`/admin/auditor-metrics`)
**Priority: P2 — High Analytical & Coaching Value**

- **360° Coaching & Penalty-Attribution Narrative (`AuditorScorecardDrawer.tsx`, `SrsScorecardMatrixModal.tsx`):** Converts one auditor's pre-computed 8×7 score matrix (`FR-01`..`FR-08`, >15% adjustment deductions, delay days beyond 30/45/60 limits) into a concise Persian coaching paragraph identifying the exact category dragging Tier B → C and the smallest turnaround improvement needed to reach Tier A.
- **NL What-If Simulation Copilot:** Translates admin questions (*"اگر جریمه روزانه تاخیر را از ۰.۲۵ به ۰.۴۰ برسانیم؟"*) into simulation request JSON passed to `AuditorPerformanceController`. Deterministic simulation returns the exact rank shifts; LLM writes a 3-sentence summary.
- **Fuzzy Important-Case Matching Assist (`ImportantCasesUploadModal.tsx`):** When taxpayer TINs are missing or malformed during `300Parvande` Excel imports, combine **deterministic normalized string similarity (Levenshtein/Jaro-Winkler)** first, using the LLM only to disambiguate the top 3–5 close candidates—never auto-tagging without confirmation.

### 4.5 Employee Performance & Evaluation (`/reports`)
**Priority: P1 — Fastest Low-Risk Quick Win**

- **Upgraded `statusDescription` Drafting:** Replaces rigid `StringBuilder` wording from [`Employee.GenerateStatusDescription()`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Domain/Entities/Employee.cs#L185) on `reports/[id]/edit` with a single-click *"بازنویسی رسمی با هوش مصنوعی"* button (plus offline-queued bulk mode for `reports/search/page.tsx`). Keep the deterministic template as the instant fallback.
- **Natural-Language Employee Search:** Translates Persian queries (e.g., *"کارکنان واحد حسابرسی با کشف فرار مالیاتی بالا"*) into structured query params for `EmployeeReportsController` (strictly preserving ownership/role authorization).
- **Historical Dossier Brief:** Condenses multi-year `capabilities[]` and `AdministrativeStatus` records into a crisp 1-paragraph briefing for manager evaluation reviews.

### 4.6 Collaborative Payroll & Overtime (`/payroll`)
**Priority: P3 — Targeted Advisory Support Only**

- **Pre-Finalization Anomaly Briefing (`cycles/[id]`):** Deterministic C# code flags clusters hitting exact `120h`/`175h` caps, large month-over-month jumps, or outliers inside a `PositionTier`. The LLM turns those flagged records into a readable summary for reviewers.
- **Drafting `officerNotes` & `rejectionReason` (`department/[id]`, `cycles/[id]`):** Helps office heads and managers write concise, policy-compliant Persian explanations for returns or adjustments.
- **Active Rules & Workflow Q&A:** Explains why a row fails validation based on live `PayrollValidationRules` and `PayrollWorkflowStep` settings (e.g., *"چرا سیستم ۱۳۰ ساعت را قبول نمی‌کند؟"* → cites active `MaxOvertimeHoursLabor = 120`).
- **Excel Column Reconciliation:** Lightweight fallback when uploaded overtime/welfare/bonus Excel column headers differ slightly from templates.

### 4.7 Administration, Security & Onboarding (`/admin`)
**Priority: P2 — High Governance Value**

- **Audit Log Forensic Summarizer (`/admin/audit-logs`):** Translates raw `AuditLogInterceptor` JSON (`OldValues` / `NewValues` / `AffectedColumns`) into plain Persian sentences (e.g., *"کاربر X در تاریخ ۱۴۰۵/۱۰/۰۴ سقف اضافه‌کاری کارگری را از ۱۲۰ به ۱۳۵ ساعت تغییر داد"*) and supports NL filtering over entity/action/date. Redacted markers (`[REDACTED]`) remain untouched.
- **Effective RBAC & Menu Permission Explainer (`/admin/menu-settings`, `/admin/roles`):** Summarizes exactly what a selected role can see/execute across modules, standard reports, and action keys before an admin saves changes.
- **Route-Aware Onboarding & Help Bot:** Embedding search (`qwen3-embedding:0.6b`) over internal Persian user guides (6-step refund wizard, Pivot Studio, Excel-to-SQL sync, SRS matrix) tailored to the user's current route and role.

---

## 5. Where LLMs Should NOT Be Used (Anti-Patterns)

Do **not** delegate any of the following to Ollama (especially a small 3B–8B CPU model):

1. **Statutory & Financial Arithmetic:** Never compute Article 242/243 refunds, 1.5%/month delay damages, Article 190/VAT late penalties, payroll overtime totals, budget caps, or SRS 8×7 scores with an LLM. Small quantized models frequently miscalculate multi-digit Rial amounts.
2. **Authorization, RBAC & Office Scoping:** Never let prompt instructions or LLM responses decide permissions, `RequireModuleAccessAttribute`, or `officeScopeColumnName` row-level filtering.
3. **Unchecked Database Writes / DML:** Never allow LLM-generated `INSERT`, `UPDATE`, `DELETE`, `DROP`, or automatic `SqlRowEditPolicy` mutations or Excel-to-SQL syncs without deterministic code + explicit diff preview & human click.
4. **Autonomous Workflow Transitions:** Never let an LLM advance/return refund stages (especially Stage 6+ immutable cases) or finalize payroll cycles.
5. **High-Volume Bulk Processing in Request Threads:** Running a 4B–8B CPU model synchronously on 500 employee rows inside a single HTTP request will time out. Use **opt-in single-item actions** or a **bounded background queue** (`Channel<T>` / `IHostedService`) with progress polling.
6. **Raw Unredacted Secret/Credential Prompting:** Never send `ExternalSqlConnection` passwords, JWT secrets, DPAPI keys, password hashes, or unnecessary taxpayer IBANs/mobile numbers into LLM context.
7. **Heavy VLMs on CPU-Only Scanned PDFs:** Vision models (7B–11B) on CPU-only servers often take minutes per page. Pair `PdfPig` / **Tesseract `fas`** with a small text LLM instead.

---

## 6. Target Offline Reference Architecture (Ollama + ASP.NET Core 8)

```mermaid
flowchart LR
    UI["Next.js 14 RTL UI\n(Embedded Buttons + Scoped Assistant)"] --> API["LlmAssistantController\n(JWT + RBAC + Rate Limit)"]
    API --> Policy["MenuSettings Action Flags\n+ PiiRedactor + LlmAuditLog"]
    Policy --> Queue["SemaphoreSlim Gate\n(CPU Concurrency = 1–2)\n+ Response Cache"]
    Queue --> Orch["LlmOrchestrator\n(Prompt Templates + JSON Validation)"]
    Orch --> Det["Existing Deterministic Engines\n(Pivot / Builder / Refund / Debt / SRS)"]
    Orch --> Vec["Optional Local Vector Index\n(SQLite Embeddings / Cosine Sim)"]
    Orch --> Provider["ILlmProvider Abstraction"]
    Provider --> Ollama["Local Ollama Service\nhttp://127.0.0.1:11434\n(CPU-Only, Offline Models)"]
    Orch -. "Fallback when disabled/slow" .-> Legacy["Existing Templates & Heuristics\n(GenerateStatusDescription, SemanticMapper)"]
```

### Architectural Principles for CPU-Only Stability
- **Loopback-Only Binding:** Bind Ollama to `127.0.0.1:11434` (`OLLAMA_HOST=127.0.0.1:11434`) so client browsers never call Ollama directly. Every request flows through ASP.NET Core JWT + RBAC + rate limiting.
- **Zero Impact on `deployment_update.zip`:** Ollama binary and `E:\Ollama\Models` (or server `D:\OllamaModels`) reside outside the app publish folder. `build_deployment.ps1 -UpdateOnly` stays compact and never touches models.
- **Graceful Degradation:** Every AI button detects `GET /api/llm/health` (cached status). When Ollama is stopped, disabled in settings, or overloaded, UI falls back cleanly to deterministic templates (`GenerateStatusDescription`, `BuildJustificationReportDto`, `SemanticAuditFieldMapper`, `AutoSuggestMapping`).
- **Concurrency & Caching:** On CPU-only servers (~18 GB RAM), set `OLLAMA_NUM_PARALLEL=1` and `OLLAMA_MAX_LOADED_MODELS=2` (`qwen3:14b` + `qwen3-embedding:0.6b`), and protect generative calls in .NET with a **singleton** `LlmConcurrencyGate` (`SemaphoreSlim(1, 1)`) plus a short queue timeout (`503 Service Unavailable` with friendly Persian *"سرویس هوش مصنوعی موقتا مشغول است؛ لطفا چند لحظه بعد تلاش کنید"*). Cache deterministic outputs (executive summaries, audit log summaries, embeddings) keyed by data hash + model tag.
- **Embedding Search Lives Inside SQLite:** For catalog search, UI help, and small-to-medium circular collections (<50,000 chunks), store normalized `float[]` embeddings directly as `BLOB` in `taxsummary.db` (default for unified EF Core migrations and backups; if embedding storage later grows large, split into `taxsummary_ai.db` and update `build_deployment.ps1` / `APPLY_UPDATE.bat` to preserve it alongside `taxsummary.db`) and compute exact cosine similarity in C# in milliseconds—zero extra vector DB service required on Windows Server!

---

## 7. Security, Privacy & Deployment Prerequisites

Before enabling Phase 1 in production, resolve these prerequisites:

| # | Prerequisite | Codebase Location | Action Required |
|---|---|---|---|
| **1** | **CORS Hardening** | [`Program.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/Program.cs#L93-L101) | Replace `SetIsOriginAllowed(_ => true)` + `AllowCredentials()` with explicit `Cors:AllowedOrigins` matching `appsettings.json` (while verifying intranet IPs). |
| **2** | **JWT Secret Management** | [`appsettings.json`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/appsettings.json#L6-L8) | Remove hardcoded fallback `JwtSettings:SecretKey` in production deployments; rely on `JWT_SECRET_KEY` environment variable or DPAPI-protected store. |
| **3** | **LLM RBAC Action Keys** | `DefaultMenuSettings.cs`, `MenuSettingsContext.tsx` | Register granular permissions (`action_ai_assistant`, `action_ai_draft_narrative`, `action_ai_nl_reporting`, `action_ai_audit_summary`) so Admins enable features role-by-role. |
| **4** | **Prompt & Response Audit Trail** | New `LlmInteractionLog` (default: `taxsummary.db` via EF Core migration) | Log user ID, role, feature key, model tag, latency ms, token counts, success/fallback, and **redacted/hashed** prompt summary (never store secrets or raw unmasked taxpayer dumps). If later split to `taxsummary_ai.db`, ensure `build_deployment.ps1` / `APPLY_UPDATE.bat` preserves it. |
| **5** | **Dedicated `LlmPolicy` Rate Limiter** | [`Program.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/Program.cs#L114-L155) | Add a stricter **per-user** rate limit (`6–10 req/min`, partitioned by authenticated user ID claim with IP fallback—not IP-only like `GeneralPolicy`, since office staff share LAN/NAT IPs). |
| **6** | **PII Minimization (`PiiRedactor`)** | New Infrastructure service | Strip `ShebaNumber`, mobile numbers, national IDs, and taxpayer names before prompting whenever the task only needs ratios, statuses, or column headers (e.g., substitute `[MODI_1]` / `[IBAN_REDACTED]` and re-hydrate deterministically). |
| **7** | **Numeric Fidelity Guard** | New Application validator | Extract digits (normalizing Persian `۰-۹` / Arabic `٠-٩` → `0-9`) from generated narratives and warn/flag the UI if any currency/day number does not appear in the injected ground-truth DTO. |
| **8** | **Persian Normalization Consistency** | Reuse `SemanticAuditFieldMapper.Normalize` | Normalize `ي→ی`, `ك→ک`, `أ/إ/آ→ا`, ZWNJ (`\u200c`), and digits before embedding, prompting, and post-validating JSON fields. |

---

## 8. Prioritized Step-by-Step Verification-Gated Roadmap & Success Metrics

```mermaid
flowchart LR
    P0["Phase 0: Foundation (1–2 wks)\nSteps 0.1–0.6"] --> P1["Phase 1: Low-Risk Quick Wins (2–3 wks)\nSteps 1.1–1.4"]
    P1 --> P2["Phase 2: Structured Copilot & RAG (3–5 wks)\nSteps 2.1–2.4"]
    P2 --> P3["Phase 3: Deeper Workflows (4+ wks)\nSteps 3.1–3.3"]
```

> **Mandatory Rule:** Do **not** proceed to the next step until the current step's **Verification Gate** passes. Keep `Ollama:Enabled` set to `false` until Phase 0 completes end-to-end.

### Phase 0 — Foundation & Hardening

| Step | Action / Scope | Verification Gate (must pass before next step) |
|---|---|---|
| **0.1** | Verify local Ollama runtime & models (`qwen3:14b` + `qwen3-embedding:0.6b` in `E:\Ollama\Models`, loopback-only `127.0.0.1:11434`). | `ollama list` shows both models; `POST /api/chat` (`think: false`) returns valid Persian; `POST /api/embed` returns 1024-dim vector; zero outbound egress. |
| **0.2** | Harden CORS in [`Program.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/Program.cs#L93-L101) (use `Cors:AllowedOrigins` instead of `SetIsOriginAllowed(_ => true)`) and remove hardcoded production JWT fallback reliance. | `dotnet build Backend\TaxSummary.sln --nologo -v q` passes; allowed origin succeeds and disallowed origin is rejected. |
| **0.3** | Add `"Ollama"` config section (`Enabled: false`), `OllamaOptions`, singleton `LlmConcurrencyGate`, `ILlmProvider` (`Backend/TaxSummary.Application/Services/Llm/ILlmProvider.cs`), and `OllamaLlmProvider` registered in [`DependencyInjection.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Infrastructure/DependencyInjection.cs). | Unit tests with mocked `HttpMessageHandler` verify `think: false`, timeout, `LLM_DISABLED`, and `LLM_BUSY` when concurrency limit (`1`) is saturated. |
| **0.4** | Implement `PiiRedactor`, numeric fidelity validator (normalizing Persian `۰-۹` / Arabic `٠-٩` → `0-9`), `LlmInteractionLog` in `taxsummary.db` (EF migration), and **per-user** `LlmPolicy` rate limiter in `Program.cs`. | Unit tests verify IBAN/mobile/national-ID redaction, hallucinated-number detection, and per-user partition key fallback; `dotnet test` passes. |
| **0.5** | Register `MenuSettings` action keys (`action_ai_assistant`, `action_ai_draft_narrative`, `action_ai_nl_reporting`, `action_ai_audit_summary`) and add `LlmAssistantController` (`GET /api/llm/health` with `[Authorize]`, `[EnableRateLimiting("LlmPolicy")]`, `[RequireModuleAccess(...)]`). | Unauthenticated returns `401`, forbidden role returns `403`, excess calls return `429`, and `Enabled: false` returns `{ enabled: false }`. |
| **0.6** | Add `frontend/lib/api/llm.ts` and reusable `<AiActionButton />` (gated by `isActionVisible`, `AbortController` cancel button, graceful fallback when disabled). | `npx tsc --noEmit` and `npm run lint -- --quiet` pass; browser confirms button hides/disables cleanly when `Enabled: false`. |

### Phase 1 — Low-Risk Quick Wins (Embedded One-Click Features)

| Step | Action / Scope | Verification Gate (must pass before next step) |
|---|---|---|
| **1.1** | Employee `statusDescription` official rewrite on `/reports/[id]/edit` with side-by-side Apply / Discard preview (fallback: `Employee.GenerateStatusDescription()`). | Numeric fidelity check = 100% on 5 sample employees; stopping Ollama falls back cleanly to deterministic template with no JS/HTTP 500 error. |
| **1.2** | Tax Refund `گزارش توجیهی` per-tab drafting in `JustificationReportEditorModal.tsx` (`think: false`, `num_predict: 250`). | Tested on 5 sanitized refund cases: zero invented Rial amounts/dates/letter numbers; Stage 6+ immutability untouched. |
| **1.3** | Executive KPI & Audit Log forensic summaries cached in `LlmInteractionLog` by data hash + model tag. | Repeat request hits cache (`< 100 ms`); `[REDACTED]` markers stay intact; `dotnet test` + `npx tsc --noEmit` pass. |
| **1.4** | Report catalog semantic search powered by `qwen3-embedding:0.6b` (SQLite `BLOB` + C# cosine similarity + RBAC filter). | Unauthorized roles never see restricted reports in search results; search p95 `≤ 2 s`. |

### Phase 2 — Structured Copilot & Local RAG

| Step | Action / Scope | Verification Gate (must pass before next step) |
|---|---|---|
| **2.1** | NL → structured `PivotRequestDto` / `ReportBuilderRequestDto` / Filter JSON with strict column allowlist validator. | ≥ 95% schema validity on 30 golden Persian queries; invented field names are safely rejected without executing SQL. |
| **2.2** | Hybrid semantic column header mapper (runs `SemanticAuditFieldMapper.cs` / `AutoSuggestMapping` first; sends only unmapped headers to `qwen3:14b`). | Human-confirmation-only UI; recall improves over heuristic baseline with zero regressions on already-matched headers. |
| **2.3** | Art. 242/243 & circular local RAG (`qwen3-embedding:0.6b` retrieval-first + optional `qwen3:14b` summary). | Top-3 citation precision ≥ 90% reviewed by senior tax officer; exact source clause/page displays before generated summary. |
| **2.4** | Auditor 360° coaching prose & NL what-if simulation helper (`AuditorPerformanceService` computes all scores/ranks). | Zero score discrepancy vs. deterministic `AuditorPerformanceService`; prose only reflects injected DTO values. |

### Phase 3 — Deeper Workflows

| Step | Action / Scope | Verification Gate (must pass before next step) |
|---|---|---|
| **3.1** | Supporting PDF metadata extraction (`PdfPig` + optional local Tesseract `fas` OCR → `qwen3:14b` JSON pre-fill alongside `PdfViewerModal.tsx`). | Extracted fields never auto-save; human confirmation required before writing to inquiry records. |
| **3.2** | Tax Debt unclassified credit/offset fallback (deduplicated unique descriptions only) + 18-field SQL mapping fallback. | Regex-matched rows bypass LLM completely; `TaxDebtCalculationEngine` remains authoritative. |
| **3.3** | Payroll pre-finalization anomaly briefing & rule Q&A (`PayrollValidationRules` stays authoritative). | No autonomous cycle/stage transitions; phase-boundary `build_deployment.ps1 -UpdateOnly` succeeds and excludes Ollama/models. |

### Standard Per-Step Exit Commands

```powershell
# Backend verification (after every C# step)
dotnet build Backend\TaxSummary.sln --nologo -v q
dotnet test Backend\TaxSummary.sln --nologo -v q

# Frontend verification (after every TS/React step)
cd frontend; npx tsc --noEmit; npm run lint -- --quiet; cd ..

# Phase-boundary update package check (must NOT contain Ollama or model blobs)
powershell -ExecutionPolicy Bypass -File .\build_deployment.ps1 -UpdateOnly
```

### Target Evaluation Metrics (Golden Test Set Required)
Build a small offline golden benchmark (`30–50` sanitized Persian examples per task) before rolling out each phase:

| Metric | Target | Measurement Method |
|---|---|---|
| **Grounded Numeric Accuracy** | **100%** (zero fabricated numbers in accepted drafts) | Automated digit extraction check against ground-truth DTO |
| **Structured JSON Validity** | **≥ 95%** first-pass valid schema | Ollama `format` schema + C# `JsonSerializer` + allowlist validator |
| **Header Mapping Recall Improvement** | **+25–40%** over heuristic misses | Tested on 20 non-standard Sanim/Excel header sets |
| **RAG Citation Precision (Art. 242/243)** | **≥ 90%** relevant top-3 retrieved clauses | Human expert review by senior tax officer |
| **CPU p95 Latency (18 GB RAM / 10-vCPU class, `qwen3:14b`)** | **≤ 2 s** (embeddings), **≤ 30–60 s** (short JSON, `think: false`), **≤ 60–120 s** (draft paragraph, `num_predict: 200–350`) | Logged in `LlmInteractionLog.DurationMs` |
| **User Accept / Edit Rate** | **≥ 70%** drafted texts kept with minor edits | Track button clicks: *Apply* vs. *Regenerate* vs. *Discard* |
| **External Network Egress** | **0 bytes** | Verified via Windows Firewall outbound block on Ollama host |

---

## Appendix A — Sample Persian Prompts & JSON Schemas (Top 3 Use Cases)

> Keep system prompts **short and directive** on CPU-only models (`num_ctx: 2048–4096`) to minimize prompt-evaluation latency. Set `temperature: 0` (or `0.1–0.15` for drafting), always pass **`"think": false`** for `qwen3:14b` on direct/structured calls to suppress hidden chain-of-thought reasoning blocks, and pass Ollama's `format` JSON schema parameter for structured tasks.

### A.1 Use Case 1: NL → Structured `PivotRequestDto` (Reporting Studio)

**System Prompt:**
```text
You convert Persian tax reporting requests into a strict JSON pivot specification.
Rules:
1. Use ONLY field names from ALLOWED_FIELDS. Never invent fields or SQL.
2. Allowed aggregations: Count, CountDistinct, Sum, Average, Min, Max.
3. If the request cannot be mapped safely, set "supported": false and explain briefly in Persian.
4. Output JSON only matching the schema.
```

**User Message (Injected Metadata + Request):**
```json
{
  "ALLOWED_FIELDS": [
    {"field": "office_name", "label": "نام اداره", "type": "string"},
    {"field": "tax_source", "label": "منبع مالیاتی", "type": "string"},
    {"field": "fiscal_year", "label": "سال عملکرد", "type": "year"},
    {"field": "assessed_tax", "label": "مالیات تشخیصی", "type": "currency"},
    {"field": "final_tax", "label": "مالیات قطعی", "type": "currency"}
  ],
  "REQUEST": "جمع مالیات تشخیصی و قطعی ادارات را در سال ۱۴۰۳ به تفکیک منبع مالیاتی نشان بده"
}
```

**Ollama `format` JSON Schema:**
```json
{
  "type": "object",
  "properties": {
    "supported": { "type": "boolean" },
    "rowFields": { "type": "array", "items": { "type": "string" } },
    "columnField": { "type": ["string", "null"] },
    "values": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "field": { "type": "string" },
          "aggregation": { "type": "string", "enum": ["Count", "CountDistinct", "Sum", "Average", "Min", "Max"] }
        },
        "required": ["field", "aggregation"]
      }
    },
    "filters": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "field": { "type": "string" },
          "operator": { "type": "string", "enum": ["eq", "in", "gte", "lte", "contains"] },
          "value": { "type": "string" }
        },
        "required": ["field", "operator", "value"]
      }
    },
    "explanationFa": { "type": "string" }
  },
  "required": ["supported", "rowFields", "values", "filters", "explanationFa"]
}
```

### A.2 Use Case 2: Hybrid Semantic Column Mapping Fallback (Excel / SQL Upload)

Triggered **only** for columns that `SemanticAuditFieldMapper.cs` or `AutoSuggestMapping` failed to match deterministically.

**System Prompt:**
```text
Map unmapped Persian Excel/SQL column headers to the best semantic role from ALLOWED_ROLES.
Use "unknown" if confidence is below 0.6. Do not invent role names. Return JSON only.
```

**User Message:**
```json
{
  "ALLOWED_ROLES": ["taxpayer_tin", "taxpayer_name", "office_name", "tax_source", "fiscal_year", "assessed_tax", "final_tax", "notice_date", "current_status", "unknown"],
  "UNMAPPED_COLUMNS": [
    {"fieldName": "col_7", "header": "شناسه ملی/کد مودی در سنیم", "sample": "10100XXXXX"},
    {"fieldName": "col_12", "header": "مبلغ برگ آخر", "sample": "450000000"}
  ]
}
```

**Ollama `format` JSON Schema:**
```json
{
  "type": "object",
  "properties": {
    "mappings": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "fieldName": { "type": "string" },
          "suggestedRole": { "type": "string" },
          "confidence": { "type": "number" },
          "reasonFa": { "type": "string" }
        },
        "required": ["fieldName", "suggestedRole", "confidence", "reasonFa"]
      }
    }
  },
  "required": ["mappings"]
}
```

### A.3 Use Case 3: Grounded `گزارش توجیهی` Section Drafting (Tax Refunds)

Generate **one tab/section per call** (e.g., `legalGroundsAndReasoning`) so CPU latency stays predictable.

**System Prompt:**
```text
شما دستیار نگارش اداری اداره کل امور مالیاتی هستید.
یک بند رسمی، دقیق و مختصر فارسی (حداکثر ۱۲۰ کلمه) برای بخش «مستندات و استدلال قانونی» گزارش توجیهی استرداد بنویسید.
قوانین الزامی:
۱. فقط از اعداد، تاریخ‌ها و مواد قانونی موجود در JSON ورودی استفاده کنید. هیچ عدد، تاریخ یا شماره نامه‌ای اضافه نکنید.
۲. از لحن رسمی مکاتبات سازمان امور مالیاتی استفاده کنید.
۳. فقط متن نهایی پاراگراف را برگردانید (بدون توضیح اضافی).
```

**User Message (Pre-Computed & PII-Minimized Facts from `RefundCalculationEngine`):**
```json
{
  "article": "ماده ۲۴۲ و ۲۴۳ قانون مالیات‌های مستقیم",
  "taxSourceFa": "مالیات بر درآمد اشخاص حقوقی",
  "fiscalYear": "۱۴۰۲",
  "totalPaidRials": "۲,۵۰۰,۰۰۰,۰۰۰",
  "totalAssessedTaxRials": "۱,۹۰۰,۰۰۰,۰۰۰",
  "grossSurplusRials": "۶۰۰,۰۰۰,۰۰۰",
  "discoveredDebtsRials": "۱۵۰,۰۰۰,۰۰۰",
  "principalRefundRials": "۴۵۰,۰۰۰,۰۰۰",
  "delayMonths": 4,
  "delayDamagesRials": "۲۷,۰۰۰,۰۰۰",
  "grandTotalRefundableRials": "۴۷۷,۰۰۰,۰۰۰"
}
```

---

## Appendix B — CPU-Only Ollama Model Sizing, RAM, Latency & Tuning

> **Hardware Reality:** On **CPU-only** servers, token generation speed is dominated by **memory bandwidth** (DDR4/DDR5 channels) and **AVX2/AVX-512** instruction support, not just core count. Expect realistic speeds below on a typical Windows Server CPU (e.g., 8–16 core Intel Xeon / Core i7, dual-to-quad channel DDR4/DDR5). Always benchmark on the actual production CPU before selecting the final tag.

### B.1 Recommended Ollama Models (CPU-Only & Persian-Capable)

| Role | Model Tag | Approx. Disk / RAM (`Q4_K_M` + `num_ctx=2048–4096`) | Persian Quality | Expected CPU Speed (approx.) | Best Use in This App |
|---|---|---|---|---|---|
| **Installed Unified Chat / JSON / Draft Model** | **`qwen3:14b`** *(installed: `bdbd181c33f2`)* | **9.3 GB disk / ~10.5–12.5 GB RAM** | **High** (strong Persian prose, JSON & T-SQL) | ~1.5–3.5 tok/s *(use `think: false` + tight `num_predict`)* | Single unified model for structured JSON, NL→T-SQL, `گزارش توجیهی`, `statusDescription`, and summaries |
| **Installed Embeddings (RAG / Search)** | **`qwen3-embedding:0.6b`** *(installed: `ac6da0dfba84`)* | **639 MB disk / ~1–1.5 GB RAM** | Very Good (32K context, compact) | Extremely fast | Report catalog search, UI help search, Art. 242/243 circulars RAG |
| **Lighter Optional Alternative (Low-RAM Only)** | `qwen2.5:3b` *(or small `qwen3` 1.7B–4B tag)* | ~2.0–2.8 GB disk / ~3.5–5 GB RAM | Good (strong multilingual syntax & JSON) | ~8–18 tok/s | Only if deploying to smaller 8–12 GB RAM servers where `qwen3:14b` is too tight |
| **Optional Persian Prose Alternative** | `mshojaei77/gemma3persian` *(Gemma 3 4B fine-tune)* | ~3.0–3.5 GB disk / ~5–6 GB RAM | Very Good (native-tuned Persian tone) | ~5–12 tok/s | Optional lighter drafting model on low-RAM servers |
| **Optional Mid-Size Alternative** | `qwen2.5:7b` *(or `qwen3:8b` Q4_K_M)* | ~4.7–5.5 GB disk / ~7–10 GB RAM | Very Good | ~2.5–6 tok/s | Faster middle ground if `qwen3:14b` CPU latency feels too slow |
| **Optional Larger Embeddings** | `bge-m3` | ~1.2 GB disk / ~2 GB RAM | Excellent across 100+ languages incl. Persian | Very fast (~tens of chunks/sec) | Upgrade option if deeper multilingual RAG accuracy is needed |

> **Active Installed Combo (18 GB Total RAM, CPU-Only):**
> - **Generative (JSON + Persian Drafting):** `qwen3:14b` (always pass `"think": false`, `num_ctx: 2048–4096`, `keep_alive: "5m"`–`"10m"`).
> - **Embeddings:** `qwen3-embedding:0.6b` (639 MB — fits comfortably alongside `qwen3:14b` on 18 GB RAM).
> - **Avoid loading a second generative model** on 18 GB RAM to prevent OS paging and model-swap disk thrashing.

### B.2 Recommended Server Sizing Tiers

| Server Profile | Total / Free RAM | Recommended Combo | Concurrency Setting |
|---|---|---|---|
| **Minimum (Pilot)** | 8 GB free RAM | `qwen2.5:3b` + `qwen3-embedding:0.6b` | `OLLAMA_NUM_PARALLEL=1`, `num_ctx=2048` |
| **Current Dev & Target Prod (Installed)** | **~18 GB total RAM** | **`qwen3:14b` + `qwen3-embedding:0.6b`** | `OLLAMA_NUM_PARALLEL=1`, `OLLAMA_MAX_LOADED_MODELS=2`, `num_ctx=2048–4096`, `think: false` |
| **High-Spec CPU Server** | 32+ GB free RAM (multi-channel DDR5/Xeon) | `qwen3:14b` + `qwen3-embedding:0.6b` *(or `bge-m3`)* | `OLLAMA_NUM_PARALLEL=1–2`, `num_ctx=4096` |

### B.3 Essential Ollama Environment Variables & Request Options

```powershell
# Server-level environment variables (set for the Ollama task/service)
OLLAMA_HOST=127.0.0.1:11434        # Loopback only — never expose port 11434 on LAN
OLLAMA_MODELS=E:\Ollama\Models     # Local dev path (use e.g. D:\OllamaModels on server, outside deployment\)
OLLAMA_NUM_PARALLEL=1              # Prevents CPU thrashing across concurrent requests
OLLAMA_MAX_LOADED_MODELS=2         # Keep qwen3:14b + qwen3-embedding:0.6b warm (do NOT load a 2nd chat model)
OLLAMA_KEEP_ALIVE=5m               # Release ~10–12 GB RAM when idle while avoiding cold reloads during active bursts
```

And per-request `options` sent from ASP.NET Core:
- `think`: **`false`** (required for `qwen3:14b` on direct answers, Persian drafts, and strict JSON so CPU isn't wasted generating hidden reasoning tokens).
- `stream`: **`false`** when parsing structured JSON responses.
- `num_ctx`: `2048` (default: mapping/classification/audit diffs/JSON) or `4096` (longer RAG/drafting). Never leave at 32K+ on CPU.
- `num_predict`: `128–512` cap to prevent runaway CPU loops.
- `temperature`: `0`–`0.1` (JSON/mapping/extraction) or `0.15` (formal Persian prose).
- `num_thread`: leave default or tune to **physical cores − 1** (so ASP.NET Core, SQLite, and Next.js stay responsive).
- `HttpClient.Timeout`: **`180–300` seconds** for `qwen3:14b` on CPU.

---

## Appendix C — Air-Gapped Ollama Transfer, Runbook & Starter Code Blueprint

### C.1 Offline Model Download & Air-Gapped Transfer Runbook (Windows → Windows)

Because the production server has **no internet access**, use an internet-connected **Windows** staging machine with the **same or newer Ollama version**:

1. **On the Online Windows Staging PC — Pull Models:**
   ```powershell
   ollama pull qwen3:14b
   ollama pull qwen3-embedding:0.6b
   # Verify downloaded tags and approximate sizes:
   ollama list
   ```
2. **Locate & Export `blobs` and `manifests` (Critical: copy BOTH):**
   - Local dev path: `E:\Ollama\Models` (default is `%USERPROFILE%\.ollama\models`).
   - Copy **both** subfolders (`blobs\` and `manifests\`) onto approved transfer media (USB / internal file share).
   - **Also grab the Ollama Windows installer** (`OllamaSetup.exe`) from the staging machine for offline installation on the server.
   > [!WARNING]
   > **Three Common Windows Air-Gap Pitfalls:**
   > 1. **Missing `manifests\` causes silent deletion:** If `blobs\` are copied without matching `manifests\`, Ollama treats the weights as orphaned and **automatically deletes them** on startup.
   > 2. **Avoid pulling on Linux/WSL2 for a Windows server:** Linux stores blob filenames with colons (`sha256:abc...`), which are illegal on NTFS (`sha256-abc...`). Always pull on **native Windows** when deploying to Windows Server.
   > 3. **Ollama Desktop v0.40+ `db.sqlite` override:** `%LOCALAPPDATA%\Ollama\db.sqlite` (`settings.models`) overrides the `OLLAMA_MODELS` environment variable on startup. Configure **both** `OLLAMA_MODELS` and `settings.models` when using Ollama Desktop.
3. **On the Offline Production Windows Server — Install & Import:**
   - Install `OllamaSetup.exe` (do not rely on system-tray auto-start under a user session if running headless on reboot).
   - Create `E:\Ollama\Models` (or `D:\OllamaModels`, outside `deployment\` so `APPLY_UPDATE.bat` never touches it).
   - Copy both `blobs\` and `manifests\` into `E:\Ollama\Models\`.
   - Set machine-level environment variables (`OLLAMA_HOST=127.0.0.1:11434`, `OLLAMA_MODELS=E:\Ollama\Models`, `OLLAMA_NUM_PARALLEL=1`, `OLLAMA_MAX_LOADED_MODELS=2`, `OLLAMA_KEEP_ALIVE=5m`).
   - Register Ollama as a **Windows Task Scheduler** task (`TaxSummary-Ollama`, matching the existing `TaxSummary-Backend` / `TaxSummary-Frontend` pattern in `manage-autostart.ps1`): run `ollama.exe serve` as `SYSTEM` on `AtStartup` with `ExecutionTimeLimit = [TimeSpan]::Zero` and restart on failure.
4. **Verify Strictly Offline:**
   ```powershell
   ollama list
   # Confirm loopback-only binding & zero outbound dependency:
   Invoke-RestMethod http://127.0.0.1:11434/api/tags
   # Quick Persian smoke test (direct, no thinking block):
   $body = @{
     model = "qwen3:14b"
     messages = @(@{ role = "user"; content = "یک جمله رسمی فارسی درباره اهمیت انضباط مالیاتی بنویس." })
     stream = $false
     think = $false
     keep_alive = "5m"
     options = @{ temperature = 0.15; num_ctx = 2048; num_predict = 128 }
   } | ConvertTo-Json -Depth 5
   Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:11434/api/chat" -ContentType "application/json" -Body $body -TimeoutSec 180
   ```
   - Optional hardening: add a **Windows Firewall outbound block rule** for `ollama.exe` and `ollama_llama_server.exe` to guarantee zero external traffic.
   - Record SHA-256 checksums of transferred archives as part of standard IT release verification.

### C.2 Starter Backend Blueprint (Clean Architecture, ASP.NET Core 8)

Follows the exact layer boundaries of this repository (`Application` → `Infrastructure` → `Api`) and matches [`.agents/skills/tax-ollama-llm/SKILL.md`](file:///e:/projects/tax_summary_employee_app/.agents/skills/tax-ollama-llm/SKILL.md):

#### 1. Configuration (`appsettings.json` section — unified `"Ollama"` schema, off by default)
```json
"Ollama": {
  "Enabled": false,
  "BaseUrl": "http://127.0.0.1:11434",
  "Model": "qwen3:14b",
  "EmbeddingModel": "qwen3-embedding:0.6b",
  "TimeoutSeconds": 180,
  "MaxConcurrentRequests": 1,
  "NumCtx": 2048,
  "KeepAlive": "5m"
}
```

#### 2. `Backend/TaxSummary.Application/Services/Llm/ILlmProvider.cs`
```csharp
using System.Text.Json;

namespace TaxSummary.Application.Services.Llm;

public sealed record LlmChatResult(bool Success, string Content, string? Model, long DurationMs, string? Error = null);
public sealed record LlmEmbeddingResult(bool Success, float[] Vector, string? Error = null);

public interface ILlmProvider
{
    Task<bool> IsHealthyAsync(CancellationToken ct = default);
    Task<LlmChatResult> ChatAsync(
        string systemPrompt,
        string userPrompt,
        string? modelOverride = null,
        JsonElement? jsonSchemaFormat = null,
        int numPredict = 300,
        double temperature = 0.0,
        bool think = false,
        CancellationToken ct = default);
    Task<LlmEmbeddingResult> EmbedAsync(string text, CancellationToken ct = default);
}
```

#### 3. `Backend/TaxSummary.Infrastructure/Services/Llm/OllamaLlmProvider.cs`
```csharp
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TaxSummary.Application.Services.Llm;

namespace TaxSummary.Infrastructure.Services.Llm;

/// <summary>Register as Singleton so concurrent requests share one CPU gate.</summary>
public sealed class LlmConcurrencyGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    public LlmConcurrencyGate(IOptions<OllamaOptions> options)
        => _semaphore = new SemaphoreSlim(Math.Max(1, options.Value.MaxConcurrentRequests));
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _semaphore.WaitAsync(timeout, ct);
    public void Release() => _semaphore.Release();
    public void Dispose() => _semaphore.Dispose();
}

public sealed class OllamaLlmProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly OllamaOptions _options;
    private readonly LlmConcurrencyGate _gate;

    public OllamaLlmProvider(HttpClient http, IOptions<OllamaOptions> options, LlmConcurrencyGate gate)
    {
        _http = http;
        _options = options.Value;
        _gate = gate;
        _http.BaseAddress = new Uri(_options.BaseUrl);
        _http.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled) return false;
        try
        {
            using var resp = await _http.GetAsync("/api/tags", ct);
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<LlmChatResult> ChatAsync(
        string systemPrompt,
        string userPrompt,
        string? modelOverride = null,
        JsonElement? jsonSchemaFormat = null,
        int numPredict = 300,
        double temperature = 0.0,
        bool think = false,
        CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return new LlmChatResult(false, string.Empty, null, 0, "LLM_DISABLED");

        if (!await _gate.WaitAsync(TimeSpan.FromSeconds(5), ct))
            return new LlmChatResult(false, string.Empty, null, 0, "LLM_BUSY");

        var sw = Stopwatch.StartNew();
        try
        {
            var payload = new Dictionary<string, object?>
            {
                ["model"] = modelOverride ?? _options.Model,
                ["stream"] = false,
                ["think"] = think,
                ["keep_alive"] = _options.KeepAlive,
                ["messages"] = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                ["options"] = new
                {
                    temperature,
                    num_ctx = _options.NumCtx,
                    num_predict = numPredict
                }
            };
            if (jsonSchemaFormat.HasValue)
                payload["format"] = jsonSchemaFormat.Value;

            using var resp = await _http.PostAsJsonAsync("/api/chat", payload, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var content = doc.RootElement.GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
            var model = doc.RootElement.TryGetProperty("model", out var m) ? m.GetString() : _options.Model;
            return new LlmChatResult(true, content.Trim(), model, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            return new LlmChatResult(false, string.Empty, null, sw.ElapsedMilliseconds, ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<LlmEmbeddingResult> EmbedAsync(string text, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return new LlmEmbeddingResult(false, [], "LLM_DISABLED");
        try
        {
            using var resp = await _http.PostAsJsonAsync("/api/embed",
                new { model = _options.EmbeddingModel, input = text, keep_alive = _options.KeepAlive }, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var arr = doc.RootElement.GetProperty("embeddings")[0].EnumerateArray().Select(x => x.GetSingle()).ToArray();
            return new LlmEmbeddingResult(true, arr);
        }
        catch (Exception ex)
        {
            return new LlmEmbeddingResult(false, [], ex.Message);
        }
    }
}
```
> **DI, Auth & Rate-Limit Registration:**
> - In [`DependencyInjection.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Infrastructure/DependencyInjection.cs):
>   - `services.Configure<OllamaOptions>(configuration.GetSection("Ollama"));`
>   - `services.AddSingleton<LlmConcurrencyGate>();`
>   - `services.AddHttpClient<ILlmProvider, OllamaLlmProvider>();`
> - On `LlmAssistantController`, enforce `[Authorize]`, `[EnableRateLimiting("LlmPolicy")]` (partitioned by authenticated user ID claim with IP fallback in `Program.cs`), and `[RequireModuleAccess(...)]` ([`RequireModuleAccessAttribute.cs`](file:///e:/projects/tax_summary_employee_app/Backend/TaxSummary.Api/Attributes/RequireModuleAccessAttribute.cs)) paired with `MenuSettings` action keys.

### C.3 Minimal Next.js 14 RTL UI Pattern

- Create `frontend/lib/api/llm.ts` calling `GET /api/llm/health` (cached) and typed endpoints (`POST /api/llm/draft-status`, `POST /api/llm/draft-justification-section`, `POST /api/llm/suggest-pivot`, `POST /api/llm/suggest-column-mapping`, `POST /api/llm/summarize-audit-log`).
- Create a reusable `<AiActionButton />` component gated by `isActionVisible(actionKey)`:
  - Shows a clear Persian label + `Sparkles` icon when Ollama is healthy.
  - Shows a calm inline spinner with *"در حال پردازش روی سرور داخلی... (ممکن است چند ثانیه طول بکشد)"* while CPU inference runs, plus a **Cancel (`AbortController`)** button.
  - **Never auto-overwrites** user text or table mappings: opens a side-by-side preview/diff or populates a draft state requiring explicit *"اعمال"* (Apply) confirmation.
  - Silently disables or falls back to the deterministic template button when `health.enabled === false`.
