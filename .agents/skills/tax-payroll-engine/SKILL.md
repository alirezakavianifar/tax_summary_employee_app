---
name: tax-payroll-engine
description: >-
  Architectural rules, lifecycle stages, budget caps, and EPPlus RTL Excel export protocols for Collaborative Payroll and Overtime Processing (/payroll). Use whenever modifying payroll cycles, budget caps, 120-hour labor limits, or office submission workflows.
---

# Collaborative Payroll & Overtime Processing (`/payroll`)

## 1. Lifecycle States & Dynamic Role-Tree Workflow
- **Cycle (`PayrollCycleStatus.cs`)**: `Draft` -> `OpenForSubmission` -> `UnderReview` -> `Finalized` -> `Archived` (read-only).
- **Department Entry (`PayrollDepartmentStatus.cs`)**: `Pending` -> `Draft` -> `Submitted` -> `DeputyApproved` -> `Approved` (or `Rejected`), plus nullable `CurrentWorkflowStepKey` / `CurrentWorkflowStepOrder` for dynamic routing.
- **Role-Tree Workflow (`PayrollWorkflowStep`, `PayrollDepartmentApprovalAction`)**: Configured via `/admin/payroll-workflow` (`/api/payroll-workflow-settings`: `GET`, `PUT`, `POST /reset`). Default bottom-up order: `Expert` (off) -> `GroupHead` (off) -> `OfficeHead` (on) -> `Manager` (on) -> `DirectorGeneral` (on) -> `Treasury` (off). Disabled roles are skipped automatically and submit/review button labels update dynamically from `nextWorkflowStepTitle` / `currentWorkflowStepTitle`.

## 2. Dynamic Validation Rules & Statutory Caps
- **Configurable Rules (`PayrollValidationRules`)**: Admin-managed via `/admin/payroll-rules` (`/api/payroll-validation-rules`: `GET`, `PUT`, `POST /reset`). Passed into `PayrollEmployeeItem.UpdateAdjustments(..., rules)` and exposed on `PayrollDepartmentEntryDto.ValidationRules` so backend & frontend stay synced:
  - `MaxWelfarePercentage` (default `100.0`), `EnableMinWelfareThreshold` (default `false`), `MinWelfarePercentageThreshold` (`30.0`)
  - `MaxOvertimeHoursStandard` (default `175.0`), `MaxOvertimeHoursLabor` (default `120.0`), `EnableMinOvertimeThreshold` (default `false`), `MinOvertimeHoursThreshold` (`30.0`), `RequireIntegerOvertime` (default `false`)
- **Static Fallbacks (`PayrollBusinessRules.cs`)**: `MaxWelfarePercentage = 100.0`, `MaxOvertimeHoursStandard = 175.0`, `MaxOvertimeHoursLabor = 120.0`.
- **No hard-coded `0 or >= 30` rule** — minimum non-zero thresholds are strictly opt-in via `PayrollValidationRules`.
- **Departmental Budget Cap**: Total overtime + welfare assigned in `PayrollDepartmentEntry` must never exceed `BudgetCapAmount` / `AllocatedHours`.
- **Position Tiers (`PositionTier.cs`)**: `GroupHead`, `SeniorExpert`, `OtherStaff`.

## 3. Excel Ingestion & EPPlus 7 Export
- **Ingestion**: Sanitize strings with `FormulaInjectionSanitizer` (`=`, `@`, `+`, `-`) and validate national IDs/personnel numbers against `taxsummary.db`.
- **EPPlus 7 Export (`IPayrollExcelExportService` / `PayrollCycleService.ExportMasterExcelAsync`)**: Set `worksheet.View.RightToLeft = true`, use live Excel formulas (`SUM`, `AVERAGE`, `IF`) for totals, and format Rials as `#,##0` and hours as `0.0`.
- **Master Export Modes (`GET /api/payroll/cycles/{id}/export-master?singleSheet=false|true`)**:
  - `singleSheet=false` (default): multi-sheet workbook (one worksheet per office).
  - `singleSheet=true`: single consolidated RTL worksheet (`تجمیعی همه ادارات`) with all offices sorted by office & personnel number, AutoFilter, frozen header row (`row 4`), `#,##0` Rial formatting, and live `SUM(...)` grand totals.
- **Dynamic Export RBAC**: Both buttons are independently controlled via `MenuSettings` (default: `Admin` only) — `action_payroll_export_master_multi` and `action_payroll_export_master_single` — enforced dynamically in `PayrollCyclesController.ExportMasterExcel` and gated via `isActionVisible(...)` on `/payroll/cycles/[id]`.

## 4. Endpoints, Pages, Freshness, Archive Tabs & Compact Layout
- **Controllers**: `PayrollCyclesController.cs` (`/api/payroll/cycles`), `PayrollWorkflowSettingsController.cs` (`/api/payroll-workflow-settings`), `PayrollValidationRulesController.cs` (`/api/payroll-validation-rules`).
- **Freshness & `بایگانی` Tabs**: `PayrollCycleSummaryDto` and `PayrollDepartmentEntrySummaryDto` compute `IsNewest`, `IsRecent`, `IsActionRequired`, and `PendingActionCount` (no DB migration). Both `/payroll/my-department` and `/payroll/cycles` separate newest active lists from old/completed/superseded items via a dedicated **`بایگانی`** tab (`PayrollFreshnessBadge.tsx`).
- **Compact Above-the-Fold UI**: Keep list/catalog headers compact (single-line title + inline actions, compact KPI strip, combined tabs + search + collapsible `فیلترها`, single-row scrollable category pills) so primary cards stay visible above the fold at `1366×768`.
- **Frontend Pages**: `frontend/app/payroll/page.tsx`, `cycles/page.tsx`, `cycles/[id]/page.tsx`, `my-department/page.tsx`, `department/[id]/page.tsx`, `admin/payroll-workflow/page.tsx`, `admin/payroll-rules/page.tsx`.
- **Menu Registration Checklist**: New payroll/admin pages/actions must be registered in `DefaultMenuSettings.cs`, `frontend/contexts/MenuSettingsContext.tsx` (`ACTION_ROUTE_MAP`), and (for sidebar items) `frontend/lib/modules/portalRegistry.ts`.
