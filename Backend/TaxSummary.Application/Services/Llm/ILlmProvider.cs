using System.Text.Json;

namespace TaxSummary.Application.Services.Llm;

public sealed record LlmChatResult(
    bool Success,
    string Content,
    string? Model,
    long DurationMs,
    string? Error = null);

public sealed record LlmEmbeddingResult(
    bool Success,
    float[] Vector,
    long DurationMs,
    string? Error = null);

public interface ILlmProvider
{
    Task<bool> IsHealthyAsync(CancellationToken ct = default);

    Task<LlmChatResult> ChatAsync(
        string systemPrompt,
        string userPrompt,
        string? modelOverride = null,
        JsonElement? jsonSchemaFormat = null,
        int numPredict = 300,
        double temperature = 0.0,
        bool think = false,
        CancellationToken ct = default);

    Task<LlmEmbeddingResult> EmbedAsync(string text, CancellationToken ct = default);
}
