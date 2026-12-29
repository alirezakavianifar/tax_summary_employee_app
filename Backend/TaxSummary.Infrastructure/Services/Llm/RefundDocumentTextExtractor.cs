using System.Text;
using UglyToad.PdfPig;

namespace TaxSummary.Infrastructure.Services.Llm;

public sealed record DocumentTextExtractionResult(
    string Text,
    int PageCount,
    bool LooksScanned,
    string? Warning);

/// <summary>
/// Extracts bounded text from Tax Refund supporting PDF documents using PdfPig
/// for CPU-friendly local LLM metadata pre-fill. Never modifies or saves document data.
/// </summary>
public static class RefundDocumentTextExtractor
{
    public const int DefaultMaxPages = 5;
    public const int DefaultMaxChars = 6000;
    public const int MinMeaningfulChars = 30;

    public static DocumentTextExtractionResult ExtractFromStream(
        Stream pdfStream,
        int maxPages = DefaultMaxPages,
        int maxChars = DefaultMaxChars)
    {
        if (pdfStream == null)
        {
            return new DocumentTextExtractionResult(string.Empty, 0, true, "فایل PDF در دسترس نیست.");
        }

        try
        {
            using var buffer = new MemoryStream();
            pdfStream.CopyTo(buffer);
            buffer.Position = 0;

            using var document = PdfDocument.Open(buffer);
            var totalPages = document.NumberOfPages;
            var pagesToRead = Math.Min(totalPages, Math.Max(1, maxPages));
            var sb = new StringBuilder();

            for (var i = 1; i <= pagesToRead; i++)
            {
                var pageText = document.GetPage(i)?.Text;
                if (string.IsNullOrWhiteSpace(pageText))
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }

                sb.AppendLine($"--- صفحه {i} ---");
                sb.Append(pageText.Trim());

                if (sb.Length >= maxChars)
                {
                    break;
                }
            }

            var text = sb.ToString().Trim();
            if (text.Length > maxChars)
            {
                text = text[..maxChars];
            }

            var looksScanned = text.Length < MinMeaningfulChars;
            var warning = looksScanned
                ? "متن قابل استخراج در این فایل PDF یافت نشد (احتمالاً فایل اسکن‌شده یا تصویری است). OCR محلی در این سرور فعال نیست."
                : null;

            return new DocumentTextExtractionResult(text, totalPages, looksScanned, warning);
        }
        catch (Exception ex)
        {
            return new DocumentTextExtractionResult(
                string.Empty,
                0,
                true,
                $"خطا در خواندن ساختار فایل PDF: {ex.Message}");
        }
    }
}
