---
name: tax-browser-verification
description: >-
  End-to-end browser automation, DevTools bridge setup, and live UI verification protocol using the Antigravity browser subagent and Chrome DevTools Protocol. Use whenever visually/functionally verifying frontend changes, auth flows, Persian RTL components, dropdowns, modals, popovers, or full-stack features.
---

# Browser Automation & Live UI Verification

## 1. Architecture & Why the Daemon Bridge Is Required
- `scripts/start-browser-daemon.ps1` kills orphan Chrome processes, launches Chrome (`--headless=new --remote-debugging-port=0` with `DevToolsProfile`), and continuously syncs `DevToolsActivePort` to `%LOCALAPPDATA%\Google\Chrome\User Data\DevToolsActivePort` for Antigravity's `browser` subagent / `chrome-devtools` MCP.
- Required because Chrome blocks remote debugging on the default `User Data` folder, and background `--no-startup-window` processes swallow `--remote-debugging-port`.

## 2. Verification Workflow
1. **Health Check**: `powershell -ExecutionPolicy Bypass -File .\scripts\manage-app.ps1 health` (Backend `:5000` and Frontend `:3000` must be `[HEALTHY]`).
2. **Start Daemon** (`IsDaemon: true`, `WaitMsBeforeAsync: 4000`):
   `powershell -ExecutionPolicy Bypass -File .\scripts\start-browser-daemon.ps1`
   Verify output shows `DevTools port successfully synchronized to: <port>`.
3. **Run Verification**:
   - New session: `invoke_subagent(TypeName="browser", Role="Browser Verifier", Prompt=...)`.
   - Resume idle subagent: `send_message` with its `conversationId`.
   - Fallback: if `DevToolsActivePort` is unavailable or `chrome-devtools` MCP is preferred, use `chrome-devtools` MCP directly.

## 3. Standard Credentials & UI Assertions
- **URL**: `http://localhost:3000/login` | **Admin**: `admin` / `Admin@123`
- **Prompts**: Give explicit numbered steps (routes, selectors/button texts, expected modals/flyouts, close checks).
- **Dynamic UI**: Check modal backdrops/close buttons, RTL collapsed sidebar flyouts (`dir="rtl"`), and Persian text/Jalali dates/currency (`ریال`) for mojibake.

## 4. Capturing Artifacts & Teardown
- Subagent screenshots (`.../.system_generated/steps/<stepId>/media_0.png`) and recordings (`.../recording.mp4`) can be copied into `C:\Users\Administrator\.gemini\antigravity\brain\<conversationId>\`.
- **Teardown**: Kill the daemon task via `manage_task(Action="kill")`, then run `.\scripts\start-browser-daemon.ps1 -Action stop`. Leave idle `browser` subagents alive (zero tokens).

## 5. Troubleshooting
- `ENOENT: DevToolsActivePort not found`: Start `start-browser-daemon.ps1` as daemon.
- `Could not connect to Chrome (timeout)`: Run `.\scripts\start-browser-daemon.ps1 -Action stop`, then restart daemon.
- `BLOCKED`: Run `.\scripts\manage-app.ps1 health` to confirm `:3000` is listening.
