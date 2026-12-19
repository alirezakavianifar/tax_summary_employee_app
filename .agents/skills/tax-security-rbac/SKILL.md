---
name: tax-security-rbac
description: >-
  Security architecture, JWT/refresh cookie rotation, RBAC roles (Admin, Manager, Employee, OfficeHead, Expert, Auditor), dynamic MenuSetting navigation, branding, and audit logs.
---

# Security Architecture, RBAC & Dynamic Menus

## 1. Auth & Token Lifecycle
- **Access Token**: Short-lived HS256 JWT (15 min) held strictly in memory (`tokenManager.ts`); claims: `nameid`, `unique_name`, `role`, `officeId`, `fullName`.
- **Refresh Token**: Stored in SQLite (`RefreshToken`), delivered via `HttpOnly`, `SameSite=Strict`, `Secure` cookie (7-day lifetime, IP/UserAgent bound). Every `POST /api/auth/refresh-token` rotates and revokes the old token.

## 2. RBAC Roles (`UserRole` in `frontend/types/auth.ts` & `Domain/Entities/Role.cs`)
- `Admin` (مدیر ارشد سیستم): Full access (users, settings, branding, rules, menus, audit logs).
- `Manager` (مدیر کل / معاون): Payroll final approvals, refund stage 6, executive reporting.
- `OfficeHead` (رئیس امور مالیاتی): Art. 238 agreements, office payroll & performance reviews.
- `Expert` (کارشناس مسئول): Refund stage 2/3 reviews, justification reports, dataset tweaking.
- `Auditor` (کارشناس رسیدگی / ممیز): Personal scorecards, assigned dossiers, assessment details.
- `Employee` (کارمند عادی): Profile, attendance, overtime history.

## 3. Dynamic Menus, Rate Limits, Auditing & Branding
- **Menus**: Backed by `MenuSetting` + `MenuSettingsContext.tsx` (`isActionVisible(actionKey, moduleKey)`). Wrap every protected page in `<ProtectedRoute requiredRoles={[...]} requiredModule="..." requiredAction="...">`.
- **Rate Limits (`Program.cs`)**: `AuthPolicy` (10 req/min/IP on `/api/auth/login`), `GeneralPolicy` (100 req/min/IP sliding window). Decorate business controllers with `[ApiController]`, `[Route("api/[controller]")]`, `[EnableRateLimiting("GeneralPolicy")]`, `[Authorize]`.
- **Audit Logs**: `AuditLogInterceptor.cs` records `POST`/`PUT`/`DELETE` mutations (User ID, IP, entity, before/after JSON) into `AuditLog`.
- **Branding (`/admin/branding`)**: Logo via `IFileStorageService`, titles/footer settings in `SystemSetting`.
