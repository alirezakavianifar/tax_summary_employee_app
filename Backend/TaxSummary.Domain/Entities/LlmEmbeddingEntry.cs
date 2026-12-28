namespace TaxSummary.Domain.Entities;

/// <summary>
/// Compact SQLite BLOB storage for L2-normalized local Ollama embedding vectors (e.g., qwen3-embedding:0.6b).
/// Enables zero-dependency semantic search over report catalogs, circulars, and help guides.
/// </summary>
public sealed class LlmEmbeddingEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string SourceType { get; set; } = string.Empty;
    public string SourceKey { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int Dimensions { get; set; }
    public byte[] VectorBlob { get; set; } = [];
    public string? Title { get; set; }
    public string? ClauseLabel { get; set; }
    public string? TextExcerpt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
