---
name: tax-deployment-packaging
description: >-
  Standards for offline Windows Server deployments and minimal update packaging (-UpdateOnly) via build_deployment.ps1, SQLite/media preservation, and manage-app.ps1 health checks.
---

# Offline Deployment & Minimal Update Packaging

Target environment: isolated intranet Windows Server 2019/2022 (`:3000` Next.js 14 standalone + portable Node v20 -> `:5000` ASP.NET Core 8 + SQLite `taxsummary.db` + `uploads/photos/`).

## 1. Minimal Update Package (`-UpdateOnly`)
Always rebuild after completing code updates (per `AGENTS.md`), once verification passes:
```powershell
powershell -ExecutionPolicy Bypass -File .\build_deployment.ps1 -UpdateOnly
```
- Do **not** pass `-Quiet` (currently triggers a PowerShell 5.1/npm parsing error: `Unknown command: "pm"`).
- Outputs `deployment_update.zip` (app `TaxSummary*.dll`/deps + `.next/standalone` + static/public assets + `APPLY_UPDATE.bat`).
- Excludes portable Node/.NET runtimes, `taxsummary.db`, and `uploads/photos/` so production data is never overwritten.

## 2. Full Package (First-Time Server Setup)
```powershell
powershell -ExecutionPolicy Bypass -File .\build_deployment.ps1 -Zip -Quiet
```
Produces `deployment.zip` (~280 MB) with runtimes, initial DB, and unified `TAX_SUMMARY.bat` + `manage-autostart.ps1`.

## 3. Server Update & Health Verification
- On server: extract `deployment_update.zip` adjacent to `deployment/`, run `.\APPLY_UPDATE.bat` as Administrator (stops scheduled tasks + deployment-scoped processes, copies binaries/scripts, migrates/restarts scheduled tasks if installed, and cleans up legacy `.bat` files).
- Verify locally/on server via `.\scripts\manage-app.ps1 status|health|restart` (`http://localhost:5000/health` and `http://localhost:3000`) or `deployment\TAX_SUMMARY.bat status` on production.

## 4. Background Auto-Start & Reboot Survival (Windows Task Scheduler)
Zero-dependency offline production setup using built-in Windows Task Scheduler (bundled in `deployment_update.zip` and full packages):
- **Unified files** (`deployment/`): `TAX_SUMMARY.bat` (interactive menu `[0-9]` + CLI subcommands: `status|install|start|stop|restart|uninstall|console|backend|frontend|logs|run-backend|run-frontend`) and `manage-autostart.ps1`.
- **One-time setup**: Right-click `deployment\TAX_SUMMARY.bat` → **Run as administrator** → choose `[2]` (Install / Enable Background Auto-Start), then `[1]` (Status) to verify both tasks are `Running` and `:5000/health` + `:3000` respond.
- **Task configuration**: `TaxSummary-Backend` and `TaxSummary-Frontend` run `TAX_SUMMARY.bat run-backend` / `run-frontend` as `SYSTEM` on `AtStartup` (no login required, headless Session 0, frontend delayed `PT10S`), with `ExecutionTimeLimit = [TimeSpan]::Zero` (overrides the 72-hour default kill), `RestartCount = 5` / `RestartInterval = 1m`, and stdout/stderr logs in `deployment\logs\` (auto-rotated to `.prev.log` at 20 MB).
- **Process isolation**: `manage-autostart.ps1` only stops `TaxSummary.Api.exe` / `node.exe` processes matching the deployment directory path (safe alongside other Node.js apps).
- **Windows Server / PowerShell 5.1 gotchas** (always preserve when editing `.bat`/`.ps1` deployment scripts):
  - Always invoke `powershell.exe`, `schtasks.exe`, and `cmd.exe` by full path (`%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe`, `%SystemRoot%\System32\schtasks.exe`, `%SystemRoot%\System32\cmd.exe`) because stripped server `PATH` environments can fail with `'powershell' is not recognized`.
  - Never use `$PSScriptRoot` inside a `param()` default initializer (it can evaluate to `""` in PowerShell 5.1, throwing `GetFullPath: "The path is not of a legal form."`); resolve `$DeployDir` inside the script body and pass `-DeployDir "%~dp0."` (trailing `.` prevents `\"` quote-escaping).
  - Always preserve `exit /b %EXITCODE%` in `run-backend` / `run-frontend` (Task Scheduler needs the non-zero exit code to trigger crash auto-restart).
