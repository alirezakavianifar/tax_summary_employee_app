using System.Text;
using System.Text.RegularExpressions;

namespace TaxSummary.Domain.Common;

/// <summary>
/// Canonicalizes Persian/Arabic tax office names so duplicate Office rows caused by
/// Arabic vs. Persian characters (ي/ك vs. ی/ک), ZWNJ, known ک/گ spelling variants,
/// boilerplate prefixes (e.g., "اداره امور مالياتي شهرستان آغاجاري" vs. "آغاجاری"),
/// or 4-digit vs. 6-digit Ahvaz/Khuzestan office codes (e.g., "1601" vs. "160100")
/// resolve to a single key. Audit group codes (e.g., "160110"–"160150") return empty
/// string so distinct groups are never merged.
/// </summary>
public static partial class OfficeNameNormalizer
{
    private static readonly string[] BoilerplatePrefixes =
    [
        "اداره کل امور مالیاتی استان ",
        "اداره کل امور مالیاتی ",
        "اداره امور مالیاتی شهرستان ",
        "مدیریت امور مالیاتی شهرستان ",
        "اداره امور مالیاتی ",
        "مدیریت امور مالیاتی ",
        "اداره ",
        "مدیریت ",
        "شهرستان "
    ];

    // Keys and values are in NormalizePersian form.
    private static readonly Dictionary<string, string> KnownNameAliases = new(StringComparer.Ordinal)
    {
        ["هفتگل"] = "هفتکل"
    };

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex PureDigitsRegex();

    [GeneratedRegex(@"^16(\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex FourDigitOfficeCodeRegex();

    [GeneratedRegex(@"^16(\d{2})00$", RegexOptions.CultureInvariant)]
    private static partial Regex SixDigitOfficeCodeRegex();

    [GeneratedRegex(@"(?<!\d)(16\d{2}00)(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedSixDigitOfficeCodeRegex();

    // Note: NormalizePersian maps 'آ' -> 'ا'.
    [GeneratedRegex(@"^(?:ابادان|دزفول|ماهشهر|بندرامام|بندر امام)\s*(\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex CityTwoDigitAliasRegex();

    public static string NormalizePersian(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            switch (ch)
            {
                case '\u064A': // Arabic ي
                case '\u0649': // Arabic ى
                    sb.Append('\u06CC'); // Persian ی
                    break;
                case '\u0643': // Arabic ك
                    sb.Append('\u06A9'); // Persian ک
                    break;
                case '\u0622': // آ
                case '\u0623': // أ
                case '\u0625': // إ
                    sb.Append('ا');
                    break;
                case '\u0629': // ة
                    sb.Append('ه');
                    break;
                case '\u200C': // ZWNJ
                case '\u00A0': // NBSP
                    sb.Append(' ');
                    break;
                default:
                    if (ch >= '\u06F0' && ch <= '\u06F9')
                        sb.Append((char)('0' + (ch - '\u06F0')));
                    else if (ch >= '\u0660' && ch <= '\u0669')
                        sb.Append((char)('0' + (ch - '\u0660')));
                    else
                        sb.Append(ch);
                    break;
            }
        }

        return WhitespaceRegex().Replace(sb.ToString(), " ").Trim();
    }

    /// <summary>
    /// Returns a canonical key used strictly for duplicate detection / alias matching.
    /// - 4-digit ("1601") and 6-digit ("160100") office codes, text-wrapped 16XX00 names,
    ///   and known city+2-digit aliases (e.g., "آبادان31") map to "code:16XX00".
    /// - Audit group codes (e.g., "160110"–"160150") and blank inputs return empty string.
    /// </summary>
    public static string GetCanonicalKey(string? codeOrName)
    {
        var normalized = NormalizePersian(codeOrName);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        if (PureDigitsRegex().IsMatch(normalized))
        {
            var fourMatch = FourDigitOfficeCodeRegex().Match(normalized);
            if (fourMatch.Success)
            {
                return $"code:16{fourMatch.Groups[1].Value}00";
            }

            if (SixDigitOfficeCodeRegex().IsMatch(normalized))
            {
                return $"code:{normalized}";
            }

            return string.Empty;
        }

        var embeddedMatch = EmbeddedSixDigitOfficeCodeRegex().Match(normalized);
        if (embeddedMatch.Success)
        {
            return $"code:{embeddedMatch.Groups[1].Value}";
        }

        // Iteratively strip known boilerplate prefixes (handles nested cases like "اداره مدیریت امور مالیاتی شهرستان ...")
        bool stripped;
        do
        {
            stripped = false;
            foreach (var prefix in BoilerplatePrefixes)
            {
                if (normalized.StartsWith(prefix, StringComparison.Ordinal))
                {
                    normalized = normalized[prefix.Length..].Trim();
                    stripped = true;
                    break;
                }
            }
        } while (stripped && normalized.Length > 0);

        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        if (PureDigitsRegex().IsMatch(normalized))
        {
            var fourMatch = FourDigitOfficeCodeRegex().Match(normalized);
            if (fourMatch.Success)
            {
                return $"code:16{fourMatch.Groups[1].Value}00";
            }

            return SixDigitOfficeCodeRegex().IsMatch(normalized)
                ? $"code:{normalized}"
                : string.Empty;
        }

        var cityAliasMatch = CityTwoDigitAliasRegex().Match(normalized);
        if (cityAliasMatch.Success)
        {
            return $"code:16{cityAliasMatch.Groups[1].Value}00";
        }

        return KnownNameAliases.TryGetValue(normalized, out var canonicalAlias)
            ? canonicalAlias
            : normalized;
    }

    /// <summary>
    /// Returns true when the code is an exact 6-digit main office code ("16XX00"),
    /// used as the primary winner tie-breaker when merging numbered duplicates.
    /// </summary>
    public static bool IsCanonicalSixDigitCode(string? code)
    {
        var normalized = NormalizePersian(code);
        return !string.IsNullOrWhiteSpace(normalized) && SixDigitOfficeCodeRegex().IsMatch(normalized);
    }

    /// <summary>
    /// Returns true when the text contains no Arabic ي/ك characters (preferred for display/winner tie-break).
    /// </summary>
    public static bool PrefersPersianScript(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return true;
        }

        return !input.Contains('\u064A') && !input.Contains('\u0643');
    }
}
