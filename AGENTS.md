# Agent Instructions

## Git Remote

Changes must be pushed to:

**https://github.com/alirezakavianifar/tax_summary_employee_app.git**

Ensure the remote `origin` points to this URL. If not configured, use: `git remote add origin https://github.com/alirezakavianifar/tax_summary_employee_app.git` (or `git remote set-url origin <url>` to update).

## .gitignore

If `.gitignore` does not exist, create one based on the codebase structure and language. Adapt entries to match the project's technologies and build output locations.

## File Creation Policy

**NEVER create markdown (.md) files unless the user explicitly requests it.** This includes documentation files, README files, plan files, or any other .md files. Only create markdown files when the user specifically asks for them.

## README Maintenance Policy

Keep the root `README.md` accurate for **new core modules, major architectural changes, or deployment changes** (skip updating `README.md` for routine bugfixes, refactors, or minor UI tweaks).

## Git Push Workflow

When the user uses the keyword "push" in a request (e.g., "please push these changes", "push", or similar):

1. `git add .`
2. Infer a concise, descriptive commit message from recent changes (unless provided).
3. `git commit -m "<inferred_message>"`
4. `git push` (or `git push -u origin <branch>` if upstream is unset).

Execute proactively without asking extra confirmation when the user explicitly said "push".

## Token-Efficient Verification & Packaging Workflow

- **Iterative verification** (during coding): run quiet checks instead of full packaging:
  - Backend: `dotnet build Backend\TaxSummary.sln --nologo -v q` / `dotnet test Backend\TaxSummary.sln --nologo -v q`
  - Frontend: `npx tsc --noEmit` / `npm run lint -- --quiet` (in `frontend`)
- **Minimal Update Package** (`deployment_update.zip`): **always rebuild after completing code updates** (after verification passes) so the server update archive stays current:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build_deployment.ps1 -UpdateOnly
  ```
  Outputs `deployment_update.zip` (app binaries + Next.js standalone build only; excludes runtimes, `taxsummary.db`, and uploads). When built, report `deployment_update.zip` with deployment steps (`Extract next to deployment folder -> Run APPLY_UPDATE.bat -> Run START_ALL.bat`). (Do **not** pass `-Quiet`, as it currently triggers a PowerShell 5.1/npm parsing error: `Unknown command: "pm"`.)

## Local Offline LLM (Ollama)

When building, configuring, or testing local LLM features against Ollama (`qwen3:14b` at `http://127.0.0.1:11434`, stored in `E:\Ollama\Models`), read `.agents/skills/tax-ollama-llm/SKILL.md` first (and `llm_integration_analysis.md` for module blueprints). Never call Ollama directly from `frontend/` browser code, never replace deterministic calculation engines, and never bundle Ollama or model blobs into `deployment_update.zip`.

## Language Policy

**Always respond in English.** Regardless of the language used in prompts or queries, all explanations, responses, and communications must be written in English.

