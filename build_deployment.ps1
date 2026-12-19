<#
.SYNOPSIS
    Builds offline deployment packages for Windows x64.
.DESCRIPTION
    Supports two modes:
    1. Full (default):
       Publishes a complete, self-contained offline deployment (~284 MB) including
       .NET 8 runtime, portable Node.js runtime, standalone Next.js frontend, database,
       and launcher scripts. Required for first-time server setup.
    2. UpdateOnly (-UpdateOnly):
       Publishes an ultra-lightweight update package (~9 MB uncompressed, ~3 MB zipped)
       containing ONLY modified application binaries (TaxSummary DLLs/exe/Resources)
       and Next.js standalone build. Excludes Node.js, system runtimes, database, and
       photo uploads so existing production data is never overwritten.
.PARAMETER OutputDir
    Destination directory. Defaults to 'deployment' for Full, and 'deployment_update' for UpdateOnly.
.PARAMETER UpdateOnly
    Builds only application code changes for existing deployments.
.PARAMETER IncludeNodeModules
    In UpdateOnly mode, also bundles frontend node_modules (adds ~17 MB).
.PARAMETER Zip
    Creates a compressed .zip file of the output package. Always enabled by default for UpdateOnly.
#>

param(
    [string]$OutputDir = "",
    [switch]$UpdateOnly,
    [switch]$IncludeNodeModules,
    [switch]$Zip,
    [switch]$Quiet
)

$dotnetVerbosity = if ($Quiet) { "q" } else { "minimal" }

$ErrorActionPreference = "Stop"

# Resolve default output directory
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    if ($UpdateOnly) {
        $OutputDir = Join-Path $PSScriptRoot "deployment_update"
    } else {
        $OutputDir = Join-Path $PSScriptRoot "deployment"
    }
}

$backendOut = Join-Path $OutputDir "backend"
$frontendOut = Join-Path $OutputDir "frontend"
$nodeOut = Join-Path $OutputDir "node"

Write-Host "========================================================" -ForegroundColor Green
if ($UpdateOnly) {
    Write-Host " Building Lightweight Tax Summary Update Package" -ForegroundColor Green
    Write-Host " Mode: UPDATE ONLY (App code changes only)" -ForegroundColor Cyan
} else {
    Write-Host " Building Fresh Full Tax Summary Deployment Package" -ForegroundColor Green
    Write-Host " Mode: FULL (Self-contained, includes runtimes)" -ForegroundColor Cyan
}
Write-Host " Target Output: $OutputDir" -ForegroundColor Yellow
Write-Host "========================================================" -ForegroundColor Green

# 1. Stop any background Tax Summary API or dev frontend processes that could lock files
Write-Host "`n[1/5] Ensuring no running processes lock binaries..." -ForegroundColor Cyan
Stop-Process -Name TaxSummary.Api -Force -ErrorAction SilentlyContinue
$taxFrontend = Get-NetTCPConnection -LocalPort 3000 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($taxFrontend) {
    Stop-Process -Id $taxFrontend.OwningProcess -Force -ErrorAction SilentlyContinue
}

# ==============================================================================
# MODE A: LIGHTWEIGHT UPDATE ONLY
# ==============================================================================
if ($UpdateOnly) {
    # 2. Prepare clean update directory
    Write-Host "`n[2/5] Preparing clean update directory structure..." -ForegroundColor Cyan
    if (Test-Path $OutputDir) {
        Remove-Item -Recurse -Force $OutputDir -ErrorAction SilentlyContinue
    }
    New-Item -ItemType Directory -Path $backendOut -Force | Out-Null
    New-Item -ItemType Directory -Path $frontendOut -Force | Out-Null

    # 3. Publish and assemble Backend application update binaries
    Write-Host "`n[3/5] Publishing and assembling Backend application update binaries..." -ForegroundColor Cyan
    $backendProject = Join-Path $PSScriptRoot "Backend\TaxSummary.Api\TaxSummary.Api.csproj"
    $tempBackendPublish = Join-Path $env:TEMP ("taxsummary_backend_pub_" + [System.Guid]::NewGuid().ToString("N"))
    try {
        dotnet publish $backendProject `
            -c Release `
            -r win-x64 `
            --self-contained true `
            -p:PublishSingleFile=false `
            --nologo -v $dotnetVerbosity `
            -o $tempBackendPublish
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

        $deployBackend = Join-Path $PSScriptRoot "deployment\backend"
        $appFiles = Get-ChildItem -Path "$tempBackendPublish\*" -Include "TaxSummary*.dll", "TaxSummary*.exe", "TaxSummary*.deps.json", "TaxSummary*.runtimeconfig.json", "Microsoft.AspNetCore.Authentication.JwtBearer.dll", "Microsoft.IdentityModel*.dll", "UglyToad.PdfPig*.dll", "appsettings*.json" -File
        foreach ($f in $appFiles) {
            Copy-Item $f.FullName -Destination $backendOut -Force
            if (Test-Path $deployBackend) {
                Copy-Item $f.FullName -Destination $deployBackend -Force
            }
        }

        # Copy Resources folder (position mappings Excel, etc.)
        $resSrc = Join-Path $PSScriptRoot "Backend\TaxSummary.Infrastructure\Resources"
        if (Test-Path $resSrc) {
            $destResources = Join-Path $backendOut "Resources"
            New-Item -ItemType Directory -Path $destResources -Force | Out-Null
            Copy-Item "$resSrc\*" -Destination $destResources -Recurse -Force
            if (Test-Path $deployBackend) {
                Copy-Item "$resSrc\*" -Destination (Join-Path $deployBackend "Resources") -Recurse -Force
            }
        }
    } finally {
        Remove-Item -Recurse -Force $tempBackendPublish -ErrorAction SilentlyContinue
    }

    # 4. Build and Assemble Frontend application files
    Write-Host "`n[4/5] Building Next.js Frontend in Standalone Mode..." -ForegroundColor Cyan
    $frontendDir = Join-Path $PSScriptRoot "frontend"
    Push-Location $frontendDir
    try {
        $env:NODE_OPTIONS = "--max-old-space-size=4096"
        if ($Quiet) {
            $buildLog = & npm run build 2>&1
            if ($LASTEXITCODE -ne 0) {
                $buildLog | Write-Host
                throw "npm run build failed with exit code $LASTEXITCODE"
            }
        } else {
            npm run build
            if ($LASTEXITCODE -ne 0) { throw "npm run build failed with exit code $LASTEXITCODE" }
        }
    } finally {
        Pop-Location
    }

    $standaloneDir = Join-Path $frontendDir ".next\standalone"
    if (-not (Test-Path $standaloneDir)) {
        throw "Standalone build directory was not found at $standaloneDir. Ensure output: 'standalone' is enabled in next.config.js."
    }

    $deployFrontend = Join-Path $PSScriptRoot "deployment\frontend"

    # Helper scriptblock to assemble standalone frontend
    $copyStandalone = {
        param([string]$targetDir, [bool]$includeNM)
        if (-not (Test-Path $targetDir)) {
            New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
        }
        Copy-Item (Join-Path $standaloneDir "server.js") -Destination $targetDir -Force
        if (Test-Path (Join-Path $standaloneDir "package.json")) {
            Copy-Item (Join-Path $standaloneDir "package.json") -Destination $targetDir -Force
        }
        $standaloneNext = Join-Path $standaloneDir ".next"
        $destNext = Join-Path $targetDir ".next"
        if (Test-Path $destNext) {
            Remove-Item -Recurse -Force $destNext -ErrorAction SilentlyContinue
        }
        New-Item -ItemType Directory -Path $destNext -Force | Out-Null
        Copy-Item "$standaloneNext\*" -Destination $destNext -Recurse -Force

        $staticSource = Join-Path $frontendDir ".next\static"
        $staticDest = Join-Path $destNext "static"
        New-Item -ItemType Directory -Path $staticDest -Force | Out-Null
        Copy-Item "$staticSource\*" -Destination $staticDest -Recurse -Force

        $publicSource = Join-Path $frontendDir "public"
        $publicDest = Join-Path $targetDir "public"
        New-Item -ItemType Directory -Path $publicDest -Force | Out-Null
        Copy-Item "$publicSource\*" -Destination $publicDest -Recurse -Force

        if ($includeNM) {
            $nmSource = Join-Path $standaloneDir "node_modules"
            if (Test-Path $nmSource) {
                Copy-Item $nmSource -Destination (Join-Path $targetDir "node_modules") -Recurse -Force
            }
        }

        Remove-Item -Recurse -Force (Join-Path $destNext "cache") -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force (Join-Path $destNext "standalone") -ErrorAction SilentlyContinue
    }

    # Update deployment_update\frontend
    & $copyStandalone $frontendOut $IncludeNodeModules
    # Also update deployment\frontend so both are current
    if (Test-Path $deployFrontend) {
        & $copyStandalone $deployFrontend $true
    }

    # Copy unified launcher & autostart helper into update package
    $distFiles = @(
        "TAX_SUMMARY.bat",
        "manage-autostart.ps1"
    )
    foreach ($b in $distFiles) {
        $src = Join-Path $PSScriptRoot "deployment\$b"
        if (Test-Path $src) {
            Copy-Item $src -Destination (Join-Path $OutputDir $b) -Force
        }
    }

    # 5. Create APPLY_UPDATE.bat helper in update folder
    Write-Host "`n[5/5] Generating update installer script..." -ForegroundColor Cyan
    $applyBatContent = @"
@echo off
setlocal enabledelayedexpansion
title Tax Summary - Apply Update

echo ========================================================
echo   Tax Summary Application Update Installer
echo ========================================================
echo.

REM 1. Determine target deployment folder
set "TARGET="

if exist "%~dp0..\node\node.exe" (
    set "TARGET=%~dp0.."
) else if exist "%~dp0..\deployment\backend" (
    set "TARGET=%~dp0..\deployment"
) else if exist "%~dp0..\backend" (
    set "TARGET=%~dp0.."
) else if exist "%~dp0backend" (
    set "TARGET=%~dp0"
) else (
    echo [NOTICE] Target deployment directory not automatically detected.
    echo Please enter the path to your deployment folder below
    echo (for example: C:\Users\alkav\Desktop\deployment\deployment)
    set /p "TARGET=Deployment path: "
)

REM Remove surrounding quotes if user entered them
set TARGET=!TARGET:"=!
REM Remove trailing backslash if present
if "!TARGET:~-1!"=="\" set "TARGET=!TARGET:~0,-1!"

if not exist "!TARGET!\backend" (
    echo [ERROR] Target directory "!TARGET!" does not contain a backend folder.
    echo Please verify the path.
    pause
    exit /b 1
)

echo.
echo Target deployment folder: "!TARGET!"
echo.

REM 2. Stop running services (scheduled tasks + scoped processes)
echo [1/4] Stopping running services...
set "PS_EXE=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS_EXE%" set "PS_EXE=powershell"
set "SCHTASKS_EXE=%SystemRoot%\System32\schtasks.exe"
if not exist "%SCHTASKS_EXE%" set "SCHTASKS_EXE=schtasks"

set "AUTOSTART_INSTALLED=0"
"%SCHTASKS_EXE%" /Query /TN "TaxSummary-Backend" >nul 2>&1
if %errorlevel% equ 0 (
    set "AUTOSTART_INSTALLED=1"
)
if exist "%~dp0manage-autostart.ps1" (
    "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0manage-autostart.ps1" -Action stop -DeployDir "!TARGET!"
) else if exist "!TARGET!\manage-autostart.ps1" (
    "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "!TARGET!\manage-autostart.ps1" -Action stop -DeployDir "!TARGET!"
) else (
    taskkill /F /IM TaxSummary.Api.exe >nul 2>&1
    taskkill /F /IM node.exe >nul 2>&1
)
timeout /t 2 /nobreak >nul

REM Normalize source path
set "SOURCE=%~dp0"
if "!SOURCE:~-1!"=="\" set "SOURCE=!SOURCE:~0,-1!"

if /i "!SOURCE!"=="!TARGET!" (
    echo Update files are already located directly inside the deployment folder.
    echo No file copying required.
    goto :restart
)

echo [2/4] Copying updated files to "!TARGET!"...

REM Copy Backend binaries
echo - Updating Backend binaries...
robocopy "!SOURCE!\backend" "!TARGET!\backend" /E /R:1 /W:1 /NFL /NDL /NJH /NJS >nul
if errorlevel 8 (
    echo   Fallback copying backend using xcopy...
    xcopy /Y /E /H /I "!SOURCE!\backend\*" "!TARGET!\backend\" >nul
)

REM Copy Frontend application files (including .next and BUILD_ID)
echo - Updating Frontend files (including .next and BUILD_ID)...
robocopy "!SOURCE!\frontend" "!TARGET!\frontend" /E /R:1 /W:1 /NFL /NDL /NJH /NJS >nul
if errorlevel 8 (
    echo   Fallback copying frontend using xcopy...
    xcopy /Y /E /H /I "!SOURCE!\frontend\*" "!TARGET!\frontend\" >nul
)

REM Verify BUILD_ID was copied successfully
if exist "!TARGET!\frontend\.next\BUILD_ID" (
    echo   [OK] Frontend .next\BUILD_ID verified.
) else (
    echo   [WARNING] .next\BUILD_ID not detected. Copying directly...
    xcopy /Y /E /H /I "!SOURCE!\frontend\.next\*" "!TARGET!\frontend\.next\" >nul
)

REM Copy unified launcher and background autostart helper
echo - Updating TAX_SUMMARY.bat and manage-autostart.ps1...
if exist "!SOURCE!\TAX_SUMMARY.bat" copy /Y "!SOURCE!\TAX_SUMMARY.bat" "!TARGET!\" >nul
if exist "!SOURCE!\manage-autostart.ps1" copy /Y "!SOURCE!\manage-autostart.ps1" "!TARGET!\" >nul

:restart
echo.
echo [3/4] Restarting services...
if "!AUTOSTART_INSTALLED!"=="1" (
    echo   Migrating/updating scheduled tasks to TAX_SUMMARY.bat and starting...
    if exist "!TARGET!\manage-autostart.ps1" (
        "%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "!TARGET!\manage-autostart.ps1" -Action install -DeployDir "!TARGET!"
    ) else (
        "%SCHTASKS_EXE%" /Run /TN "TaxSummary-Backend" >nul 2>&1
        timeout /t 3 /nobreak >nul
        "%SCHTASKS_EXE%" /Run /TN "TaxSummary-Frontend" >nul 2>&1
    )
    REM Clean up legacy .bat files after tasks are migrated to TAX_SUMMARY.bat
    for %%F in (START_ALL.bat START_BACKEND.bat START_FRONTEND.bat RUN_BACKEND_BG.bat RUN_FRONTEND_BG.bat INSTALL_AUTOSTART.bat UNINSTALL_AUTOSTART.bat STOP_ALL.bat STATUS.bat) do (
        if exist "!TARGET!\%%F" del /F /Q "!TARGET!\%%F" >nul 2>&1
    )
) else (
    REM Clean up legacy .bat files (replaced by TAX_SUMMARY.bat)
    for %%F in (START_ALL.bat START_BACKEND.bat START_FRONTEND.bat RUN_BACKEND_BG.bat RUN_FRONTEND_BG.bat INSTALL_AUTOSTART.bat UNINSTALL_AUTOSTART.bat STOP_ALL.bat STATUS.bat) do (
        if exist "!TARGET!\%%F" del /F /Q "!TARGET!\%%F" >nul 2>&1
    )
    echo   Background auto-start is not installed yet.
    echo   Open "!TARGET!\TAX_SUMMARY.bat" to manage the app:
    echo     - Option [2] (Run as administrator): Enable automatic background start on boot
    echo     - Option [6]: Start manually in console windows
)

echo.
echo [4/4] Update applied successfully!
echo ========================================================
echo NOTE: On client browsers, press Ctrl + F5 (or Ctrl + Shift + R)
echo to force reload the newest scripts and clear old cache.
echo ========================================================
echo.
pause
"@
    Set-Content -Path (Join-Path $OutputDir "APPLY_UPDATE.bat") -Value $applyBatContent -Encoding ASCII

    # Create zip archive (always for UpdateOnly or when -Zip requested)
    $zipPath = "$OutputDir.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Write-Host "Creating compressed archive ($zipPath)..." -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($OutputDir, $zipPath)

    $rawSize = (Get-ChildItem -Path $OutputDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
    $zipSize = (Get-Item $zipPath).Length

    Write-Host "`n========================================================" -ForegroundColor Green
    Write-Host " SUCCESS: Update Package Created!" -ForegroundColor Green
    Write-Host " Uncompressed Size : $([Math]::Round($rawSize / 1MB, 2)) MB" -ForegroundColor Yellow
    Write-Host " Compressed ZIP    : $([Math]::Round($zipSize / 1MB, 2)) MB -> $zipPath" -ForegroundColor Yellow
    Write-Host " How to deploy to production:" -ForegroundColor White
    Write-Host "   1. Copy '$zipPath' to your production server."
    Write-Host "   2. Extract it next to your existing 'deployment' folder."
    Write-Host "   3. Run 'APPLY_UPDATE.bat' inside the extracted update folder."
    Write-Host "   4. Start services using 'START_ALL.bat' in the deployment folder."
    Write-Host "========================================================" -ForegroundColor Green
    return
}

# ==============================================================================
# MODE B: FULL DEPLOYMENT PACKAGE
# ==============================================================================

# 2. Create Target Directory & Clean Old Artifacts
Write-Host "`n[2/6] Preparing output directory structure..." -ForegroundColor Cyan
if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
}

# Clean backend output directory while preserving database
$sourceDb = Join-Path $PSScriptRoot "Backend\TaxSummary.Api\taxsummary.db"
$existingDb = Join-Path $backendOut "taxsummary.db"
$tempDbBackup = $null
if (Test-Path $existingDb) {
    $tempDbBackup = Join-Path $env:TEMP ("taxsummary_db_bak_" + [System.Guid]::NewGuid().ToString("N") + ".db")
    Copy-Item $existingDb $tempDbBackup -Force
}

if (Test-Path $backendOut) {
    Write-Host "Cleaning previous backend build directory..." -ForegroundColor Gray
    Remove-Item -Recurse -Force $backendOut -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Path $backendOut -Force | Out-Null

# 3. Publish .NET 8 Backend (Self-Contained Windows x64)
Write-Host "`n[3/6] Publishing .NET 8 Backend (Win-x64 Self-Contained)..." -ForegroundColor Cyan
$backendProject = Join-Path $PSScriptRoot "Backend\TaxSummary.Api\TaxSummary.Api.csproj"
dotnet publish $backendProject `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    --nologo -v $dotnetVerbosity `
    -o $backendOut
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

# Ensure appsettings.json has production LAN configuration (http://0.0.0.0:5000)
$appsettingsPath = Join-Path $backendOut "appsettings.json"
if (Test-Path $appsettingsPath) {
    $json = Get-Content $appsettingsPath -Raw | ConvertFrom-Json
    $json.Urls = "http://0.0.0.0:5000"
    $json | ConvertTo-Json -Depth 10 | Set-Content $appsettingsPath -Encoding UTF8
}

# Restore/copy SQLite database
$targetDb = Join-Path $backendOut "taxsummary.db"
if ($tempDbBackup -and (Test-Path $tempDbBackup)) {
    Write-Host "Restoring preserved database file..." -ForegroundColor Gray
    Copy-Item $tempDbBackup $targetDb -Force
    Remove-Item $tempDbBackup -Force -ErrorAction SilentlyContinue
} elseif (Test-Path $sourceDb) {
    Write-Host "Copying database file from Backend..." -ForegroundColor Gray
    Copy-Item $sourceDb $targetDb -Force
}

# Copy PositionMappings and Resources if not already present
$resSrc = Join-Path $PSScriptRoot "Backend\TaxSummary.Infrastructure\Resources"
if (Test-Path $resSrc) {
    $destRes = Join-Path $backendOut "Resources"
    New-Item -ItemType Directory -Path $destRes -Force | Out-Null
    Copy-Item "$resSrc\*" -Destination $destRes -Recurse -Force
}

# Copy employee photos into backend wwwroot
$uploadsSrc = Join-Path $PSScriptRoot "Backend\TaxSummary.Api\wwwroot\uploads"
if (Test-Path $uploadsSrc) {
    $uploadsDst = Join-Path $backendOut "wwwroot\uploads"
    New-Item -ItemType Directory -Path $uploadsDst -Force | Out-Null
    Copy-Item "$uploadsSrc\*" -Destination $uploadsDst -Recurse -Force
}

# Clean any archive files that may have been in wwwroot
Get-ChildItem -Path (Join-Path $backendOut "wwwroot") -Include *.rar, *.zip -Recurse -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

# 4. Build Next.js Frontend (Standalone)
Write-Host "`n[4/6] Building Next.js Frontend in Standalone Mode..." -ForegroundColor Cyan
$frontendDir = Join-Path $PSScriptRoot "frontend"
Push-Location $frontendDir
try {
    Remove-Item -Recurse -Force (Join-Path $frontendDir ".next") -ErrorAction SilentlyContinue
    $env:NODE_OPTIONS = "--max-old-space-size=4096"
    if ($Quiet) {
        $buildLog = & npm run build 2>&1
        if ($LASTEXITCODE -ne 0) {
            $buildLog | Write-Host
            throw "npm run build failed with exit code $LASTEXITCODE"
        }
    } else {
        npm run build
        if ($LASTEXITCODE -ne 0) { throw "npm run build failed with exit code $LASTEXITCODE" }
    }
} finally {
    Pop-Location
}

# 5. Assemble Standalone Frontend
Write-Host "`n[5/6] Assembling standalone frontend package..." -ForegroundColor Cyan
$standaloneDir = Join-Path $frontendDir ".next\standalone"

if (-not (Test-Path $standaloneDir)) {
    throw "Standalone build directory was not found at $standaloneDir. Ensure output: 'standalone' is enabled in next.config.js."
}

# Clean old frontend destination files
if (Test-Path $frontendOut) {
    Remove-Item -Recurse -Force $frontendOut -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Path $frontendOut -Force | Out-Null

# Copy server.js & package.json
Copy-Item (Join-Path $standaloneDir "server.js") -Destination $frontendOut -Force
if (Test-Path (Join-Path $standaloneDir "package.json")) {
    Copy-Item (Join-Path $standaloneDir "package.json") -Destination $frontendOut -Force
}

# Copy compiled server files (.next)
$standaloneNext = Join-Path $standaloneDir ".next"
$destNext = Join-Path $frontendOut ".next"
New-Item -ItemType Directory -Path $destNext -Force | Out-Null
Copy-Item "$standaloneNext\*" -Destination $destNext -Recurse -Force

# Copy static assets into .next/static
$staticSource = Join-Path $frontendDir ".next\static"
$staticDest = Join-Path $destNext "static"
New-Item -ItemType Directory -Path $staticDest -Force | Out-Null
Copy-Item "$staticSource\*" -Destination $staticDest -Recurse -Force

# Copy public assets
$publicSource = Join-Path $frontendDir "public"
$publicDest = Join-Path $frontendOut "public"
New-Item -ItemType Directory -Path $publicDest -Force | Out-Null
Copy-Item "$publicSource\*" -Destination $publicDest -Recurse -Force

# Copy standalone node_modules
$nmSource = Join-Path $standaloneDir "node_modules"
if (Test-Path $nmSource) {
    Copy-Item $nmSource -Destination (Join-Path $frontendOut "node_modules") -Recurse -Force
}

# Remove compiler cache and nested standalone to keep package compact
Remove-Item -Recurse -Force (Join-Path $destNext "cache") -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force (Join-Path $destNext "standalone") -ErrorAction SilentlyContinue


# 6. Copy Portable Node runtime and starter scripts
Write-Host "`n[6/6] Copying portable Node runtime and launcher scripts..." -ForegroundColor Cyan
$existingNode = Join-Path $PSScriptRoot "deployment\node"
if ((Test-Path $existingNode) -and ($OutputDir -ne (Join-Path $PSScriptRoot "deployment"))) {
    Copy-Item $existingNode -Destination $nodeOut -Recurse -Force
}

# Copy unified launcher, autostart helper & docs if building to a new target
$distFiles = @(
    "TAX_SUMMARY.bat",
    "manage-autostart.ps1",
    "install_guide.md"
)
foreach ($b in $distFiles) {
    $src = Join-Path $PSScriptRoot "deployment\$b"
    $dst = Join-Path $OutputDir $b
    if ((Test-Path $src) -and ($src -ne $dst)) {
        Copy-Item $src -Destination $dst -Force
    }
}

if ($Zip) {
    $zipPath = "$OutputDir.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Write-Host "`nCreating full compressed archive ($zipPath)..." -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($OutputDir, $zipPath)
}

$rawSize = (Get-ChildItem -Path $OutputDir -Recurse -File | Measure-Object -Property Length -Sum).Sum

Write-Host "`n========================================================" -ForegroundColor Green
Write-Host " SUCCESS: Fresh Full Deployment Package Created!" -ForegroundColor Green
Write-Host " Uncompressed Size : $([Math]::Round($rawSize / 1MB, 2)) MB" -ForegroundColor Yellow
Write-Host " Location          : $OutputDir" -ForegroundColor Yellow
Write-Host " Instructions:" -ForegroundColor White
Write-Host "   1. Copy the '$OutputDir' folder to your production server."
Write-Host "   2. Double-click 'START_ALL.bat' to run both Backend (:5000) and Frontend (:3000)."
Write-Host "========================================================" -ForegroundColor Green
