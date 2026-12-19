---
name: tax-reporting-analytics
description: >-
  Architecture and conventions for the Reporting and Analytics Engine (standard reports, dynamic cd_ SQLite tables, Excel ingest/tweak flows, executive dashboards, and printable A4 reports). Use whenever adding, modifying, or querying standard/custom reports.
---

# Tax Reporting & Analytics Engine

## 1. Reporting Domains
1. **Standard Predefined Reports**: In-memory LINQ / EF Core projections via `ExecutiveReportingService`.
2. **Dynamic Custom Excel Datasets (`cd_` SQLite tables)**: Runtime DDL/DML via `CustomDatasetService`.
3. **Executive KPI Dashboards**: Aggregations across operational & decree records.

## 2. Dynamic Dataset Rules (`cd_`)
- Custom tables **MUST** use prefix `cd_` (e.g. `cd_REP_1405`, `cd_REP_2`); `DeleteCustomReport` drops `DROP TABLE IF EXISTS "cd_{reportCode}"`.
- Supported `ReportColumnMetadata` types: `string`, `number`, `currency` (Rials, supports `hasAggregateSum`), `date` (`formatIsoToJalali`), `badge`, `year`.
- **SQL Injection Prevention**: Validate dynamic `sortBy`/filter columns against `config.Columns.Select(c => c.FieldName).ToHashSet(StringComparer.OrdinalIgnoreCase)` and parameterize all filter values.

## 3. Shamsi Dates & A4 Print Letterhead
- Single date source of truth: `frontend/lib/jalali.ts`. Render `ReportDefinitionDto.CreatedAt` via `formatIsoToJalali(report.createdAt, true)` with Lucide `Calendar`.
- Print layout: `@page { size: A4 landscape !important; margin: 6mm 8mm !important; }`. Header must show `"سازمان امور مالیاتی کشور - اداره کل امور مالیاتی استان خوزستان"`, `reportDef.title`/`code`, creation date, and `toPersianDigits(new Date().toLocaleDateString('fa-IR'))`.

## 4. TTL & Auto-Archival
- `ReportingRepository.GetAvailableReportsAsync` and `ExecutiveReportingService.ExecuteStandardReportAsync` enforce `r.IsActive && (r.ExpiresAt == null || r.ExpiresAt > DateTime.UtcNow)` for non-admins; `_reportingRepository.ArchiveExpiredReportsAsync` sets `IsActive = 0`.
- Admins manage expired reports under `بایگانی / غیرفعال` (`selectedSource === -1`) and renew TTL via `ReportTweakDrawer.tsx`.

## 5. Sync Checklist
Update across: `ReportDefinition.cs` (Domain) -> `ReportDefinitionDto.cs` (Application) -> `ReportingMappingProfile.cs` -> `CustomDatasetService.cs` (`CreateCustomDatasetAsync`, `TweakCustomReportAsync`) -> `frontend/types/reporting.ts` -> `frontend/app/reporting/standard/page.tsx`, `[code]/page.tsx`, `ExcelReportUploadModal.tsx`, `ReportTweakDrawer.tsx`.
