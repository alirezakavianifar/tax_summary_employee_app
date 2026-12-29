using System.Text.Json;
using System.Text.RegularExpressions;
using TaxSummary.Application.Services.TaxDebt;

namespace TaxSummary.Application.Services.Llm;

public sealed record CreditClassificationCandidateDto(
    string? TxnType,
    string? Desc,
    string? SettleMark = null,
    string? SettleDate = null);

public sealed record CreditClassificationResultItemDto(
    string Key,
    string? TxnType,
    string? Desc,
    string SuggestedCategory,
    double Confidence,
    string Source,
    string ReasonFa);

public sealed record TaxStatementSqlMappingCandidateDto(
    string ColumnName,
    string? Sample = null);

public sealed record TaxStatementSqlMappingResultItemDto(
    string ColumnName,
    string SuggestedField,
    double Confidence,
    string Source,
    string ReasonFa);

/// <summary>
/// Advisory hybrid helper for Tax Debt credit/offset classification and 18-field SQL mapping.
/// Never replaces or mutates TaxDebtCalculationEngine; deterministic matches always bypass the LLM.
/// </summary>
public static partial class TaxDebtLlmClassifier
{
    public const int MaxUnclassifiedCreditsPerBatch = 20;
    public const int MaxUnmappedColumnsPerBatch = 30;

    public static readonly IReadOnlyDictionary<string, string[]> CanonicalSqlFields =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["nationalId"] = new[] { "nationalid", "national_id", "کد ملی", "شناسه ملی", "tin" },
            ["name"] = new[] { "name", "taxpayername", "نام مودی", "نام" },
            ["fiscalYear"] = new[] { "fiscalyear", "year", "سال عملکرد", "سال" },
            ["period"] = new[] { "period", "دوره" },
            ["source"] = new[] { "source", "taxsource", "منبع" },
            ["debtType"] = new[] { "debttype", "نوع بدهی", "ماهیت بدهی" },
            ["txnType"] = new[] { "txntype", "transactiontype", "نوع تراکنش", "نوع گردش" },
            ["desc"] = new[] { "desc", "description", "شرح", "توضیحات" },
            ["direction"] = new[] { "direction", "ماهیت", "بدهکار/بستانکار" },
            ["debit"] = new[] { "debit", "بدهکار", "مبلغ بدهکار" },
            ["credit"] = new[] { "credit", "بستانکار", "مبلغ بستانکار" },
            ["amount"] = new[] { "amount", "مبلغ" },
            ["valueDate"] = new[] { "valuedate", "تاریخ ارزش", "تاریخ سررسید" },
            ["applyDate"] = new[] { "applydate", "تاریخ اعمال", "تاریخ ثبت" },
            ["settleDate"] = new[] { "settledate", "تاریخ تسویه", "تاریخ پرداخت" },
            ["settleMark"] = new[] { "settlemark", "وضعیت تسویه", "علامت تسویه" },
            ["receiptNo"] = new[] { "receiptno", "شماره قبض", "شناسه قبض" },
            ["refNo"] = new[] { "refno", "شماره مرجع", "کد رهگیری" }
        };

    [GeneratedRegex(@"تخصیص\s*مجدد", RegexOptions.CultureInvariant)]
    private static partial Regex ReallocationRegex();

    [GeneratedRegex(@"چک|چکی", RegexOptions.CultureInvariant)]
    private static partial Regex CheckRegex();

    [GeneratedRegex(@"بارگذاری|انتقال\s*بانکی|واریز|پرداخت\s*نقدی|پرداخت\s*الکترونیکی|پرداخت\s*خارجی", RegexOptions.CultureInvariant)]
    private static partial Regex BankPaymentRegex();

    public static string BuildCreditKey(string? txnType, string? desc) =>
        $"{TaxDebtCalculationEngine.Norm(txnType)}|{TaxDebtCalculationEngine.Norm(desc)}";

    /// <summary>
    /// Mirrors TaxDebtCalculationEngine.ClassifyCredit deterministic rules.
    /// Returns Matched = true when a regex/keyword explicitly classifies the entry,
    /// meaning the row must bypass the LLM completely.
    /// </summary>
    public static (bool Matched, string Category, string ReasonFa) MatchDeterministicCreditRule(
        string? txnType,
        string? desc,
        string? settleMark,
        string? settleDate)
    {
        var t = TaxDebtCalculationEngine.Norm(txnType) + " " + TaxDebtCalculationEngine.Norm(desc);

        if (ReallocationRegex().IsMatch(t))
            return (true, "offset", "تطبیق قطعی با قاعده تخصیص مجدد");

        if (t.Contains("تعدیلات", StringComparison.Ordinal))
            return (true, "offset", "تطبیق قطعی با قاعده تعدیلات");

        if (CheckRegex().IsMatch(t))
        {
            var settled = TaxDebtCalculationEngine.HasSettlement(settleMark)
                          || (!string.IsNullOrWhiteSpace(settleDate) && settleDate != "-");
            return (true, settled ? "payment" : "offset",
                settled ? "چک تسویه‌شده (قاعده قطعی)" : "چک بدون نشانه تسویه (قاعده قطعی)");
        }

        if (BankPaymentRegex().IsMatch(t))
            return (true, "payment", "تطبیق قطعی با قاعده پرداخت بانکی/نقدی");

        return (false, "offset", string.Empty);
    }

    public static (bool Matched, string FieldName) MatchDeterministicSqlColumn(string? columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName)) return (false, string.Empty);
        var norm = TaxDebtCalculationEngine.Norm(columnName).ToLowerInvariant().Replace(" ", "");

        foreach (var (canonical, aliases) in CanonicalSqlFields)
        {
            foreach (var alias in aliases)
            {
                var normAlias = TaxDebtCalculationEngine.Norm(alias).ToLowerInvariant().Replace(" ", "");
                if (norm == normAlias)
                {
                    return (true, canonical);
                }
            }
        }

        return (false, string.Empty);
    }

    public static Dictionary<string, (string Category, double Confidence, string ReasonFa)> ParseCreditSuggestions(
        string rawJson)
    {
        var result = new Dictionary<string, (string, double, string)>(StringComparer.OrdinalIgnoreCase);
        var cleaned = StripCodeFences(rawJson);
        if (string.IsNullOrWhiteSpace(cleaned)) return result;

        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return result;

            foreach (var item in items.EnumerateArray())
            {
                var key = item.TryGetProperty("key", out var kEl) && kEl.ValueKind == JsonValueKind.String
                    ? kEl.GetString()?.Trim()
                    : null;
                var cat = item.TryGetProperty("category", out var cEl) && cEl.ValueKind == JsonValueKind.String
                    ? cEl.GetString()?.Trim().ToLowerInvariant()
                    : null;

                if (string.IsNullOrWhiteSpace(key) || (cat != "payment" && cat != "offset"))
                    continue;

                var conf = item.TryGetProperty("confidence", out var cfEl) && cfEl.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(cfEl.GetDouble(), 0.0, 1.0)
                    : 0.5;
                var reason = item.TryGetProperty("reasonFa", out var rEl) && rEl.ValueKind == JsonValueKind.String
                    ? rEl.GetString()?.Trim() ?? "پیشنهاد هوش مصنوعی"
                    : "پیشنهاد هوش مصنوعی";

                result[key] = (cat, conf, reason);
            }
        }
        catch (JsonException)
        {
            return result;
        }

        return result;
    }

    public static (List<TaxStatementSqlMappingResultItemDto> Accepted, List<string> RejectedColumns) ParseSqlMappingSuggestions(
        string rawJson,
        IReadOnlySet<string> allowedInputColumns)
    {
        var accepted = new List<TaxStatementSqlMappingResultItemDto>();
        var rejected = new List<string>();
        var cleaned = StripCodeFences(rawJson);
        if (string.IsNullOrWhiteSpace(cleaned)) return (accepted, rejected);

        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            if (!doc.RootElement.TryGetProperty("mappings", out var mappings) || mappings.ValueKind != JsonValueKind.Array)
                return (accepted, rejected);

            foreach (var item in mappings.EnumerateArray())
            {
                var col = item.TryGetProperty("columnName", out var colEl) && colEl.ValueKind == JsonValueKind.String
                    ? colEl.GetString()?.Trim()
                    : null;
                var target = item.TryGetProperty("suggestedField", out var tEl) && tEl.ValueKind == JsonValueKind.String
                    ? tEl.GetString()?.Trim()
                    : null;

                if (string.IsNullOrWhiteSpace(col) || !allowedInputColumns.Contains(col))
                    continue;

                if (string.IsNullOrWhiteSpace(target) || !CanonicalSqlFields.ContainsKey(target))
                {
                    rejected.Add(col);
                    continue;
                }

                var canonicalKey = CanonicalSqlFields.Keys.First(k =>
                    string.Equals(k, target, StringComparison.OrdinalIgnoreCase));
                var conf = item.TryGetProperty("confidence", out var cfEl) && cfEl.ValueKind == JsonValueKind.Number
                    ? Math.Clamp(cfEl.GetDouble(), 0.0, 1.0)
                    : 0.5;
                var reason = item.TryGetProperty("reasonFa", out var rEl) && rEl.ValueKind == JsonValueKind.String
                    ? rEl.GetString()?.Trim() ?? "پیشنهاد هوش مصنوعی"
                    : "پیشنهاد هوش مصنوعی";

                accepted.Add(new TaxStatementSqlMappingResultItemDto(
                    col, canonicalKey, conf, "llm", reason));
            }
        }
        catch (JsonException)
        {
            return (accepted, rejected);
        }

        return (accepted, rejected);
    }

    private static string StripCodeFences(string raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNl = trimmed.IndexOf('\n');
            if (firstNl >= 0) trimmed = trimmed[(firstNl + 1)..];
            if (trimmed.EndsWith("```", StringComparison.Ordinal)) trimmed = trimmed[..^3];
            trimmed = trimmed.Trim();
        }
        var first = trimmed.IndexOf('{');
        var last = trimmed.LastIndexOf('}');
        return first >= 0 && last > first ? trimmed[first..(last + 1)] : trimmed;
    }
}
