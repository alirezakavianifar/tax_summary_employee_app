using System.Text;
using System.Text.RegularExpressions;

namespace TaxSummary.Application.Services.Llm;

public sealed record LegalChunk(int Index, string ClauseLabel, string Text);

/// <summary>
/// Deterministic Persian legal text chunker splitting along paragraph/article boundaries
/// (ماده / تبصره / بند) so regulatory citations remain intact for local RAG retrieval.
/// </summary>
public static partial class LlmLegalChunker
{
    [GeneratedRegex(@"(?=(?:^|\n)\s*(?:ماده|تبصره|بند)\s+[\d۰-۹]+)", RegexOptions.CultureInvariant)]
    private static partial Regex ArticleSplitRegex();

    public static List<LegalChunk> Chunk(string? text, string baseLabel, int maxChars = 900)
    {
        var results = new List<LegalChunk>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return results;
        }

        var normalized = text.Replace("\r\n", "\n").Trim();
        var effectiveMax = Math.Max(200, maxChars);

        // First split on Persian article/clause markers, then on blank lines if still oversized
        var rawSegments = ArticleSplitRegex()
            .Split(normalized)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        var index = 0;
        var buffer = new StringBuilder();

        void Flush()
        {
            var chunkText = buffer.ToString().Trim();
            if (chunkText.Length > 0)
            {
                var label = string.IsNullOrWhiteSpace(baseLabel)
                    ? $"بخش {index + 1}"
                    : $"{baseLabel} — بخش {index + 1}";
                results.Add(new LegalChunk(index, label, chunkText));
                index++;
            }
            buffer.Clear();
        }

        foreach (var segment in rawSegments)
        {
            if (segment.Length <= effectiveMax)
            {
                if (buffer.Length > 0 && buffer.Length + segment.Length + 2 > effectiveMax)
                {
                    Flush();
                }

                if (buffer.Length > 0)
                {
                    buffer.Append("\n\n");
                }
                buffer.Append(segment);
                continue;
            }

            // Oversized segment: flush current buffer and split by paragraphs or fixed slices
            if (buffer.Length > 0)
            {
                Flush();
            }

            var paragraphs = segment
                .Split(["\n\n"], StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrWhiteSpace(p));

            foreach (var para in paragraphs)
            {
                if (para.Length <= effectiveMax)
                {
                    if (buffer.Length > 0 && buffer.Length + para.Length + 2 > effectiveMax)
                    {
                        Flush();
                    }

                    if (buffer.Length > 0) buffer.Append("\n\n");
                    buffer.Append(para);
                }
                else
                {
                    if (buffer.Length > 0) Flush();
                    for (var offset = 0; offset < para.Length; offset += effectiveMax)
                    {
                        var len = Math.Min(effectiveMax, para.Length - offset);
                        buffer.Append(para.AsSpan(offset, len));
                        Flush();
                    }
                }
            }
        }

        if (buffer.Length > 0)
        {
            Flush();
        }

        return results;
    }
}
