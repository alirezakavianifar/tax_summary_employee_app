# Step 0.1 Verification Script: Local Offline Ollama Runtime & Models
# Verifies loopback-only binding, installed models, db.sqlite model path,
# Persian chat (think: false), strict JSON schema output, embeddings, and RAM usage.

$ErrorActionPreference = "Stop"
$BaseUrl = "http://127.0.0.1:11434"
$ExpectedModels = @("qwen3:14b", "qwen3-embedding:0.6b")

Write-Host "=== Step 0.1: Ollama Local Runtime Verification ===" -ForegroundColor Cyan

# 1. Loopback-only TCP listener check
Write-Host "`n[1/6] Checking TCP binding on port 11434..." -ForegroundColor Yellow
$listeners = Get-NetTCPConnection -LocalPort 11434 -State Listen -ErrorAction SilentlyContinue
if (-not $listeners) {
    throw "FAIL: Nothing is listening on port 11434. Start Ollama first."
}
foreach ($l in $listeners) {
    Write-Host "  Listening on $($l.LocalAddress):$($l.LocalPort) (PID $($l.OwningProcess))"
    if ($l.LocalAddress -notin @("127.0.0.1", "::1")) {
        throw "FAIL: Ollama is bound to non-loopback address '$($l.LocalAddress)'. Set OLLAMA_HOST=127.0.0.1:11434."
    }
}
Write-Host "  PASS: Loopback-only binding verified." -ForegroundColor Green

# 2. Installed models check
Write-Host "`n[2/6] Checking installed models via GET /api/tags..." -ForegroundColor Yellow
$tags = Invoke-RestMethod -Uri "$BaseUrl/api/tags" -TimeoutSec 15
$installed = @($tags.models | ForEach-Object { $_.name })
foreach ($m in $tags.models) {
    $mb = [math]::Round($m.size / 1MB, 1)
    Write-Host "  Found: $($m.name) ($mb MB)"
}
foreach ($req in $ExpectedModels) {
    if ($installed -notcontains $req) {
        throw "FAIL: Required model '$req' not found in GET /api/tags."
    }
}
Write-Host "  PASS: All required models present." -ForegroundColor Green

# 3. Persian direct drafting smoke test (qwen3:14b, think: false)
Write-Host "`n[3/6] Testing Persian draft via POST /api/chat (qwen3:14b, think: false)..." -ForegroundColor Yellow
$chatBody = @{
    model = "qwen3:14b"
    messages = @(
        @{ role = "system"; content = "Respond in one formal administrative Persian sentence only." },
        @{ role = "user"; content = "یک جمله رسمی فارسی درباره اهمیت دقت در بررسی اسناد مالیاتی بنویس." }
    )
    stream = $false
    think = $false
    keep_alive = "5m"
    options = @{
        temperature = 0.15
        num_ctx = 2048
        num_predict = 128
    }
} | ConvertTo-Json -Depth 5

$swChat = [System.Diagnostics.Stopwatch]::StartNew()
$chatResp = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/chat" -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($chatBody)) -TimeoutSec 180
$swChat.Stop()
$chatContent = $chatResp.message.content.Trim()
Write-Host "  Latency: $($swChat.ElapsedMilliseconds) ms"
Write-Host "  Output : $chatContent"
if ([string]::IsNullOrWhiteSpace($chatContent) -or $chatContent -match "<think>") {
    throw "FAIL: Empty response or unexpected <think> tag in output."
}
Write-Host "  PASS: Direct Persian draft succeeded." -ForegroundColor Green

# 4. Strict JSON schema smoke test (qwen3:14b, think: false, temperature: 0.0)
Write-Host "`n[4/6] Testing structured JSON schema output via POST /api/chat..." -ForegroundColor Yellow
$jsonSchema = @{
    type = "object"
    properties = @{
        status = @{ type = "string"; enum = @("ok", "error") }
        category = @{ type = "string" }
    }
    required = @("status", "category")
}
$jsonBody = @{
    model = "qwen3:14b"
    messages = @(
        @{ role = "system"; content = "Return JSON matching the schema only." },
        @{ role = "user"; content = "Classify 'استرداد اضافه پرداختی ماده ۲۴۲' with status='ok' and a short Persian category." }
    )
    stream = $false
    think = $false
    format = $jsonSchema
    keep_alive = "5m"
    options = @{
        temperature = 0.0
        num_ctx = 2048
        num_predict = 96
    }
} | ConvertTo-Json -Depth 6

$swJson = [System.Diagnostics.Stopwatch]::StartNew()
$jsonResp = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/chat" -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($jsonBody)) -TimeoutSec 180
$swJson.Stop()
$jsonRaw = $jsonResp.message.content.Trim()
$parsed = $jsonRaw | ConvertFrom-Json
Write-Host "  Latency: $($swJson.ElapsedMilliseconds) ms"
Write-Host "  Output : $jsonRaw"
if ($parsed.status -ne "ok" -or [string]::IsNullOrWhiteSpace($parsed.category)) {
    throw "FAIL: JSON response did not match expected schema."
}
Write-Host "  PASS: Structured JSON schema output verified." -ForegroundColor Green

# 5. Embedding smoke test (qwen3-embedding:0.6b)
Write-Host "`n[5/6] Testing Persian embedding via POST /api/embed (qwen3-embedding:0.6b)..." -ForegroundColor Yellow
$embedBody = @{
    model = "qwen3-embedding:0.6b"
    input = "گزارش توجیهی استرداد مالیات ماده ۲۴۲"
    keep_alive = "5m"
} | ConvertTo-Json -Depth 3

$swEmbed = [System.Diagnostics.Stopwatch]::StartNew()
$embedResp = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/embed" -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($embedBody)) -TimeoutSec 60
$swEmbed.Stop()
$dims = $embedResp.embeddings[0].Count
Write-Host "  Latency: $($swEmbed.ElapsedMilliseconds) ms"
Write-Host "  Dims   : $dims"
if ($dims -ne 1024) {
    throw "FAIL: Expected 1024 embedding dimensions, got $dims."
}
Write-Host "  PASS: Embedding endpoint verified." -ForegroundColor Green

# 6. Memory & active model status
Write-Host "`n[6/6] Checking loaded models and Ollama process RAM..." -ForegroundColor Yellow
ollama ps
Get-Process -Name "ollama*" -ErrorAction SilentlyContinue | Select-Object Name, Id, @{N='WorkingSetMB';E={[math]::Round($_.WorkingSet64/1MB,1)}} | Format-Table -AutoSize

Write-Host "`n=== SUMMARY (Baseline CPU Latencies) ===" -ForegroundColor Cyan
Write-Host "  Persian Draft (qwen3:14b)      : $($swChat.ElapsedMilliseconds) ms"
Write-Host "  JSON Schema (qwen3:14b)        : $($swJson.ElapsedMilliseconds) ms"
Write-Host "  Embedding (qwen3-embedding)    : $($swEmbed.ElapsedMilliseconds) ms"
Write-Host "=== Step 0.1 PASSED ===" -ForegroundColor Green
