using System.Text.RegularExpressions;

namespace TaxSummary.Application.Services.Llm;

public sealed record RedactionResult(string RedactedText, int ReplacementCount);

/// <summary>
/// Masks sensitive Iranian financial/personal identifiers before outbound local LLM prompting.
/// </summary>
public static partial class PiiRedactor
{
    [GeneratedRegex(@"\bIR\d{24}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IbanRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+98|0098|0)9\d{9}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex MobileRegex();

    [GeneratedRegex(@"((?:کد\s*ملی|شناسه\s*ملی|شماره\s*ملی|تین\s*سنیم|کد\s*اقتصادی)\s*[:：\-]?\s*)\d{10,14}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex LabeledIdRegex();

    public static RedactionResult Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return new RedactionResult(input ?? string.Empty, 0);
        }

        // Normalize Persian/Arabic digits so regex catches all script variants consistently
        var text = NumericFidelityValidator.NormalizeDigits(input);
        var count = 0;

        text = IbanRegex().Replace(text, _ =>
        {
            count++;
            return "[IBAN_REDACTED]";
        });

        text = MobileRegex().Replace(text, _ =>
        {
            count++;
            return "[MOBILE_REDACTED]";
        });

        text = LabeledIdRegex().Replace(text, m =>
        {
            count++;
            return $"{m.Groups[1].Value}[ID_REDACTED]";
        });

        return new RedactionResult(text, count);
    }
}
