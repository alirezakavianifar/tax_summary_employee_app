using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TaxSummary.Application.Services.Llm;

namespace TaxSummary.Infrastructure.Services.Llm;

public sealed class OllamaLlmProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly OllamaOptions _options;
    private readonly LlmConcurrencyGate _gate;

    public OllamaLlmProvider(
        HttpClient http,
        IOptions<OllamaOptions> options,
        LlmConcurrencyGate gate)
    {
        _http = http;
        _options = options.Value;
        _gate = gate;

        if (_http.BaseAddress is null && !string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            _http.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/'));
        }

        if (_options.TimeoutSeconds > 0)
        {
            _http.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            return false;
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Min(10, Math.Max(1, _options.TimeoutSeconds))));
            using var resp = await _http.GetAsync("/api/tags", timeoutCts.Token);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<LlmChatResult> ChatAsync(
        string systemPrompt,
        string userPrompt,
        string? modelOverride = null,
        JsonElement? jsonSchemaFormat = null,
        int numPredict = 300,
        double temperature = 0.0,
        bool think = false,
        CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            return new LlmChatResult(false, string.Empty, null, 0, "LLM_DISABLED");
        }

        var waitTimeout = TimeSpan.FromSeconds(Math.Max(0, _options.QueueWaitSeconds));
        if (!await _gate.WaitAsync(waitTimeout, ct))
        {
            return new LlmChatResult(false, string.Empty, null, 0, "LLM_BUSY");
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var payload = new Dictionary<string, object?>
            {
                ["model"] = string.IsNullOrWhiteSpace(modelOverride) ? _options.Model : modelOverride,
                ["stream"] = false,
                ["think"] = think,
                ["keep_alive"] = _options.KeepAlive,
                ["messages"] = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                ["options"] = new
                {
                    temperature,
                    num_ctx = _options.NumCtx,
                    num_predict = numPredict
                }
            };

            if (jsonSchemaFormat.HasValue)
            {
                payload["format"] = jsonSchemaFormat.Value;
            }

            using var resp = await _http.PostAsJsonAsync("/api/chat", payload, ct);
            resp.EnsureSuccessStatusCode();

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var content = doc.RootElement.GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
            var model = doc.RootElement.TryGetProperty("model", out var m) ? m.GetString() : _options.Model;

            return new LlmChatResult(true, content.Trim(), model, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            return new LlmChatResult(false, string.Empty, null, sw.ElapsedMilliseconds, ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<LlmEmbeddingResult> EmbedAsync(string text, CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            return new LlmEmbeddingResult(false, [], 0, "LLM_DISABLED");
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var payload = new
            {
                model = _options.EmbeddingModel,
                input = text,
                keep_alive = _options.KeepAlive
            };

            using var resp = await _http.PostAsJsonAsync("/api/embed", payload, ct);
            resp.EnsureSuccessStatusCode();

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var vector = doc.RootElement
                .GetProperty("embeddings")[0]
                .EnumerateArray()
                .Select(x => x.GetSingle())
                .ToArray();

            return new LlmEmbeddingResult(true, vector, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            return new LlmEmbeddingResult(false, [], sw.ElapsedMilliseconds, ex.Message);
        }
    }
}
