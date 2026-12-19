---
name: tax-payroll-engine
description: >-
  Architectural rules, lifecycle stages, budget caps, and EPPlus RTL Excel export protocols for Collaborative Payroll and Overtime Processing (/payroll). Use whenever modifying payroll cycles, budget caps, 120-hour labor limits, or office submission workflows.
---

# Collaborative Payroll & Overtime Processing (`/payroll`)

## 1. Lifecycle States
- **Cycle (`PayrollCycleStatus.cs`)**: `Draft` -> `OpenForSubmission` -> `UnderReview` -> `Finalized` -> `Archived` (read-only).
- **Department Entry (`PayrollDepartmentStatus.cs`)**: `Pending` -> `Draft` -> `Submitted` -> `DeputyApproved` -> `Approved` (or `Rejected`).

## 2. Statutory Limits & Caps (`PayrollBusinessRules.cs`)
- `MaxWelfarePercentage = 100.0`, `MinWelfarePercentageThreshold = 30.0`
- `MaxOvertimeHoursStandard = 175.0` (civil service)
- `MaxOvertimeHoursLabor = 120.0` (statutory Iranian Labor Code Art. 59 ceiling — reject >120h for labor contracts with Persian error)
- `MinOvertimeHoursThreshold = 30.0` (hours 1–29 disallowed unless exception granted; 0 or >= 30)
- **Departmental Budget Cap**: Total overtime + welfare assigned in `PayrollDepartmentEntry` must never exceed `BudgetCapAmount` / `AllocatedHours`.
- **Position Tiers (`PositionTier.cs`)**: `GroupHead`, `SeniorExpert`, `OtherStaff`.

## 3. Excel Ingestion & EPPlus 7 Export
- **Ingestion**: Sanitize strings with `FormulaInjectionSanitizer` (`=`, `@`, `+`, `-`) and validate national IDs/personnel numbers against `taxsummary.db`.
- **EPPlus 7 Export (`IPayrollExcelExportService`)**: Set `worksheet.View.RightToLeft = true`, use live Excel formulas (`SUM`, `AVERAGE`, `IF`) for totals, and format Rials as `#,##0` and hours as `0.0`.

## 4. Endpoints & Pages
- `PayrollCyclesController.cs` (`/api/payrollcycles`): `GET /active`, `POST /{id}/submit-department`, `POST /{id}/approve`, `GET /{id}/export-excel`.
- Frontend: `frontend/app/payroll/page.tsx`, `cycles/[id]/page.tsx`, `SendToOfficesModal.tsx`.
