@echo off
setlocal enabledelayedexpansion
title Tax Summary - Control Panel

set "DEPLOY_DIR=%~dp0"
if "%DEPLOY_DIR:~-1%"=="\" set "DEPLOY_DIR=%DEPLOY_DIR:~0,-1%"

set "PS_EXE=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS_EXE%" set "PS_EXE=powershell"

set "CMD_EXE=%SystemRoot%\System32\cmd.exe"
if not exist "%CMD_EXE%" set "CMD_EXE=cmd.exe"

set "ACTION=%~1"
if /i "%ACTION%"=="run-backend"  goto :run_backend
if /i "%ACTION%"=="run-frontend" goto :run_frontend
if /i "%ACTION%"=="install"      goto :ps_install
if /i "%ACTION%"=="uninstall"    goto :ps_uninstall
if /i "%ACTION%"=="start"        goto :ps_start
if /i "%ACTION%"=="stop"         goto :ps_stop
if /i "%ACTION%"=="restart"      goto :ps_restart
if /i "%ACTION%"=="status"       goto :ps_status
if /i "%ACTION%"=="console"      goto :console_all
if /i "%ACTION%"=="backend"      goto :console_backend
if /i "%ACTION%"=="frontend"     goto :console_frontend
if /i "%ACTION%"=="logs"         goto :open_logs
if not "%ACTION%"=="" (
    echo [ERROR] Unknown command: "%ACTION%"
    echo Usage: TAX_SUMMARY.bat [status^|install^|start^|stop^|restart^|uninstall^|console^|backend^|frontend^|logs^|run-backend^|run-frontend]
    exit /b 1
)

:menu
cls
echo.
echo ========================================================
echo   Tax Summary Application - Control Panel
echo   Folder: %DEPLOY_DIR%
echo ========================================================
echo.
echo   [1] Status ^& Health Check (:5000 / :3000)
echo   [2] Install / Enable Background Auto-Start (Admin)
echo   [3] Restart Background Services (Admin)
echo   [4] Stop All Services
echo   [5] Uninstall Background Auto-Start (Admin)
echo   ------------------------------------------------------
echo   [6] Start Manually in Console Windows (Debug Both)
echo   [7] Start Backend Only (Console)
echo   [8] Start Frontend Only (Console)
echo   [9] Open Logs Folder
echo   [0] Exit
echo.
set "CHOICE="
set /p "CHOICE=Select an option [0-9]: "

if "%CHOICE%"=="1" ( call :ps_status_menu    & goto :menu )
if "%CHOICE%"=="2" ( call :ps_install_menu   & goto :menu )
if "%CHOICE%"=="3" ( call :ps_restart_menu   & goto :menu )
if "%CHOICE%"=="4" ( call :ps_stop_menu      & goto :menu )
if "%CHOICE%"=="5" ( call :ps_uninstall_menu & goto :menu )
if "%CHOICE%"=="6" ( call :console_all       & goto :menu )
if "%CHOICE%"=="7" ( call :console_backend   & goto :menu )
if "%CHOICE%"=="8" ( call :console_frontend  & goto :menu )
if "%CHOICE%"=="9" ( call :open_logs         & goto :menu )
if "%CHOICE%"=="0" exit /b 0
echo.
echo Invalid option. Please enter a number from 0 to 9.
timeout /t 2 /nobreak >nul
goto :menu

REM ========================================================
REM Headless Runners (invoked by Windows Task Scheduler)
REM ========================================================
:run_backend
set "LOG_DIR=%DEPLOY_DIR%\logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1
set "LOGFILE=%LOG_DIR%\backend.log"
set "PREVLOG=%LOG_DIR%\backend.prev.log"
if exist "%LOGFILE%" (
    for %%I in ("%LOGFILE%") do (
        if %%~zI GTR 20971520 move /Y "%LOGFILE%" "%PREVLOG%" >nul 2>&1
    )
)
echo. >> "%LOGFILE%"
echo [%date% %time%] Starting Tax Summary Backend API... >> "%LOGFILE%"
cd /d "%DEPLOY_DIR%\backend"
"%DEPLOY_DIR%\backend\TaxSummary.Api.exe" >> "%LOGFILE%" 2>&1
set "EXITCODE=%ERRORLEVEL%"
echo [%date% %time%] Backend API exited with code %EXITCODE%. >> "%LOGFILE%"
exit /b %EXITCODE%

:run_frontend
set "LOG_DIR=%DEPLOY_DIR%\logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1
set "LOGFILE=%LOG_DIR%\frontend.log"
set "PREVLOG=%LOG_DIR%\frontend.prev.log"
if exist "%LOGFILE%" (
    for %%I in ("%LOGFILE%") do (
        if %%~zI GTR 20971520 move /Y "%LOGFILE%" "%PREVLOG%" >nul 2>&1
    )
)
echo. >> "%LOGFILE%"
echo [%date% %time%] Starting Tax Summary Frontend (Next.js)... >> "%LOGFILE%"
set "PATH=%DEPLOY_DIR%\node;%PATH%"
set "HOSTNAME=0.0.0.0"
set "PORT=3000"
cd /d "%DEPLOY_DIR%\frontend"
"%DEPLOY_DIR%\node\node.exe" server.js >> "%LOGFILE%" 2>&1
set "EXITCODE=%ERRORLEVEL%"
echo [%date% %time%] Frontend exited with code %EXITCODE%. >> "%LOGFILE%"
exit /b %EXITCODE%

REM ========================================================
REM Task Scheduler Management (CLI - no pause)
REM ========================================================
:ps_status
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action status -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

:ps_install
call :require_admin || exit /b 1
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action install -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

:ps_uninstall
call :require_admin || exit /b 1
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action uninstall -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

:ps_start
call :require_admin || exit /b 1
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action start -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

:ps_stop
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action stop -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

:ps_restart
call :require_admin || exit /b 1
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action restart -DeployDir "%DEPLOY_DIR%\."
exit /b %ERRORLEVEL%

REM ========================================================
REM Menu Wrappers (pause after output)
REM ========================================================
:ps_status_menu
echo.
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action status -DeployDir "%DEPLOY_DIR%\."
echo.
pause
exit /b 0

:ps_install_menu
echo.
call :require_admin && "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action install -DeployDir "%DEPLOY_DIR%\."
echo.
pause
exit /b 0

:ps_restart_menu
echo.
call :require_admin && "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action restart -DeployDir "%DEPLOY_DIR%\."
echo.
pause
exit /b 0

:ps_stop_menu
echo.
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action stop -DeployDir "%DEPLOY_DIR%\."
echo.
pause
exit /b 0

:ps_uninstall_menu
echo.
call :require_admin && "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%DEPLOY_DIR%\manage-autostart.ps1" -Action uninstall -DeployDir "%DEPLOY_DIR%\."
echo.
pause
exit /b 0

REM ========================================================
REM Foreground Debug Launchers
REM ========================================================
:console_all
echo.
echo Starting Backend API (http://localhost:5000)...
start "Tax Summary Backend" "%CMD_EXE%" /k "cd /d ""%DEPLOY_DIR%\backend"" && ""%DEPLOY_DIR%\backend\TaxSummary.Api.exe"""
timeout /t 3 /nobreak >nul
echo Starting Frontend Web App (http://localhost:3000)...
start "Tax Summary Frontend" "%CMD_EXE%" /k "set ""PATH=%DEPLOY_DIR%\node;%PATH%"" && cd /d ""%DEPLOY_DIR%\frontend"" && ""%DEPLOY_DIR%\node\node.exe"" server.js"
echo Both console windows launched.
if not "%ACTION%"=="" exit /b 0
echo.
pause
exit /b 0

:console_backend
echo.
echo Starting Backend API (http://localhost:5000)...
start "Tax Summary Backend" "%CMD_EXE%" /k "cd /d ""%DEPLOY_DIR%\backend"" && ""%DEPLOY_DIR%\backend\TaxSummary.Api.exe"""
if not "%ACTION%"=="" exit /b 0
timeout /t 1 /nobreak >nul
exit /b 0

:console_frontend
echo.
echo Starting Frontend Web App (http://localhost:3000)...
start "Tax Summary Frontend" "%CMD_EXE%" /k "set ""PATH=%DEPLOY_DIR%\node;%PATH%"" && cd /d ""%DEPLOY_DIR%\frontend"" && ""%DEPLOY_DIR%\node\node.exe"" server.js"
if not "%ACTION%"=="" exit /b 0
timeout /t 1 /nobreak >nul
exit /b 0

:open_logs
set "LOG_DIR=%DEPLOY_DIR%\logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1
start "" "%LOG_DIR%"
if not "%ACTION%"=="" exit /b 0
exit /b 0

:require_admin
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] Administrator privileges are required for this action.
    echo         Right-click TAX_SUMMARY.bat and choose "Run as administrator".
    exit /b 1
)
exit /b 0
