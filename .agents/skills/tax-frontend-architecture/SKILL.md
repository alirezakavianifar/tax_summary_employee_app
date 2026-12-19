---
name: tax-frontend-architecture
description: >-
  Architectural patterns, component hierarchy, API client standards, and routing guidelines for the Next.js 14 App Router frontend. Use whenever creating or editing React components, pages under frontend/app, API clients in frontend/lib/api, contexts, or role-based protected routes.
---

# Frontend Architecture & Next.js 14 App Router

## 1. Structure (`frontend/`)
- `app/`: `layout.tsx` (Vazirmatn, `AuthProvider`, `MenuSettingsProvider`, `AppShell`), `page.tsx`, `admin/`, `payroll/`, `refunds/`, `reporting/`.
- `components/`: `layout/` (`AppShell`, `TopBar`, `SidebarNav`, `usePortalNavigation`), domain folders (`admin/`, `payroll/`, `portal/`, `refunds/`, `reporting/`), shared (`CustomSelect.tsx`, `PhotoUpload.tsx`, `ProtectedRoute.tsx`, `ShamsiDatePicker.tsx`, `ShebaInput`).
- `contexts/`: `AuthContext.tsx`, `MenuSettingsContext.tsx`.
- `lib/`: `api/client.ts` (Axios + JWT + 401 refresh + 60s timeout), `api/auth.ts`, `api/<feature>.ts`, `constants/`, `icons/`, `jalali.ts`.
- `types/`: TypeScript DTO contracts.

## 2. App Router Rules
- Add `'use client'` on line 1 for hooks, browser APIs, or handlers; keep layouts lightweight server components where possible.
- **Mandatory `<Suspense>` for `useSearchParams()`**: Any component calling `useSearchParams()` MUST be wrapped in `<Suspense>` or `next build` bails out of static optimization.

## 3. API Client Protocol (`@/lib/api`)
- **Never** use raw `fetch()` or ad-hoc `axios.create()` for backend calls; always import `apiClient` from `@/lib/api/client` (handles JWT Bearer, silent HttpOnly 401 refresh, 60s timeout).
- Group endpoints in `frontend/lib/api/<feature>.ts`.
- Extract backend `Result.Failure` errors via `err.response?.data?.error || 'خطایی در پردازش درخواست رخ داد.'`.

## 4. Access Control & Dynamic Menus
- Wrap protected pages in `<ProtectedRoute requiredRoles={[...]} requiredModule="..." requiredAction="...">`.
- When adding a module or action route: update `MODULE_KEY_MAP` and `ACTION_ROUTE_MAP` in `frontend/contexts/MenuSettingsContext.tsx`, and register seed defaults in `Backend/TaxSummary.Domain/Common/DefaultMenuSettings.cs`.

## 5. Forms, Shared Components & Verification
- Maintain `[submitting, setSubmitting]` lock state to prevent double submits; normalize digits with `toEnglishDigits()` before sending.
- Prefer `<ShamsiDatePicker />`, `<CustomSelect />`, `<PhotoUpload />`, `<ShebaInput />`.
- Offline standalone build (`output: 'standalone'`): never add external font/CSS CDNs. Verify with `npx tsc --noEmit` / `npm run lint -- --quiet` (and `npm run build` for standalone verification), checking RTL alignment (`dir="rtl"`).
