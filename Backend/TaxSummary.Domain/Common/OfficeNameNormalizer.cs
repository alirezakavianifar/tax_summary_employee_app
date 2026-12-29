using System.Text;
using System.Text.RegularExpressions;

namespace TaxSummary.Domain.Common;

/// <summary>
/// Canonicalizes Persian/Arabic tax office names so duplicate Office rows caused by
/// Arabic vs. Persian characters (ي/ك vs. ی/ک), ZWNJ, or boilerplate prefixes
/// (e.g., "اداره امور مالياتي شهرستان آغاجاري" vs. "آغاجاری") resolve to a single key.
/// Purely numeric codes (e.g., Ahvaz "160100" or group "160110") return empty string
/// so numbered offices are never merged.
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

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex PureDigitsRegex();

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
    /// Returns a canonical core name key used strictly for duplicate detection / alias matching.
    /// Returns empty string for blank inputs or purely numeric codes (e.g., "160100", "160110").
    /// </summary>
    public static string GetCanonicalKey(string? codeOrName)
    {
        var normalized = NormalizePersian(codeOrName);
        if (string.IsNullOrWhiteSpace(normalized) || PureDigitsRegex().IsMatch(normalized))
        {
            return string.Empty;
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

        if (string.IsNullOrWhiteSpace(normalized) || PureDigitsRegex().IsMatch(normalized))
        {
            return string.Empty;
        }

        return normalized;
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
