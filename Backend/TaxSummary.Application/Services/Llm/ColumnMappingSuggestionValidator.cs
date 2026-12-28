namespace TaxSummary.Application.Services.Llm;

public sealed class LlmColumnMappingRawItemDto
{
    public string FieldName { get; set; } = string.Empty;
    public string SuggestedRole { get; set; } = "unknown";
    public double Confidence { get; set; }
    public string? ReasonFa { get; set; }
}

public sealed class LlmColumnMappingRawResponseDto
{
    public List<LlmColumnMappingRawItemDto>? Mappings { get; set; }
}

public sealed record ColumnMappingResultItem(
    string FieldName,
    string SuggestedRole,
    double Confidence,
    string Source,
    string ReasonFa);

/// <summary>
/// Validates LLM column-mapping suggestions against a strict semantic role allowlist
/// and enforces minimum confidence (>= 0.60). Unknown or low-confidence roles coerce to "unknown".
/// </summary>
public static class ColumnMappingSuggestionValidator
{
    public const double MinConfidence = 0.60;

    public static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "auditor_name",
        "auditor_national_id",
        "supervisor_name",
        "supervisor_national_id",
        "taxpayer_tin",
        "office_name",
        "tax_source",
        "case_type",
        "declared_tax",
        "assessed_tax",
        "final_tax",
        "assignment_date",
        "notice_date",
        "final_notice_date",
        "risk_level",
        "audit_status",
        "current_status",
        "declaration_id",
        "importance_type",
        "finalization_source",
        "unknown"
    };

    public static List<ColumnMappingResultItem> Validate(
        LlmColumnMappingRawResponseDto? raw,
        ISet<string> allowedUnmappedFields)
    {
        var results = new List<ColumnMappingResultItem>();
        if (raw?.Mappings is null)
        {
            return results;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in raw.Mappings)
        {
            var field = item.FieldName?.Trim();
            if (string.IsNullOrWhiteSpace(field) || !allowedUnmappedFields.Contains(field) || !seen.Add(field))
            {
                continue;
            }

            var confidence = Math.Clamp(item.Confidence, 0.0, 1.0);
            var roleRaw = item.SuggestedRole?.Trim() ?? "unknown";
            var isKnownRole = AllowedRoles.Contains(roleRaw);
            var finalRole = (isKnownRole && confidence >= MinConfidence)
                ? AllowedRoles.First(r => string.Equals(r, roleRaw, StringComparison.OrdinalIgnoreCase))
                : "unknown";

            var reason = string.IsNullOrWhiteSpace(item.ReasonFa)
                ? (finalRole == "unknown" ? "اطمینان کافی برای نگاشت وجود ندارد." : "پیشنهاد هوش مصنوعی محلی برای بررسی کاربر")
                : item.ReasonFa.Trim();

            results.Add(new ColumnMappingResultItem(
                FieldName: field,
                SuggestedRole: finalRole,
                Confidence: Math.Round(confidence, 2),
                Source: "llm",
                ReasonFa: reason));
        }

        return results;
    }
}
