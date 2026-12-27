namespace TaxSummary.Domain.Entities;

/// <summary>
/// Audit and optional cache record for local offline LLM calls.
/// Never stores credentials or raw unredacted taxpayer/employee dumps.
/// </summary>
public sealed class LlmInteractionLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public string? Role { get; set; }

    public string FeatureKey { get; set; } = string.Empty;
    public string? Model { get; set; }

    /// <summary>SHA-256 hex digest of normalized input payload for deterministic cache lookup.</summary>
    public string? InputHash { get; set; }

    /// <summary>Redacted and truncated prompt summary (max 500 chars).</summary>
    public string? PromptSummary { get; set; }

    /// <summary>Optional cached output for deterministic summaries (KPI / audit log digests).</summary>
    public string? CachedResponse { get; set; }

    public long DurationMs { get; set; }
    public bool Succeeded { get; set; }
    public string? ErrorCode { get; set; }
}
