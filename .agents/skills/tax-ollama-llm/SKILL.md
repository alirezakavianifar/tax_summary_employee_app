---
name: tax-ollama-llm
description: >-
  Integration guide and guardrails for communicating with the local offline Ollama LLM (qwen3:14b at http://127.0.0.1:11434, stored in E:\Ollama\Models) from tax_summary_employee_app. Use whenever building, configuring, calling, or debugging AI/LLM features, structured JSON extraction, Persian text drafting, or Ollama API requests in this project.
---

# Local Offline Ollama LLM (`qwen3:14b`)

See [`llm_integration_analysis.md`](../../../llm_integration_analysis.md) for module-by-module use cases, Persian prompt templates, and architecture context.

## Local Server & Models

- **Endpoint:** `http://127.0.0.1:11434` (loopback only — zero outbound internet egress)
- **Installed models:**
  - `qwen3:14b` (`bdbd181c33f2`, **9.3 GB**) — unified generative model (JSON + Persian prose, always pass `"think": false` for direct/structured output)
  - `qwen3-embedding:0.6b` (`ac6da0dfba84`, **639 MB**) — multilingual embeddings for catalog search, help bot, and Art. 242/243 RAG
- **Model directory:** `E:\Ollama\Models`
  - Configured in **both** User env var `OLLAMA_MODELS` **and** `%LOCALAPPDATA%\Ollama\db.sqlite` (`settings.models`). On Ollama Desktop v0.40+, `db.sqlite` overrides the environment variable on startup.
- **Runtime:** Ollama `0.40.26`, **CPU-only** server (no GPU), **18 GB total RAM**.

## Project Guardrails

- **Backend-only calls:** Only `Backend/TaxSummary.Api` (via a typed `HttpClient` in `TaxSummary.Infrastructure`) may call `http://127.0.0.1:11434`. **Never** call Ollama directly from Next.js (`frontend/`) browser code.
- **Keep deterministic engines authoritative:** Use Ollama only for drafting, Persian header/column mapping suggestions, summarization, or structured extraction—never replace `RefundCalculationEngine`, `TaxDebtCalculationEngine`, `AuditorPerformanceService`, or `PayrollValidationRules`.
- **Air-gapped & PII safety:** Never bind Ollama to `0.0.0.0`, never introduce external cloud LLM SDKs/API keys, and never dump full raw taxpayer/employee tables into prompts. Inject only the minimum verified facts needed.
- **Packaging isolation:** Never include Ollama binaries or `E:\Ollama\Models` in `build_deployment.ps1 -UpdateOnly` (`deployment_update.zip`).

## CPU-Only Tuning (`qwen3:14b`)

- **Context & output limits:** Keep `options.num_ctx` compact (`2048`–`4096`) and cap `options.num_predict` (e.g., `150`–`512`).
- **Fast / structured responses:** Pass `"think": false` for `qwen3:14b` when you want direct answers or strict JSON without lengthy reasoning blocks, and use `"stream": false` with a JSON schema in `"format"` when parsing structured output.
- **Concurrency & timeouts:** Serialize/throttle concurrent requests (avoid parallel `qwen3:14b` generations on CPU) and set generous `HttpClient` timeouts (`120`–`300` seconds).
- **Keep-alive:** Use `"keep_alive": "10m"` (or `"5m"`) so repeated calls avoid cold-reloading 9.3 GB from disk while still releasing RAM when idle.

## Endpoints & Examples

### 1. Health / Installed Models (`GET /api/tags`)

```powershell
Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/tags"
```

### 2. Chat Request (`POST /api/chat`)

```powershell
$body = @{
  model = "qwen3:14b"
  messages = @(
    @{ role = "system"; content = "Respond concisely in JSON." },
    @{ role = "user"; content = "Return {`"status`":`"ok`"}." }
  )
  stream = $false
  think = $false
  format = "json"
  keep_alive = "5m"
  options = @{
    temperature = 0.1
    num_ctx = 2048
    num_predict = 128
  }
} | ConvertTo-Json -Depth 5

Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:11434/api/chat" `
  -ContentType "application/json" -Body $body -TimeoutSec 180
```

### 3. Recommended `appsettings.json` Section (when integrating in Backend)

```json
"Ollama": {
  "Enabled": false,
  "BaseUrl": "http://127.0.0.1:11434",
  "Model": "qwen3:14b",
  "EmbeddingModel": "qwen3-embedding:0.6b",
  "TimeoutSeconds": 180,
  "MaxConcurrentRequests": 1,
  "NumCtx": 2048,
  "KeepAlive": "5m"
}
```

### 4. Minimal ASP.NET Core 8 Typed `HttpClient` Pattern

```csharp
var payload = new
{
    model = options.Model,
    messages = new[]
    {
        new { role = "system", content = systemPrompt },
        new { role = "user", content = userPrompt }
    },
    stream = false,
    think = false,
    format = jsonSchemaOrFormat, // e.g. "json" or JSON schema object
    keep_alive = options.KeepAlive,
    options = new { temperature = 0.1, num_ctx = options.NumCtx, num_predict = 512 }
};

using var response = await httpClient.PostAsJsonAsync("/api/chat", payload, ct);
response.EnsureSuccessStatusCode();
// Parse response JSON -> message.content
```

## Troubleshooting

- **Check service & model:** `ollama list` or `Invoke-RestMethod http://127.0.0.1:11434/api/tags`
- **Verify active model directory:**
  ```powershell
  Select-String -Path "$env:LOCALAPPDATA\Ollama\server.log" -Pattern "OLLAMA_MODELS|Listening" | Select-Object -Last 5
  ```
- **Model path unexpectedly reverted?** Check `settings.models` in `%LOCALAPPDATA%\Ollama\db.sqlite` (not just the `OLLAMA_MODELS` env var).
