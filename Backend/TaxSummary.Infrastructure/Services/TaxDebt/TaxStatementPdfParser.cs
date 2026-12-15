using System.Text;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.TaxDebt;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace TaxSummary.Infrastructure.Services.TaxDebt;

/// <summary>
/// Parses Iranian Tax Organization (tax.gov.ir) "صورت حساب مؤدی" PDF documents (e.g., TAC.SL16)
/// using X-coordinate column bands and row-number Y-anchors across multi-page tables.
/// Automatically handles visual-RTL vs logical-order Persian glyph streams.
/// </summary>
public class TaxStatementPdfParser
{
    private enum PdfCol
    {
        RowNum,
        Date,
        DebtType,
        Period,
        Year,
        Branch,
        Debit,
        Credit,
        Balance,
        Origin,
        SettleMark,
        FinalityMark,
        TaxRef
    }

    // Fallback X-bounds matching standard TAC.SL16 landscape layout
    private static readonly (PdfCol Col, double MinX, double MaxX)[] DefaultColumnBands =
    {
        (PdfCol.TaxRef, 0, 76),
        (PdfCol.FinalityMark, 76, 123),
        (PdfCol.SettleMark, 123, 155),
        (PdfCol.Origin, 155, 236),
        (PdfCol.Balance, 236, 330),
        (PdfCol.Credit, 330, 415),
        (PdfCol.Debit, 415, 482),
        (PdfCol.Branch, 482, 562),
        (PdfCol.Year, 562, 591),
        (PdfCol.Period, 591, 626),
        (PdfCol.DebtType, 626, 742),
        (PdfCol.Date, 742, 798),
        (PdfCol.RowNum, 798, 900)
    };

    private static readonly string[] VisualRtlMarkers =
    {
        "تایلام", "یدؤم", "راکهدب", "راکناتسب", "فيدر", "فی در", "یلب", "هرامش"
    };

    public async Task<ParsedStatementResult> ParseAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        var list = await ParseGroupedAsync(stream, fileName, splitByTaxpayer: false, ct);
        return list[0];
    }

    public async Task<List<ParsedStatementResult>> ParseGroupedAsync(
        Stream stream,
        string fileName,
        bool splitByTaxpayer = true,
        CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        if (stream.CanSeek) stream.Position = 0;
        await stream.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        if (bytes.Length < 5 || bytes[0] != 0x25 || bytes[1] != 0x50 || bytes[2] != 0x44 || bytes[3] != 0x46)
            throw new InvalidOperationException("محتوای فایل بارگذاری‌شده فاقد ساختار استاندارد PDF می‌باشد.");

        return ParseMultiBytes(bytes, splitByTaxpayer);
    }

    public ParsedStatementResult ParseBytes(byte[] pdfBytes) => ParseMultiBytes(pdfBytes, splitByTaxpayer: false)[0];

    public List<ParsedStatementResult> ParseMultiBytes(byte[] pdfBytes, bool splitByTaxpayer = true)
    {
        using var document = PdfDocument.Open(pdfBytes);
        if (document.NumberOfPages == 0)
            throw new InvalidOperationException("فایل PDF فاقد صفحه است.");

        var page1 = document.GetPage(1);
        var page1Words = page1.GetWords().ToList();

        bool reverseVisualRtl = DetectVisualRtlOrder(page1Words);

        var currentMeta = ExtractMetadata(page1Words, reverseVisualRtl);
        var columnBands = DetectColumnBands(page1Words, reverseVisualRtl) ?? DefaultColumnBands.ToList();
        double? currentHeaderBottomY = DetectHeaderBottomY(page1Words, reverseVisualRtl);

        var results = new List<ParsedStatementResult>();
        var entries = new List<TaxStatementEntryDto>();
        var warnings = new List<string>();
        int order = 1;

        for (int p = 1; p <= document.NumberOfPages; p++)
        {
            var page = p == 1 ? page1 : document.GetPage(p);
            var words = p == 1 ? page1Words : page.GetWords().ToList();
            if (words.Count == 0) continue;

            double? pageHeaderBottomY = null;
            if (p > 1 && splitByTaxpayer)
            {
                var pageMeta = ExtractMetadata(words, reverseVisualRtl);
                if (!string.IsNullOrWhiteSpace(pageMeta.NationalId) &&
                    !string.Equals(pageMeta.NationalId, currentMeta.NationalId, StringComparison.Ordinal))
                {
                    if (entries.Count > 0)
                    {
                        results.Add(new ParsedStatementResult(
                            TaxpayerName: currentMeta.TaxpayerName ?? "پرونده مؤدی (PDF)",
                            NationalId: currentMeta.NationalId,
                            EconomicCode: currentMeta.EconomicCode,
                            TaxSource: currentMeta.TaxSource,
                            TaxOffice: currentMeta.TaxOffice,
                            Entries: entries,
                            Warnings: warnings));
                        entries = new List<TaxStatementEntryDto>();
                        warnings = new List<string>();
                        order = 1;
                    }
                    currentMeta = pageMeta;
                    columnBands = DetectColumnBands(words, reverseVisualRtl) ?? columnBands;
                    pageHeaderBottomY = DetectHeaderBottomY(words, reverseVisualRtl);
                }
            }

            double topCutoffY = p == 1
                ? (currentHeaderBottomY ?? (page.Height * 0.48)) + 2.0
                : (pageHeaderBottomY.HasValue ? pageHeaderBottomY.Value + 2.0 : page.Height - 40.0);
            double bottomCutoffY = DetectFooterTopY(words, page.Height, reverseVisualRtl);

            var tableWords = words
                .Where(w => w.BoundingBox.Bottom <= topCutoffY && w.BoundingBox.Top >= bottomCutoffY)
                .ToList();

            if (tableWords.Count == 0) continue;

            var rowNumBand = columnBands.First(b => b.Col == PdfCol.RowNum);
            var rowAnchors = tableWords
                .Where(w =>
                {
                    var cx = (w.BoundingBox.Left + w.BoundingBox.Right) / 2.0;
                    if (cx < rowNumBand.MinX || cx > rowNumBand.MaxX) return false;
                    var clean = TaxDebtCalculationEngine.ToEnglishDigits(w.Text).Trim();
                    return int.TryParse(clean, out var num) && num > 0 && num < 100000;
                })
                .OrderByDescending(w => w.BoundingBox.Bottom)
                .ToList();

            var uniqueAnchors = new List<Word>();
            foreach (var a in rowAnchors)
            {
                if (uniqueAnchors.Count == 0 || Math.Abs(uniqueAnchors[^1].BoundingBox.Bottom - a.BoundingBox.Bottom) > 6.0)
                    uniqueAnchors.Add(a);
            }

            if (uniqueAnchors.Count == 0) continue;

            for (int rIdx = 0; rIdx < uniqueAnchors.Count; rIdx++)
            {
                var anchor = uniqueAnchors[rIdx];
                double rowTopY = rIdx == 0
                    ? Math.Min(topCutoffY, anchor.BoundingBox.Top + 14.0)
                    : (uniqueAnchors[rIdx - 1].BoundingBox.Bottom + anchor.BoundingBox.Top) / 2.0;
                double rowBottomY = rIdx == uniqueAnchors.Count - 1
                    ? Math.Max(bottomCutoffY, anchor.BoundingBox.Bottom - 20.0)
                    : (anchor.BoundingBox.Bottom + uniqueAnchors[rIdx + 1].BoundingBox.Top) / 2.0;

                var rowWords = tableWords
                    .Where(w =>
                    {
                        var cy = (w.BoundingBox.Bottom + w.BoundingBox.Top) / 2.0;
                        return cy <= rowTopY && cy >= rowBottomY;
                    })
                    .ToList();

                var entry = BuildEntryFromRowWords(rowWords, columnBands, order, reverseVisualRtl);
                if (entry != null)
                {
                    entry.RowNationalId = currentMeta.NationalId;
                    entry.RowTaxpayerName = currentMeta.TaxpayerName;
                    entry.RowTaxSource = currentMeta.TaxSource;
                    entries.Add(entry);
                    order++;
                }
            }
        }

        if (entries.Count > 0)
        {
            results.Add(new ParsedStatementResult(
                TaxpayerName: currentMeta.TaxpayerName ?? "پرونده مؤدی (PDF)",
                NationalId: currentMeta.NationalId,
                EconomicCode: currentMeta.EconomicCode,
                TaxSource: currentMeta.TaxSource,
                TaxOffice: currentMeta.TaxOffice,
                Entries: entries,
                Warnings: warnings));
        }

        if (results.Count == 0)
            throw new InvalidOperationException("هیچ ردیف جدولی معتبر از فایل PDF استخراج نشد. لطفاً از استاندارد بودن فایل «صورت حساب مؤدی» اطمینان حاصل کنید.");

        return results;
    }

    private static bool DetectVisualRtlOrder(List<Word> words)
    {
        int markerHits = 0;
        foreach (var w in words)
        {
            var t = w.Text.Normalize(NormalizationForm.FormKC);
            if (VisualRtlMarkers.Any(m => t.Contains(m, StringComparison.Ordinal)))
                markerHits++;
        }
        return markerHits >= 2;
    }

    private static TaxStatementEntryDto? BuildEntryFromRowWords(
        List<Word> rowWords,
        List<(PdfCol Col, double MinX, double MaxX)> bands,
        int order,
        bool reverseVisualRtl)
    {
        var cells = new Dictionary<PdfCol, List<Word>>();
        foreach (PdfCol col in Enum.GetValues<PdfCol>())
            cells[col] = new List<Word>();

        foreach (var w in rowWords)
        {
            var cx = (w.BoundingBox.Left + w.BoundingBox.Right) / 2.0;
            foreach (var b in bands)
            {
                if (cx >= b.MinX && cx < b.MaxX)
                {
                    cells[b.Col].Add(w);
                    break;
                }
            }
        }

        string JoinRtl(List<Word> ws)
        {
            if (ws.Count == 0) return string.Empty;
            var lines = new List<List<Word>>();
            foreach (var w in ws.OrderByDescending(x => x.BoundingBox.Bottom))
            {
                var lastLine = lines.LastOrDefault();
                if (lastLine == null || Math.Abs(lastLine[0].BoundingBox.Bottom - w.BoundingBox.Bottom) > 6.0)
                    lines.Add(new List<Word> { w });
                else
                    lastLine.Add(w);
            }

            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                if (sb.Length > 0) sb.Append(' ');
                var ordered = line.OrderByDescending(x => x.BoundingBox.Right)
                    .Select(x => NormalizePdfWord(x.Text, reverseVisualRtl));
                sb.Append(string.Join(" ", ordered));
            }
            return TaxDebtCalculationEngine.Norm(sb.ToString());
        }

        static string JoinLtrNumber(List<Word> ws)
        {
            if (ws.Count == 0) return string.Empty;
            var ordered = ws.OrderBy(x => x.BoundingBox.Left)
                .Select(x => TaxDebtCalculationEngine.ToEnglishDigits(x.Text));
            return string.Join("", ordered).Trim();
        }

        var debitVal = TaxDebtCalculationEngine.ParseNum(JoinLtrNumber(cells[PdfCol.Debit]));
        var creditVal = TaxDebtCalculationEngine.ParseNum(JoinLtrNumber(cells[PdfCol.Credit]));
        var balanceVal = TaxDebtCalculationEngine.ParseNum(JoinLtrNumber(cells[PdfCol.Balance]));

        decimal amount;
        string dir;
        if (debitVal > 0m && creditVal == 0m)
        {
            amount = debitVal;
            dir = "debit";
        }
        else if (creditVal > 0m)
        {
            amount = creditVal;
            dir = "credit";
        }
        else if (balanceVal != 0m)
        {
            amount = Math.Abs(balanceVal);
            dir = balanceVal < 0m ? "debit" : "credit";
        }
        else
        {
            return null;
        }

        var dateRaw = JoinLtrNumber(cells[PdfCol.Date]);
        var dateMatch = Regex.Match(dateRaw, @"(1[2345]\d{2}/\d{1,2}/\d{1,2})");
        var dateStr = dateMatch.Success ? dateMatch.Groups[1].Value : "-";

        // Year: extract digits strictly within Year band (ignoring overflowing Persian/English text from adjacent columns)
        var yearDigits = string.Concat(cells[PdfCol.Year]
            .SelectMany(w => w.Letters)
            .Where(l =>
            {
                var cx = (l.GlyphRectangle.Left + l.GlyphRectangle.Right) / 2.0;
                var yBand = bands.First(b => b.Col == PdfCol.Year);
                return cx >= yBand.MinX && cx < yBand.MaxX && l.Value.Length > 0 && char.IsDigit(TaxDebtCalculationEngine.ToEnglishDigits(l.Value)[0]);
            })
            .OrderBy(l => l.GlyphRectangle.Left)
            .Select(l => TaxDebtCalculationEngine.ToEnglishDigits(l.Value)));
        var yearMatch = Regex.Match(yearDigits, @"(1[2345]\d{2})");
        var year = yearMatch.Success ? yearMatch.Groups[1].Value : "-";

        // Period: prefer digits tightly centered in the Period column (avoids picking up '169' from 'ماده 169')
        var pBand = bands.First(b => b.Col == PdfCol.Period);
        var pCenter = (pBand.MinX + pBand.MaxX) / 2.0;
        var periodDigits = string.Concat(cells[PdfCol.Period]
            .SelectMany(w => w.Letters)
            .Where(l =>
            {
                var cx = (l.GlyphRectangle.Left + l.GlyphRectangle.Right) / 2.0;
                return Math.Abs(cx - pCenter) <= 10.0 && l.Value.Length > 0 && char.IsDigit(TaxDebtCalculationEngine.ToEnglishDigits(l.Value)[0]);
            })
            .OrderBy(l => l.GlyphRectangle.Left)
            .Select(l => TaxDebtCalculationEngine.ToEnglishDigits(l.Value)));
        if (string.IsNullOrEmpty(periodDigits))
        {
            var rawPeriodCombined = JoinLtrNumber(cells[PdfCol.Period]);
            var pm = Regex.Match(rawPeriodCombined, @"(\d{1,2})");
            periodDigits = pm.Success ? pm.Groups[1].Value : "-";
        }
        var period = string.IsNullOrEmpty(periodDigits) ? "-" : periodDigits;

        var debtType = JoinRtl(cells[PdfCol.DebtType]);
        if (debtType.Contains("مستقیم: جریمه درخصوص", StringComparison.Ordinal) ||
            debtType.Contains("جریمه درخصوص", StringComparison.Ordinal))
        {
            debtType = "قانون مالیاتهای مستقیم: جریمه درخصوص ماده 169 اصلاحی";
        }

        var branch = JoinRtl(cells[PdfCol.Branch]);
        if (branch.StartsWith("ستایی ", StringComparison.Ordinal) || branch == "ستایی")
            branch = "رو" + branch;
        else if (branch.StartsWith("وستایی ", StringComparison.Ordinal) || branch == "وستایی")
            branch = "ر" + branch;
        if (branch.EndsWith(" کارو", StringComparison.Ordinal))
            branch += "ن";
        var origin = JoinRtl(cells[PdfCol.Origin]);
        var settleMark = JoinRtl(cells[PdfCol.SettleMark]);
        var finalityMark = JoinRtl(cells[PdfCol.FinalityMark]);
        var taxRef = JoinRtl(cells[PdfCol.TaxRef]);

        var txnType = !string.IsNullOrWhiteSpace(origin)
            ? origin
            : (debtType.Contains("جریمه", StringComparison.Ordinal) ? "جریمه دیرکرد" : "-");

        var descParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(taxRef)) descParts.Add(taxRef);
        if (!string.IsNullOrWhiteSpace(finalityMark)) descParts.Add($"قطعی: {finalityMark}");
        var desc = descParts.Count > 0 ? string.Join(" | ", descParts) : "-";

        return new TaxStatementEntryDto
        {
            RowOrder = order,
            DebtType = string.IsNullOrWhiteSpace(debtType) ? "-" : debtType,
            TxnType = txnType,
            Year = string.IsNullOrWhiteSpace(year) ? "-" : year,
            Period = string.IsNullOrWhiteSpace(period) ? "-" : period,
            Desc = desc,
            Entity = string.IsNullOrWhiteSpace(branch) ? "-" : branch,
            TxnId = JoinLtrNumber(cells[PdfCol.RowNum]),
            ValueDate = dateStr,
            ApplyDate = dateStr,
            SettleMark = string.IsNullOrWhiteSpace(settleMark) ? "-" : settleMark,
            SettleDate = "-",
            Dir = dir,
            Amount = amount,
            Debit = dir == "debit" ? amount : 0m,
            Credit = dir == "credit" ? amount : 0m
        };
    }

    private static bool IsRtlChar(char c) =>
        (c >= '\u0600' && c <= '\u06FF') ||
        (c >= '\u0750' && c <= '\u077F') ||
        (c >= '\uFB50' && c <= '\uFDFF') ||
        (c >= '\uFE70' && c <= '\uFEFF');

    private static string NormalizePdfWord(string raw, bool reverseVisualRtl)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        var kc = raw.Normalize(NormalizationForm.FormKC);
        if (!reverseVisualRtl || !kc.Any(IsRtlChar))
            return TaxDebtCalculationEngine.Norm(kc);

        // Split into LTR runs (digits/Latin) vs RTL/punctuation runs, reverse run order,
        // and reverse characters inside non-LTR runs (mirroring parentheses).
        var runs = new List<(bool IsLtr, string Text)>();
        var current = new StringBuilder();
        bool? currentIsLtr = null;

        static bool IsLtrChar(char c) => char.IsAsciiDigit(c) || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

        foreach (var ch in kc)
        {
            bool ltr = IsLtrChar(ch);
            if (currentIsLtr == null || currentIsLtr == ltr)
            {
                current.Append(ch);
                currentIsLtr = ltr;
            }
            else
            {
                runs.Add((currentIsLtr.Value, current.ToString()));
                current.Clear();
                current.Append(ch);
                currentIsLtr = ltr;
            }
        }
        if (current.Length > 0 && currentIsLtr.HasValue)
            runs.Add((currentIsLtr.Value, current.ToString()));

        runs.Reverse();
        var sb = new StringBuilder(kc.Length);
        foreach (var (isLtr, text) in runs)
        {
            if (isLtr)
            {
                sb.Append(text);
            }
            else
            {
                for (int i = text.Length - 1; i >= 0; i--)
                {
                    char c = text[i];
                    sb.Append(c switch
                    {
                        '(' => ')',
                        ')' => '(',
                        '[' => ']',
                        ']' => '[',
                        _ => c
                    });
                }
            }
        }

        return TaxDebtCalculationEngine.Norm(sb.ToString());
    }

    private static (string? TaxpayerName, string? NationalId, string? EconomicCode, string? TaxSource, string? TaxOffice) ExtractMetadata(
        List<Word> page1Words,
        bool reverseVisualRtl)
    {
        var groups = new List<List<Word>>();
        foreach (var w in page1Words.OrderByDescending(w => w.BoundingBox.Bottom))
        {
            var last = groups.LastOrDefault();
            if (last == null || Math.Abs(last[0].BoundingBox.Bottom - w.BoundingBox.Bottom) > 6.0)
                groups.Add(new List<Word> { w });
            else
                last.Add(w);
        }

        var lines = groups.Select(g =>
            TaxDebtCalculationEngine.Norm(string.Join(" ",
                g.OrderByDescending(w => w.BoundingBox.Right).Select(w => NormalizePdfWord(w.Text, reverseVisualRtl))))
        ).ToList();

        string? taxpayerName = null;
        string? nationalId = null;
        string? economicCode = null;
        string? taxSource = null;
        string? taxOffice = null;

        foreach (var line in lines)
        {
            var enLine = TaxDebtCalculationEngine.ToEnglishDigits(line);

            if (taxpayerName == null && (line.Contains("نام شخص حقوقی") || line.Contains("نام تجاری")))
            {
                var m = Regex.Match(line, @"(?:نام شخص حقوقی\s*/?\s*نام و نام خانوادگی|نام تجاری\s*/?\s*شهرت کسبی)\s*[:：]?\s*(.+)$");
                if (m.Success)
                {
                    var val = m.Groups[1].Value.Trim(':', '：', ' ', '—', '-');
                    if (!string.IsNullOrWhiteSpace(val)) taxpayerName = val;
                }
            }

            if (nationalId == null && (line.Contains("شناسه ملی") || line.Contains("شماره ملی")))
            {
                var m = Regex.Match(enLine, @"(\d{10,11})");
                if (m.Success) nationalId = m.Groups[1].Value;
            }

            if (economicCode == null && line.Contains("کد اقتصادی"))
            {
                var m = Regex.Match(enLine, @"کد اقتصادی\s*[:：]?\s*(\d{10,14})");
                if (m.Success) economicCode = m.Groups[1].Value;
            }

            if (taxSource == null && line.Contains("نام منبع"))
            {
                var val = Regex.Replace(line, @"[:：]?\s*نام منبع\s*[:：]?", string.Empty).Trim(':', '：', ' ');
                if (!string.IsNullOrWhiteSpace(val)) taxSource = val;
            }

            if (taxOffice == null && line.Contains("اداره امور مالیاتی") && !line.Contains("خیابان"))
            {
                var val = Regex.Replace(line, @"اداره امور مالیاتی\s*[:：]?", string.Empty).Trim(':', '：', ' ');
                if (!string.IsNullOrWhiteSpace(val) && !val.Contains("تاریخ"))
                    taxOffice = val;
            }
        }

        return (taxpayerName, nationalId, economicCode, taxSource, taxOffice);
    }

    private static double? DetectHeaderBottomY(List<Word> words, bool reverseVisualRtl)
    {
        var headerTokens = words
            .Where(w =>
            {
                var n = NormalizePdfWord(w.Text, reverseVisualRtl);
                return n is "رديف" or "ردیف" or "بدهکار" or "بستانکار";
            })
            .ToList();

        if (headerTokens.Count == 0) return null;
        return headerTokens.Min(w => w.BoundingBox.Bottom) - 14.0;
    }

    private static double DetectFooterTopY(List<Word> words, double pageHeight, bool reverseVisualRtl)
    {
        var footerTokens = words
            .Where(w =>
            {
                var t = NormalizePdfWord(w.Text, reverseVisualRtl);
                return t.Contains("TAX.gov.ir", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("TAC.SL", StringComparison.OrdinalIgnoreCase)
                    || t.Contains("گیرنده")
                    || t.Contains("تهیه");
            })
            .Where(w => w.BoundingBox.Top < pageHeight * 0.35)
            .ToList();

        if (footerTokens.Count == 0) return 35.0;
        return footerTokens.Max(w => w.BoundingBox.Top) + 2.0;
    }

    private static List<(PdfCol Col, double MinX, double MaxX)>? DetectColumnBands(List<Word> page1Words, bool reverseVisualRtl)
    {
        var rowNumHdr = page1Words.FirstOrDefault(w => NormalizePdfWord(w.Text, reverseVisualRtl) is "رديف" or "ردیف");
        if (rowNumHdr == null) return null;

        var hdrY = rowNumHdr.BoundingBox.Bottom;
        var hdrWords = page1Words
            .Where(w => Math.Abs(w.BoundingBox.Bottom - hdrY) < 22.0)
            .ToList();

        double? CenterOf(params string[] keywords)
        {
            var matched = hdrWords
                .Where(w =>
                {
                    var norm = NormalizePdfWord(w.Text, reverseVisualRtl);
                    return keywords.Any(k => norm.Contains(k, StringComparison.Ordinal));
                })
                .ToList();
            if (matched.Count == 0) return null;
            return (matched.Min(w => w.BoundingBox.Left) + matched.Max(w => w.BoundingBox.Right)) / 2.0;
        }

        var centers = new List<(PdfCol Col, double? X)>
        {
            (PdfCol.TaxRef, CenterOf("مرجع", "ماليات", "مالیات")),
            (PdfCol.FinalityMark, CenterOf("قطعی")),
            (PdfCol.SettleMark, CenterOf("تسویه")),
            (PdfCol.Origin, CenterOf("منشاء")),
            (PdfCol.Balance, CenterOf("مانده")),
            (PdfCol.Credit, CenterOf("بستانکار")),
            (PdfCol.Debit, CenterOf("بدهکار")),
            (PdfCol.Branch, CenterOf("شعبه")),
            (PdfCol.Year, CenterOf("سال")),
            (PdfCol.Period, CenterOf("دوره")),
            (PdfCol.DebtType, CenterOf("بدهی")),
            (PdfCol.Date, CenterOf("تاریخ")),
            (PdfCol.RowNum, (rowNumHdr.BoundingBox.Left + rowNumHdr.BoundingBox.Right) / 2.0)
        };

        if (centers.Any(c => !c.X.HasValue)) return null;

        var ordered = centers.Select(c => (c.Col, X: c.X!.Value)).OrderBy(c => c.X).ToList();
        var bands = new List<(PdfCol Col, double MinX, double MaxX)>(ordered.Count);

        for (int i = 0; i < ordered.Count; i++)
        {
            double minX = i == 0 ? 0 : (ordered[i - 1].X + ordered[i].X) / 2.0;
            double maxX = i == ordered.Count - 1 ? 1000 : (ordered[i].X + ordered[i + 1].X) / 2.0;
            bands.Add((ordered[i].Col, minX, maxX));
        }

        return bands;
    }
}
