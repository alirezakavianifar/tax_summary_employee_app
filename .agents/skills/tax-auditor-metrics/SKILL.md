---
name: tax-auditor-metrics
description: >-
  Domain rules, mathematical models, and scoring algorithms for the Tax Assessment Employee Performance Evaluation System (SRS v1.0 & Sanim Auditor Metrics). Use whenever updating the 8x7 scoring weight matrix, indicators (FR-01 to FR-08), delay deductions, Important Cases ingestion, Sanim imports, or provincial scorecards.
---

# Tax Auditor Performance & SRS v1.0 Evaluation

Implements INTA circular **دستورالعمل مصوب ارزیابی عملکرد کارکنان رسیدگی مالیاتی (SRS v1.0)** at `/admin/auditor-metrics`.

## 1. 7 Tax Categories & 8 Indicators
- **Categories (7)**: Corporate Major Cases (`۳۰۰ پرونده مهم حقوقی`), Other Corporate, VAT Major Cases, Other Legal VAT, Business Income/Individuals, Individual VAT, Property Tax.
- **Indicators (FR-01..FR-08)**:
  - `FR-01`: Issued Tax Assessments (`برگ تشخیص`)
  - `FR-02`: Finalized Tax Assessments (`برگ قطعی`)
  - `FR-03`: Taxpayer Acceptance (`تمکین مودی`)
  - `FR-04`: Article 238 Agreements (`توافق ماده ۲۳۸ ق.م.م`)
  - `FR-05`: Assessment Growth (`>700%` corporate, `>500%` individual)
  - `FR-06`: Finalized Tax Adjustment Penalty (deduction when finalized tax drops `>15%` vs assessment)
  - `FR-07`: Assessment Issuance Speed (actual vs `30/45/60` allowed days)
  - `FR-08`: Finalization Speed (days to final decree)

## 2. Mathematical Model (`AuditorEvaluationRuleSet`)
- **Growth Gating (`FR-05`)**: `legalGrowthPercentage > ruleSet.GrowthThresholdLegalEntity` (`700%`); `individualGrowthPercentage > ruleSet.GrowthThresholdIndividual` (`500%`).
- **Adjustment Penalty (`FR-06`)**: if `reductionPercentage > ruleSet.AdjustmentThreshold` (`15%`), `penaltyPoints = (reductionPercentage - ruleSet.AdjustmentThreshold) * ruleSet.AdjustmentPenaltyRate`.
- **Speed Penalty (`FR-07`, `FR-08`)**: if `actualProcessingDays > allowedDays`, `delayPenalty = (actualProcessingDays - allowedDays) * ruleSet.DailyDelayPenalty` (`0.25` pts/day).
- **Net Score**: `Math.Max(ruleSet.AllowNegativeSpeedScore ? decimal.MinValue : 0m, grossPositiveScore - totalPenalties)`.
- **Tiers**: `A` (`>85`), `B` (`70–84.9`), `C` (`50–69.9`), `D` (`<50`).

## 3. Sanim Sync, Important Cases & Scorecards
- `scripts/import_sanim_data.py` imports Sanim exports into `SanimAuditAssessment` in SQLite.
- `ImportantCasesUploadModal.tsx` detects TIN/tracking/name columns from Excel and tags matching Sanim rows (`MajorCasesTag` e.g. `300Parvande`, `100Parvande`) in Append or Replace-All mode.
- `/admin/auditor-metrics` switches between `SRS بخشنامه مصوب` and `شاخص‌های ترکیبی سنیم` and prints an A4 landscape 8x7 scorecard.
