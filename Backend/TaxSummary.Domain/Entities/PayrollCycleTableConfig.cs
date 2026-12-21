namespace TaxSummary.Domain.Entities;

/// <summary>
/// Persisted JSON configuration for /payroll/cycles/[id] departments table columns and KPI source bindings.
/// </summary>
public class PayrollCycleTableConfig
{
    public const string DefaultKey = "default";

    public string Id { get; private set; } = DefaultKey;
    public string ConfigJson { get; private set; } = "{}";
    public Guid? UpdatedByUserId { get; private set; }
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    private PayrollCycleTableConfig() { }

    public static PayrollCycleTableConfig Create(string configJson, Guid? updatedByUserId = null) => new()
    {
        Id = DefaultKey,
        ConfigJson = configJson,
        UpdatedByUserId = updatedByUserId,
        UpdatedAt = DateTime.UtcNow
    };

    public void Update(string configJson, Guid? updatedByUserId = null)
    {
        ConfigJson = configJson;
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = DateTime.UtcNow;
    }
}
