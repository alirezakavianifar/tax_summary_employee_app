---
name: tax-clean-architecture
description: >-
  Guidelines and checklists for adding or modifying full-stack features in Clean Architecture (ASP.NET Core 8 Web API + Next.js 14 App Router). Use whenever creating or updating entities, endpoints, DTOs, services, or frontend API integrations.
---

# Clean Architecture Full-Stack Feature Skill

## 1. Layer Dependency Rules
- `Backend/TaxSummary.Domain`: Pure domain only (entities, value objects, `Result`/`Result<T>`, repository interfaces). Zero EF Core or ASP.NET Core dependencies.
- `Backend/TaxSummary.Application`: Service interfaces/implementations, DTOs, AutoMapper (`Mapping/MappingProfile.cs`), FluentValidation validators (Persian messages). Depends strictly on `Domain`.
- `Backend/TaxSummary.Infrastructure`: `TaxSummaryDbContext`, Fluent API `Data/Configurations/`, repository implementations, file storage, MiniExcel/EPPlus.
- `Backend/TaxSummary.Api`: Controllers (`[ApiController]`, `[Route("api/[controller]")]`, `[EnableRateLimiting("GeneralPolicy")]`, `[Authorize]`), `Program.cs` DI registration, maps `Result` failures to `BadRequest(new { error = result.Error })`.
- `frontend/`: Types in `types/<feature>.ts`, modular clients in `lib/api/<feature>.ts` using shared `apiClient`, pages/components with Persian loading/empty/error states.

## 2. Feature Checklist
1. **Domain**: Add/update entity or `ValueObject`, return `Result` / `Result<T>` from `TaxSummary.Domain.Common`.
2. **Infrastructure**: Add Fluent API config (keys, indexes on `PersonnelNumber`/`TrackingNumber`/dates, explicit `DeleteBehavior.Restrict`/`Cascade`) + `DbSet<T>` in `TaxSummaryDbContext.cs`.
3. **Application**: Add DTOs (`DTOs/<Feature>/`), AutoMapper profile, FluentValidation rules (Persian `.WithMessage(...)`), and service methods accepting `CancellationToken cancellationToken = default` and returning `Task<Result<T>>`/`Task<Result>`.
4. **API**: Add controller endpoints with `ILogger<T>`, `[Authorize]` / `[Authorize(Roles = ...)]`, `[EnableRateLimiting("GeneralPolicy")]`, and register in `Program.cs`.
5. **Frontend**: Add types (`types/`), API functions (`lib/api/`), and UI (`app/` + `components/`).

## 3. Security & SQLite Rules
- Sanitize Excel imports/exports with `FormulaInjectionSanitizer`.
- Restrict admin/destructive actions to `[Authorize(Roles = "Admin")]`.
- SQLite (`taxsummary.db`): use `long` or `decimal` for Rials (avoid 32-bit `int` overflow) and paginate (`Skip`/`Take`) on large queries.

## 4. Verification
- Backend: `dotnet build Backend/TaxSummary.sln --nologo -v q`
- Frontend: `cd frontend; npx tsc --noEmit` (or `npm run build` for standalone check)
- Live health: `.\scripts\manage-app.ps1 health`
