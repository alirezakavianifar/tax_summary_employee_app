namespace TaxSummary.Infrastructure.Services.Llm;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public bool Enabled { get; set; } = false;
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";
    public string Model { get; set; } = "qwen3:14b";
    public string EmbeddingModel { get; set; } = "qwen3-embedding:0.6b";
    public int TimeoutSeconds { get; set; } = 180;
    public int MaxConcurrentRequests { get; set; } = 1;
    public int NumCtx { get; set; } = 2048;
    public string KeepAlive { get; set; } = "5m";
    public int QueueWaitSeconds { get; set; } = 5;
    public bool EnablePdfOcrFallback { get; set; } = false;
}
