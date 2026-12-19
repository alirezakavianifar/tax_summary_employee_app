---
name: tax-service-ops
description: >-
  Operational runbook for managing and checking health of Backend (.NET 8, port 5000) and Frontend (Next.js 14, port 3000) services via scripts/manage-app.ps1. Use whenever starting, stopping, restarting, or diagnosing port conflicts or locked binaries.
---

# Service Operations (`scripts/manage-app.ps1`)

- **Ports**: Backend HTTP `:5000` (HTTPS `:5001`, `/health`, Swagger `/`) | Frontend `:3000`.
- **Always use `scripts/manage-app.ps1`** instead of raw `netstat` or ad-hoc `kill-port`—it refuses to kill protected processes (`System`, `Idle`, `svchost`, `w3wp`, `inetinfo`, `*portfolio*`) and cleanly waits/tree-kills bound PIDs:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\manage-app.ps1 status|health|start|stop|restart`
  - Component-specific: `start-backend`, `stop-backend`, `restart-backend`, `start-frontend`, `stop-frontend`, `restart-frontend`.
- **Before `build_deployment.ps1 -UpdateOnly`**: Check `status`; if backend is running, run `stop-backend` before publishing and `start-backend` afterward to prevent DLL file locks.
- **Health Checks**: `HTTP 200` = healthy; `HTTP 500` = missing migration/locked SQLite/DI error; port `5000` not listening = check `Backend/TaxSummary.Api/build_log.txt`.
