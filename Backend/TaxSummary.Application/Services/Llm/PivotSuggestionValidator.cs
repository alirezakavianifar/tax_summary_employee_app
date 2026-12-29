using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Application.Services.Llm;

public sealed class LlmPivotValueRawDto
{
    public string Field { get; set; } = string.Empty;
    public string Aggregation { get; set; } = "Count";
    public string? ShowAs { get; set; }
}

public sealed class LlmPivotFilterRawDto
{
    public string Field { get; set; } = string.Empty;
    public List<string>? Values { get; set; }
    public string? DateGranularity { get; set; }
}

public sealed class LlmPivotSuggestionRawDto
{
    public bool Supported { get; set; }
    public List<string>? RowFields { get; set; }
    public string? ColumnField { get; set; }
    public List<LlmPivotValueRawDto>? Values { get; set; }
    public List<LlmPivotFilterRawDto>? Filters { get; set; }
    public string? ExplanationFa { get; set; }
}

public sealed record PivotValidationResult(
    bool Supported,
    PivotQueryRequestDto? PivotRequest,
    string ExplanationFa,
    IReadOnlyList<string> RejectedFields);

/// <summary>
/// Strictly validates LLM-proposed pivot configurations against the report's actual column metadata
/// and allowed aggregation/display enums. Never generates or executes SQL.
/// </summary>
public static class PivotSuggestionValidator
{
    private static readonly HashSet<string> AllowedAggregations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Count", "CountDistinct", "Sum", "Average", "Min", "Max"
    };

    private static readonly HashSet<string> AllowedShowAs = new(StringComparer.OrdinalIgnoreCase)
    {
        "Value", "PercentOfGrandTotal", "PercentOfRowTotal", "PercentOfColumnTotal"
    };

    private static readonly HashSet<string> AllowedDateGranularities = new(StringComparer.OrdinalIgnoreCase)
    {
        "exact", "year", "yearMonth"
    };

    public static PivotValidationResult Validate(
        LlmPivotSuggestionRawDto? raw,
        IEnumerable<ReportColumnMetadataDto>? reportColumns)
    {
        var rejected = new List<string>();
        if (raw is null)
        {
            return new PivotValidationResult(false, null, "خروجی هوش مصنوعی قابل تفسیر نبود.", rejected);
        }

        if (!raw.Supported)
        {
            var reason = string.IsNullOrWhiteSpace(raw.ExplanationFa)
                ? "درخواست با ستون‌های موجود این گزارش قابل نگاشت نیست."
                : raw.ExplanationFa.Trim();
            return new PivotValidationResult(false, null, reason, rejected);
        }

        var canonicalByField = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (reportColumns is not null)
        {
            foreach (var col in reportColumns)
            {
                if (!string.IsNullOrWhiteSpace(col.FieldName))
                {
                    canonicalByField[col.FieldName.Trim()] = col.FieldName.Trim();
                }
            }
        }

        var request = new PivotQueryRequestDto();

        // Row dimensions
        if (raw.RowFields is not null)
        {
            foreach (var field in raw.RowFields)
            {
                var trimmed = field?.Trim();
                if (string.IsNullOrWhiteSpace(trimmed)) continue;
                if (canonicalByField.TryGetValue(trimmed, out var canonical))
                {
                    if (!request.RowFields.Any(x => string.Equals(x.FieldName, canonical, StringComparison.OrdinalIgnoreCase)))
                    {
                        request.RowFields.Add(new PivotDimensionSpecDto { FieldName = canonical });
                    }
                }
                else
                {
                    rejected.Add(trimmed);
                }
            }
        }

        // Column dimension (optional)
        if (!string.IsNullOrWhiteSpace(raw.ColumnField))
        {
            var colTrimmed = raw.ColumnField.Trim();
            if (canonicalByField.TryGetValue(colTrimmed, out var canonicalCol))
            {
                request.ColumnFields.Add(new PivotDimensionSpecDto { FieldName = canonicalCol });
            }
            else
            {
                rejected.Add(colTrimmed);
            }
        }

        // Value measures
        if (raw.Values is not null)
        {
            foreach (var v in raw.Values)
            {
                var fieldTrimmed = v.Field?.Trim();
                if (string.IsNullOrWhiteSpace(fieldTrimmed)) continue;

                var isRowCount = string.Equals(fieldTrimmed, "_row_count", StringComparison.OrdinalIgnoreCase);
                string? canonicalField = isRowCount
                    ? "_row_count"
                    : (canonicalByField.TryGetValue(fieldTrimmed, out var cf) ? cf : null);

                if (canonicalField is null)
                {
                    rejected.Add(fieldTrimmed);
                    continue;
                }

                var agg = v.Aggregation?.Trim() ?? string.Empty;
                if (!AllowedAggregations.Contains(agg))
                {
                    rejected.Add($"{canonicalField}:{agg}");
                    continue;
                }

                var canonicalAgg = AllowedAggregations.First(a => string.Equals(a, agg, StringComparison.OrdinalIgnoreCase));
                var showAs = !string.IsNullOrWhiteSpace(v.ShowAs) && AllowedShowAs.Contains(v.ShowAs.Trim())
                    ? AllowedShowAs.First(s => string.Equals(s, v.ShowAs.Trim(), StringComparison.OrdinalIgnoreCase))
                    : "Value";

                request.ValueFields.Add(new PivotValueSpecDto
                {
                    FieldName = canonicalField,
                    Aggregation = canonicalAgg,
                    ShowAs = showAs
                });
            }
        }

        // Filters
        if (raw.Filters is not null)
        {
            foreach (var f in raw.Filters)
            {
                var fieldTrimmed = f.Field?.Trim();
                if (string.IsNullOrWhiteSpace(fieldTrimmed)) continue;
                if (!canonicalByField.TryGetValue(fieldTrimmed, out var canonicalFilter))
                {
                    rejected.Add(fieldTrimmed);
                    continue;
                }

                var vals = (f.Values ?? [])
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                var granularity = !string.IsNullOrWhiteSpace(f.DateGranularity) &&
                                  AllowedDateGranularities.Contains(f.DateGranularity.Trim())
                    ? AllowedDateGranularities.First(g => string.Equals(g, f.DateGranularity.Trim(), StringComparison.OrdinalIgnoreCase))
                    : null;

                request.PivotFilters.Add(new PivotFilterConditionDto
                {
                    FieldName = canonicalFilter,
                    SelectedValues = vals,
                    DateGranularity = granularity
                });
            }
        }

        if (request.RowFields.Count == 0 && request.ValueFields.Count == 0)
        {
            return new PivotValidationResult(
                false,
                null,
                "هیچ‌یک از فیلدهای پیشنهادی با ستون‌های مجاز این گزارش تطابق نداشت.",
                rejected);
        }

        var explanation = string.IsNullOrWhiteSpace(raw.ExplanationFa)
            ? "پیشنهاد چیدمان پیوت بر اساس ستون‌های مجاز گزارش آماده شد."
            : raw.ExplanationFa.Trim();

        return new PivotValidationResult(true, request, explanation, rejected);
    }
}
