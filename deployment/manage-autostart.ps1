param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("install", "uninstall", "start", "stop", "restart", "status")]
    [string]$Action,

    [string]$DeployDir = "",

    [switch]$NoPause
)

$ErrorActionPreference = "Stop"

# Resolve deployment directory safely (PowerShell 5.1 param default $PSScriptRoot can be empty)
if ([string]::IsNullOrWhiteSpace($DeployDir)) {
    if (-not [string]::IsNullOrWhiteSpace($PSScriptRoot)) {
        $DeployDir = $PSScriptRoot
    } elseif ($MyInvocation.MyCommand.Path) {
        $DeployDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    } else {
        $DeployDir = (Get-Location).Path
    }
}

# Normalize deployment directory path (trim quotes/spaces and trailing backslash)
$DeployDir = $DeployDir.Trim().Trim('"')
if ($DeployDir.EndsWith("\") -and $DeployDir.Length -gt 3) {
    $DeployDir = $DeployDir.TrimEnd('\')
}
$DeployDir = [System.IO.Path]::GetFullPath($DeployDir).TrimEnd('\')
$BackendTaskName  = "TaxSummary-Backend"
$FrontendTaskName = "TaxSummary-Frontend"
$UnifiedBat       = Join-Path $DeployDir "TAX_SUMMARY.bat"
$LogsDir          = Join-Path $DeployDir "logs"

function Test-IsAdmin {
    $identity  = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Require-Admin {
    if (-not (Test-IsAdmin)) {
        Write-Host "[ERROR] Administrator privileges are required for action '$Action'." -ForegroundColor Red
        Write-Host "        Right-click the .bat file and select 'Run as administrator'." -ForegroundColor Yellow
        exit 1
    }
}

function Get-TaskSafe {
    param([string]$Name)
    try {
        return Get-ScheduledTask -TaskName $Name -ErrorAction Stop
    } catch {
        return $null
    }
}

function Stop-DeploymentProcesses {
    $normalizedRoot = $DeployDir.ToLowerInvariant()
    $killed = 0

    try {
        $procs = Get-CimInstance Win32_Process -Filter "Name = 'TaxSummary.Api.exe' OR Name = 'node.exe'" -ErrorAction SilentlyContinue
        foreach ($p in $procs) {
            $exe = if ($p.ExecutablePath) { $p.ExecutablePath.ToLowerInvariant() } else { "" }
            $cmd = if ($p.CommandLine)    { $p.CommandLine.ToLowerInvariant() }    else { "" }

            $isOurs = $false
            if ($p.Name -ieq "TaxSummary.Api.exe") {
                # Match our deployment path, or fallback if ExecutablePath is empty/hidden
                if (-not $exe -or $exe.StartsWith($normalizedRoot)) {
                    $isOurs = $true
                }
            } elseif ($p.Name -ieq "node.exe") {
                if ($exe.StartsWith($normalizedRoot) -or $cmd.Contains($normalizedRoot)) {
                    $isOurs = $true
                }
            }

            if ($isOurs) {
                Write-Host "  Stopping $($p.Name) (PID $($p.ProcessId))..." -ForegroundColor Gray
                Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
                $killed++
            }
        }
    } catch {
        Write-Host "  [WARN] Process inspection failed: $($_.Exception.Message)" -ForegroundColor Yellow
    }

    if ($killed -gt 0) {
        Start-Sleep -Seconds 2
    }
}

function Stop-TasksAndProcesses {
    foreach ($taskName in @($FrontendTaskName, $BackendTaskName)) {
        $task = Get-TaskSafe -Name $taskName
        if ($task) {
            Write-Host "  Ending scheduled task '$taskName'..." -ForegroundColor Gray
            Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
        }
    }
    Start-Sleep -Seconds 1
    Stop-DeploymentProcesses
}

function Test-HttpEndpoint {
    param([string]$Url)
    try {
        $req = [System.Net.WebRequest]::Create($Url)
        $req.Timeout = 4000
        $req.Method = "GET"
        $resp = $req.GetResponse()
        $code = [int]$resp.StatusCode
        $resp.Close()
        return @{ Ok = ($code -ge 200 -and $code -lt 400); Code = $code; Error = $null }
    } catch [System.Net.WebException] {
        if ($_.Exception.Response) {
            $code = [int]$_.Exception.Response.StatusCode
            return @{ Ok = ($code -ge 200 -and $code -lt 500); Code = $code; Error = $null }
        }
        return @{ Ok = $false; Code = 0; Error = $_.Exception.Message }
    } catch {
        return @{ Ok = $false; Code = 0; Error = $_.Exception.Message }
    }
}

function Show-Status {
    Write-Host ""
    Write-Host "========================================================" -ForegroundColor Cyan
    Write-Host " Tax Summary Background Service Status" -ForegroundColor Cyan
    Write-Host " Deployment Dir: $DeployDir" -ForegroundColor Gray
    Write-Host "========================================================" -ForegroundColor Cyan

    foreach ($taskName in @($BackendTaskName, $FrontendTaskName)) {
        $task = Get-TaskSafe -Name $taskName
        if ($task) {
            $info = Get-ScheduledTaskInfo -TaskName $taskName -ErrorAction SilentlyContinue
            $stateColor = if ($task.State -eq "Running") { "Green" } else { "Yellow" }
            $lastRun = if ($info -and $info.LastRunTime -gt [datetime]"2000-01-01") { $info.LastRunTime.ToString("yyyy-MM-dd HH:mm:ss") } else { "Never" }
            Write-Host ("  Task {0,-22} : {1,-10} (Last run: {2})" -f $taskName, $task.State, $lastRun) -ForegroundColor $stateColor
        } else {
            Write-Host ("  Task {0,-22} : NOT INSTALLED" -f $taskName) -ForegroundColor DarkYellow
        }
    }

    Write-Host ""
    $normalizedRoot = $DeployDir.ToLowerInvariant()
    $runningProcs = Get-CimInstance Win32_Process -Filter "Name = 'TaxSummary.Api.exe' OR Name = 'node.exe'" -ErrorAction SilentlyContinue |
        Where-Object {
            $exe = if ($_.ExecutablePath) { $_.ExecutablePath.ToLowerInvariant() } else { "" }
            $cmd = if ($_.CommandLine)    { $_.CommandLine.ToLowerInvariant() }    else { "" }
            ($_.Name -ieq "TaxSummary.Api.exe" -and (-not $exe -or $exe.StartsWith($normalizedRoot))) -or
            ($_.Name -ieq "node.exe" -and ($exe.StartsWith($normalizedRoot) -or $cmd.Contains($normalizedRoot)))
        }
    if ($runningProcs) {
        foreach ($p in $runningProcs) {
            Write-Host ("  Process {0,-19} : PID {1}" -f $p.Name, $p.ProcessId) -ForegroundColor Green
        }
    } else {
        Write-Host "  Processes                   : None running from this deployment folder" -ForegroundColor Yellow
    }

    Write-Host ""
    $be = Test-HttpEndpoint -Url "http://localhost:5000/health"
    $fe = Test-HttpEndpoint -Url "http://localhost:3000"
    Write-Host ("  Backend  (:5000/health)     : {0}" -f ($(if ($be.Ok) { "OK (HTTP $($be.Code))" } else { "DOWN ($($be.Error))" }))) -ForegroundColor $(if ($be.Ok) { "Green" } else { "Red" })
    Write-Host ("  Frontend (:3000)            : {0}" -f ($(if ($fe.Ok) { "OK (HTTP $($fe.Code))" } else { "DOWN ($($fe.Error))" }))) -ForegroundColor $(if ($fe.Ok) { "Green" } else { "Red" })

    Write-Host ""
    foreach ($logName in @("backend.log", "frontend.log")) {
        $lp = Join-Path $LogsDir $logName
        if (Test-Path $lp) {
            $sizeKb = [Math]::Round((Get-Item $lp).Length / 1KB, 1)
            Write-Host ("  Log {0,-23} : {1} ({2} KB)" -f $logName, $lp, $sizeKb) -ForegroundColor Gray
        } else {
            Write-Host ("  Log {0,-23} : (not created yet)" -f $logName) -ForegroundColor DarkGray
        }
    }
    Write-Host "========================================================" -ForegroundColor Cyan
}

switch ($Action) {
    "install" {
        Require-Admin

        if (-not (Test-Path $UnifiedBat)) { throw "Missing $UnifiedBat" }
        if (-not (Test-Path $LogsDir))    { New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null }

        Write-Host "Installing background auto-start tasks for: $DeployDir" -ForegroundColor Cyan

        Write-Host "[1/4] Stopping any existing running instances..." -ForegroundColor Cyan
        Stop-TasksAndProcesses

        $principal = New-ScheduledTaskPrincipal -UserId "SYSTEM" -LogonType ServiceAccount -RunLevel Highest
        $settings  = New-ScheduledTaskSettingsSet `
            -AllowStartIfOnBatteries `
            -DontStopIfGoingOnBatteries `
            -StartWhenAvailable `
            -ExecutionTimeLimit ([TimeSpan]::Zero) `
            -RestartCount 5 `
            -RestartInterval (New-TimeSpan -Minutes 1) `
            -MultipleInstances IgnoreNew

        Write-Host "[2/4] Registering '$BackendTaskName' (AtStartup, SYSTEM, Unlimited, Auto-Restart)..." -ForegroundColor Cyan
        $cmdExe = "$env:SystemRoot\System32\cmd.exe"
        $backendAction  = New-ScheduledTaskAction -Execute $cmdExe -Argument "/c `"`"$UnifiedBat`" run-backend`"" -WorkingDirectory $DeployDir
        $backendTrigger = New-ScheduledTaskTrigger -AtStartup
        Register-ScheduledTask `
            -TaskName $BackendTaskName `
            -Description "Runs Tax Summary ASP.NET Core 8 Backend API (:5000) in background at startup." `
            -Action $backendAction `
            -Trigger $backendTrigger `
            -Principal $principal `
            -Settings $settings `
            -Force | Out-Null

        Write-Host "[3/4] Registering '$FrontendTaskName' (AtStartup + 10s delay, SYSTEM, Unlimited, Auto-Restart)..." -ForegroundColor Cyan
        $frontendAction  = New-ScheduledTaskAction -Execute $cmdExe -Argument "/c `"`"$UnifiedBat`" run-frontend`"" -WorkingDirectory $DeployDir
        $frontendTrigger = New-ScheduledTaskTrigger -AtStartup
        $frontendTrigger.Delay = "PT10S"
        Register-ScheduledTask `
            -TaskName $FrontendTaskName `
            -Description "Runs Tax Summary Next.js 14 Standalone Frontend (:3000) in background at startup." `
            -Action $frontendAction `
            -Trigger $frontendTrigger `
            -Principal $principal `
            -Settings $settings `
            -Force | Out-Null

        Write-Host "[4/4] Starting background tasks now..." -ForegroundColor Cyan
        Start-ScheduledTask -TaskName $BackendTaskName
        Start-Sleep -Seconds 3
        Start-ScheduledTask -TaskName $FrontendTaskName
        Start-Sleep -Seconds 4

        Show-Status
        Write-Host ""
        Write-Host "SUCCESS: App will now run in the background and start automatically on reboot." -ForegroundColor Green
    }

    "uninstall" {
        Require-Admin
        Write-Host "Uninstalling Tax Summary background auto-start tasks..." -ForegroundColor Cyan
        Stop-TasksAndProcesses
        foreach ($taskName in @($FrontendTaskName, $BackendTaskName)) {
            if (Get-TaskSafe -Name $taskName) {
                Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
                Write-Host "  Removed task '$taskName'." -ForegroundColor Green
            } else {
                Write-Host "  Task '$taskName' was not installed." -ForegroundColor Gray
            }
        }
        Write-Host "Done. Application files and database were NOT modified." -ForegroundColor Green
    }

    "stop" {
        if ((Get-TaskSafe -Name $BackendTaskName) -or (Get-TaskSafe -Name $FrontendTaskName)) {
            Require-Admin
        }
        Write-Host "Stopping Tax Summary background services..." -ForegroundColor Cyan
        Stop-TasksAndProcesses
        Write-Host "Done." -ForegroundColor Green
    }

    "start" {
        Require-Admin
        $bt = Get-TaskSafe -Name $BackendTaskName
        $ft = Get-TaskSafe -Name $FrontendTaskName
        if (-not $bt -or -not $ft) {
            Write-Host "[WARN] Scheduled tasks are not installed. Run INSTALL_AUTOSTART.bat first." -ForegroundColor Yellow
            exit 2
        }
        Write-Host "Starting Tax Summary background tasks..." -ForegroundColor Cyan
        Start-ScheduledTask -TaskName $BackendTaskName
        Start-Sleep -Seconds 3
        Start-ScheduledTask -TaskName $FrontendTaskName
        Start-Sleep -Seconds 4
        Show-Status
    }

    "restart" {
        Require-Admin
        Write-Host "Restarting Tax Summary background services..." -ForegroundColor Cyan
        Stop-TasksAndProcesses
        Start-Sleep -Seconds 1
        Start-ScheduledTask -TaskName $BackendTaskName
        Start-Sleep -Seconds 3
        Start-ScheduledTask -TaskName $FrontendTaskName
        Start-Sleep -Seconds 4
        Show-Status
    }

    "status" {
        Show-Status
    }
}
