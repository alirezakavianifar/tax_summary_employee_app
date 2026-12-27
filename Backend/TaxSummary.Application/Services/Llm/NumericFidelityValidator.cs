using System.Text;
using System.Text.RegularExpressions;

namespace TaxSummary.Application.Services.Llm;

public sealed record NumericFidelityResult(bool IsFaithful, IReadOnlyList<string> UnmatchedNumbers);

/// <summary>
/// Verifies that multi-digit numbers produced by the LLM appear in the injected ground-truth context.
/// Normalizes Persian (۰-۹) and Arabic-Indic (٠-٩) digits to ASCII (0-9) and strips thousands separators.
/// </summary>
public static partial class NumericFidelityValidator
{
    [GeneratedRegex(@"\d+(?:\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();

    public static string NormalizeDigits(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch >= '\u06F0' && ch <= '\u06F9') // Persian ۰-۹
            {
                sb.Append((char)('0' + (ch - '\u06F0')));
            }
            else if (ch >= '\u0660' && ch <= '\u0669') // Arabic-Indic ٠-٩
            {
                sb.Append((char)('0' + (ch - '\u0660')));
            }
            else
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static NumericFidelityResult Validate(string? generatedText, string? groundTruthContext)
    {
        if (string.IsNullOrWhiteSpace(generatedText))
        {
            return new NumericFidelityResult(true, Array.Empty<string>());
        }

        var allowedNumbers = ExtractNormalizedNumbers(groundTruthContext ?? string.Empty);
        var generatedNumbers = ExtractNormalizedNumbers(generatedText);

        var unmatched = generatedNumbers
            .Where(n => !allowedNumbers.Contains(n))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        return new NumericFidelityResult(unmatched.Length == 0, unmatched);
    }

    private static HashSet<string> ExtractNormalizedNumbers(string text)
    {
        var normalized = NormalizeDigits(text)
            .Replace(",", string.Empty)
            .Replace("٬", string.Empty)
            .Replace("،", string.Empty)
            .Replace("٫", ".");

        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in NumberRegex().Matches(normalized))
        {
            var token = match.Value;
            // Ignore single-digit list markers / ordinals unless fractional
            if (token.Length >= 2 || token.Contains('.'))
            {
                set.Add(token);
            }
        }
        return set;
    }
}
