using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Application.Services.Reporting;

/// <summary>
/// Resolves an optional "last updated" data column (e.g., "تاریخ بروزرسانی" with Jalali dates
/// like "۱۴۰۵-۱۰-۰۸") and extracts the latest valid UTC DateTime across report rows.
/// Returns null gracefully for reports that do not contain such a column.
/// </summary>
public static partial class ReportUpdateDateExtractor
{
    private static readonly PersianCalendar JalaliCal = new();

    private static readonly string[] AutoDetectPersianKeys =
    [
        "تاریخ بروزرسانی",
        "تاریخ بروز رسانی",
        "تاریخ به روزرسانی",
        "تاریخ به روز رسانی",
        "اخرین بروزرسانی",
        "اخرین بروز رسانی",
        "تاریخ اپدیت"
    ];

    private static readonly string[] AutoDetectEnglishKeys =
    [
        "lastupdated",
        "last_updated",
        "lastupdatedat",
        "last_updated_at",
        "updatedat",
        "updated_at",
        "updatedate",
        "update_date",
        "refreshedat",
        "refreshed_at",
        "tarikhberooz",
        "tarikh_berooz",
        "beroozresani"
    ];

    [GeneratedRegex(@"^(\d{4})[-/](\d{1,2})[-/](\d{1,2})(?:[T\s](\d{1,2}):(\d{1,2})(?::(\d{1,2}))?)?", RegexOptions.CultureInvariant)]
    private static partial Regex DatePrefixRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    public static ReportColumnMetadataDto? FindUpdateDateColumn(
        IReadOnlyCollection<ReportColumnMetadataDto>? columns,
        string? explicitFieldOverride = null)
    {
        if (columns == null || columns.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(explicitFieldOverride))
        {
            var trimmed = explicitFieldOverride.Trim();
            if (string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return columns.FirstOrDefault(c =>
                string.Equals(c.FieldName, trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(c.PersianLabel, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var col in columns)
        {
            var normLabel = NormalizeForMatch(col.PersianLabel);
            if (!string.IsNullOrEmpty(normLabel) &&
                AutoDetectPersianKeys.Any(k => normLabel == k || normLabel.Contains(k, StringComparison.Ordinal)))
            {
                return col;
            }

            var normField = NormalizeEnglishKey(col.FieldName);
            if (!string.IsNullOrEmpty(normField) &&
                AutoDetectEnglishKeys.Any(k => normField == k || normField.EndsWith(k, StringComparison.Ordinal)))
            {
                return col;
            }
        }

        return null;
    }

    public static DateTime? ExtractLatestDateUtc(
        IEnumerable<Dictionary<string, object?>>? rows,
        string fieldName,
        DateTime? utcNow = null)
    {
        if (rows == null || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        var maxAllowedUtc = (utcNow ?? DateTime.UtcNow).AddDays(2);
        DateTime? latest = null;

        foreach (var row in rows)
        {
            if (!row.TryGetValue(fieldName, out var raw) || raw == null)
            {
                continue;
            }

            if (!TryParseDateToUtc(raw, maxAllowedUtc, out var parsedUtc))
            {
                continue;
            }

            if (!latest.HasValue || parsedUtc > latest.Value)
            {
                latest = parsedUtc;
            }
        }

        return latest;
    }

    public static bool TryParseDateToUtc(object? raw, DateTime maxAllowedUtc, out DateTime utcDate)
    {
        utcDate = default;
        if (raw == null || raw == DBNull.Value)
        {
            return false;
        }

        if (raw is DateTime dt)
        {
            var candidate = dt.Kind == DateTimeKind.Utc
                ? dt
                : DateTime.SpecifyKind(dt.ToUniversalTime(), DateTimeKind.Utc);
            if (candidate.Year < 2001 || candidate > maxAllowedUtc)
            {
                return false;
            }
            utcDate = candidate;
            return true;
        }

        var str = NormalizeDigits(raw.ToString()).Trim();
        if (string.IsNullOrEmpty(str))
        {
            return false;
        }

        var match = DatePrefixRegex().Match(str);
        if (!match.Success)
        {
            return false;
        }

        var year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var month = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var day = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        var hour = match.Groups[4].Success ? Math.Clamp(int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture), 0, 23) : 12;
        var minute = match.Groups[5].Success ? Math.Clamp(int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture), 0, 59) : 0;
        var second = match.Groups[6].Success ? Math.Clamp(int.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture), 0, 59) : 0;

        try
        {
            DateTime candidate;
            if (year >= 1380 && year <= 1500)
            {
                candidate = JalaliCal.ToDateTime(year, month, day, hour, minute, second, 0, GregorianCalendar.ADEra);
                candidate = DateTime.SpecifyKind(candidate, DateTimeKind.Utc);
            }
            else if (year >= 2001 && year <= 2100)
            {
                candidate = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
            }
            else
            {
                return false;
            }

            if (candidate > maxAllowedUtc)
            {
                return false;
            }

            utcDate = candidate;
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static string NormalizeForMatch(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var s = input
            .Replace('\u064A', '\u06CC')
            .Replace('\u0649', '\u06CC')
            .Replace('\u0643', '\u06A9')
            .Replace('\u0622', 'ا')
            .Replace('\u0623', 'ا')
            .Replace('\u0625', 'ا')
            .Replace('\u200C', ' ')
            .Replace('\u00A0', ' ');
        return WhitespaceRegex().Replace(s, " ").Trim();
    }

    private static string NormalizeEnglishKey(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        return input.Trim().ToLowerInvariant().Replace(" ", "").Replace("-", "_");
    }

    private static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch >= '\u06F0' && ch <= '\u06F9')
                sb.Append((char)('0' + (ch - '\u06F0')));
            else if (ch >= '\u0660' && ch <= '\u0669')
                sb.Append((char)('0' + (ch - '\u0660')));
            else
                sb.Append(ch);
        }
        return sb.ToString();
    }
}
