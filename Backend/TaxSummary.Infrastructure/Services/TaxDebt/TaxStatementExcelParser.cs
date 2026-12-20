using System.Text;
using System.Text.RegularExpressions;
using MiniExcelLibs;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.TaxDebt;

namespace TaxSummary.Infrastructure.Services.TaxDebt;

public sealed record ParsedStatementResult(
    string TaxpayerName,
    string? NationalId,
    string? EconomicCode,
    string? TaxSource,
    string? TaxOffice,
    List<TaxStatementEntryDto> Entries,
    List<string> Warnings);

public class TaxStatementExcelParser
{
    public async Task<ParsedStatementResult> ParseAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        var grouped = await ParseGroupedAsync(stream, fileName, splitByTaxpayer: false, ct);
        return grouped[0];
    }

    public async Task<List<ParsedStatementResult>> ParseGroupedAsync(
        Stream stream,
        string fileName,
        bool splitByTaxpayer = true,
        CancellationToken ct = default)
    {
        Stream workStream = stream;
        MemoryStream? ownedMs = null;
        if (!stream.CanSeek)
        {
            ownedMs = new MemoryStream();
            await stream.CopyToAsync(ownedMs, ct);
            ownedMs.Position = 0;
            workStream = ownedMs;
        }
        else
        {
            workStream.Position = 0;
        }

        try
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();

            if (ext == ".csv")
            {
                using var reader = new StreamReader(workStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var text = await reader.ReadToEndAsync(ct);
                var csvRows = ParseCsv(text);
                return MapRowsToResults(csvRows, splitByTaxpayer);
            }

            if (ext == ".xlsx")
            {
                var xlsxRows = StreamXlsxRows(workStream);
                return MapRowsToResults(xlsxRows, splitByTaxpayer);
            }

            throw new InvalidOperationException("فرمت فایل اکسل/CSV پشتیبانی نمی‌شود. صرفاً فایل‌های xlsx و csv مجاز هستند.");
        }
        finally
        {
            if (ownedMs != null)
                await ownedMs.DisposeAsync();
        }
    }

    private static IEnumerable<object?[]> StreamXlsxRows(Stream stream)
    {
        stream.Position = 0;
        var sheets = MiniExcel.GetSheetNames(stream).ToList();
        if (sheets.Count == 0)
            throw new InvalidOperationException("هیچ برگه کاری (Worksheet) در فایل اکسل یافت نشد.");

        stream.Position = 0;
        foreach (var rowObj in stream.Query(sheetName: sheets[0], useHeaderRow: false))
        {
            if (rowObj is not IDictionary<string, object> dict) continue;
            var arr = new object?[dict.Count];
            int idx = 0;
            foreach (var kv in dict)
            {
                arr[idx++] = kv.Value;
            }
            yield return arr;
        }
    }

    private static IEnumerable<object?[]> ParseCsv(string text)
    {
        var row = new List<object?>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cell.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',' || c == '\t' || c == ';')
                {
                    row.Add(cell.ToString());
                    cell.Clear();
                }
                else if (c == '\n')
                {
                    row.Add(cell.ToString());
                    yield return row.ToArray();
                    row = new List<object?>();
                    cell.Clear();
                }
                else if (c != '\r')
                {
                    cell.Append(c);
                }
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            yield return row.ToArray();
        }
    }

    private static bool IsHeaderRow(List<string> normRow)
    {
        var hasDebtType = normRow.Contains("نوع بدهی") || normRow.Contains("نگاشت نوع بدهی");
        var hasAmount = normRow.Contains("مبلغ") ||
                        normRow.Contains("مبلغ قابل پرداخت") ||
                        normRow.Contains("بدهکار") ||
                        normRow.Contains("بدهکار (ریال)");
        return hasDebtType && hasAmount;
    }

    private static List<ParsedStatementResult> MapRowsToResults(IEnumerable<object?[]> rowStream, bool splitByTaxpayer)
    {
        using var enumerator = rowStream.GetEnumerator();
        if (!enumerator.MoveNext())
            throw new InvalidOperationException("فایل بارگذاری‌شده خالی است.");

        // Buffer up to 25 initial rows to detect the header row without loading the entire workbook.
        var headBuffer = new List<object?[]> { enumerator.Current };
        int headerIdx = -1;

        var firstNorm = headBuffer[0].Select(v => TaxDebtCalculationEngine.Norm(v?.ToString())).ToList();
        if (IsHeaderRow(firstNorm))
        {
            headerIdx = 0;
        }
        else
        {
            while (headBuffer.Count < 25 && enumerator.MoveNext())
            {
                var r = enumerator.Current;
                headBuffer.Add(r);
                var normRow = r.Select(v => TaxDebtCalculationEngine.Norm(v?.ToString())).ToList();
                if (IsHeaderRow(normRow))
                {
                    headerIdx = headBuffer.Count - 1;
                    break;
                }
            }
        }

        if (headerIdx < 0)
            headerIdx = 0;

        var hdr = headBuffer[headerIdx].Select(v => TaxDebtCalculationEngine.Norm(v?.ToString())).ToList();
        int FindCol(params string[] names)
        {
            foreach (var n in names)
            {
                var idx = hdr.IndexOf(TaxDebtCalculationEngine.Norm(n));
                if (idx >= 0) return idx;
            }
            return -1;
        }

        // Prioritize Persian mapped label columns ("نگاشت ...") over raw English code columns.
        int cDebtType = FindCol("نگاشت نوع بدهی", "نوع بدهی");
        int cTxnType = FindCol("نگاشت نوع تراکنش", "نوع تراکنش", "منشاء");
        int cYear = FindCol("سال مالیاتی", "سال عملکرد", "سال");
        int cPeriod = FindCol("دوره زمانی", "دوره");
        int cDesc = FindCol("شرح پرداخت", "مرجع مالیات", "توضیحات", "توضیح");
        int cEntity = FindCol("موجودیت", "نگاشت موجودیت تراکنش", "شعبه", "موجودیت تراکنش", "کد شعبه");
        int cTxnId = FindCol("شناسه تراکنش");
        int cDir = FindCol(
            "شاخص بدهکاری/بستانکاری",
            "شاخص بدهکاری / بستانکاری",
            "نگاشت بدهکاری یا بستانکاری",
            "بدهکاری یا بستانکاری",
            "ماهیت");
        int cAmount = FindCol("مبلغ", "مبلغ قابل پرداخت");
        int cDebitCol = FindCol("بدهکار", "بدهکار (ریال)");
        int cCreditCol = FindCol("بستانکار", "بستانکار (ریال)");
        int cValueDate = FindCol("تاریخ ارزش", "تاریخ");
        int cApplyDate = FindCol("تاریخ اعمال");
        int cSettleMark = FindCol("نشان تسویه", "نگاشت فلگ تسویه", "فلگ تسویه");
        int cSettleDate = FindCol("تاریخ تسویه");
        int cNationalId = FindCol(
            "شناسه ملی",
            "شماره ملی",
            "کد ملی",
            "شناسه ملی/شماره ملی",
            "تین سنیم مودی",
            "کد/شناسه ملی",
            "NationalId",
            "TaxpayerId");
        int cEntityId = FindCol("شناسه موجودیت");
        int cTaxpayerName = FindCol("نام مؤدی", "نام مودی", "نام کامل", "نام شرکت", "نام شخص حقوقی", "TaxpayerName", "CompanyName");
        int cTaxSource = FindCol("منبع مالیاتی", "نگاشت منبع مالیات", "نام منبع", "منبع مالیات", "منبع", "TaxSource", "SourceName");
        int cTaxOffice = FindCol("نام اداره امور سنیم", "نگاشت اداره تراکنش", "اداره امور مالیاتی");

        if (cAmount < 0 && cDebitCol < 0 && cCreditCol < 0)
            throw new InvalidOperationException("ستون «مبلغ» / «مبلغ قابل پرداخت» (یا ستون‌های «بدهکار»/«بستانکار») در فایل پیدا نشد.");

        static object? GetRaw(object?[] r, int idx) =>
            idx >= 0 && idx < r.Length ? r[idx] : null;

        static string GetCell(object?[] r, int idx)
        {
            if (idx < 0 || idx >= r.Length || r[idx] == null) return "-";
            var s = r[idx]!.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(s) || string.Equals(s, "nan", StringComparison.OrdinalIgnoreCase))
                return "-";
            return s;
        }

        var entries = new List<TaxStatementEntryDto>();
        string? firstTaxOffice = null;
        int order = 1;

        void ProcessRow(object?[] r)
        {
            decimal amt = 0m;
            string dir = "debit";

            if (cAmount >= 0)
            {
                amt = cAmount < r.Length ? TaxDebtCalculationEngine.ParseNum(r[cAmount]) : 0m;
                if (amt == 0m) return;
                dir = TaxDebtCalculationEngine.NormalizeDirection(GetCell(r, cDir), amt);
            }
            else
            {
                var dr = cDebitCol >= 0 && cDebitCol < r.Length ? TaxDebtCalculationEngine.ParseNum(r[cDebitCol]) : 0m;
                var cr = cCreditCol >= 0 && cCreditCol < r.Length ? TaxDebtCalculationEngine.ParseNum(r[cCreditCol]) : 0m;
                if (dr == 0m && cr == 0m) return;
                if (dr > 0m)
                {
                    amt = dr;
                    dir = "debit";
                }
                else
                {
                    amt = cr;
                    dir = "credit";
                }
            }

            var effectiveDir = amt < 0 ? (dir == "debit" ? "credit" : "debit") : dir;
            var absAmt = Math.Abs(amt);
            var desc = GetCell(r, cDesc);

            // Resolve per-row NationalId from dedicated column, valid 10-11 digit EntityId, or Desc
            string? rowNid = null;
            if (cNationalId >= 0)
            {
                var rawNid = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cNationalId));
                var m = Regex.Match(rawNid, @"(\d{10,11})");
                if (m.Success) rowNid = m.Groups[1].Value;
                else if (rawNid != "-") rowNid = rawNid;
            }
            if (rowNid == null && cEntityId >= 0)
            {
                var rawEid = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cEntityId));
                var m = Regex.Match(rawEid, @"^(\d{10,11})$");
                if (m.Success) rowNid = m.Groups[1].Value;
            }
            if (rowNid == null && desc != "-")
            {
                var m = Regex.Match(TaxDebtCalculationEngine.ToEnglishDigits(desc), @"(\d{10,11})");
                if (m.Success) rowNid = m.Groups[1].Value;
            }

            var rowName = cTaxpayerName >= 0 ? GetCell(r, cTaxpayerName) : "-";
            var rowSource = cTaxSource >= 0 ? GetCell(r, cTaxSource) : "-";
            if (firstTaxOffice == null && cTaxOffice >= 0)
            {
                var office = GetCell(r, cTaxOffice);
                if (office != "-") firstTaxOffice = office;
            }

            entries.Add(new TaxStatementEntryDto
            {
                RowOrder = order++,
                DebtType = GetCell(r, cDebtType),
                TxnType = GetCell(r, cTxnType),
                Year = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cYear)),
                Period = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cPeriod)),
                Desc = desc,
                Entity = GetCell(r, cEntity),
                TxnId = GetCell(r, cTxnId),
                ValueDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetRaw(r, cValueDate)),
                ApplyDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetRaw(r, cApplyDate)),
                SettleMark = GetCell(r, cSettleMark),
                SettleDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetRaw(r, cSettleDate)),
                Dir = dir,
                Amount = amt,
                Debit = effectiveDir == "debit" ? absAmt : 0m,
                Credit = effectiveDir == "credit" ? absAmt : 0m,
                RowNationalId = rowNid,
                RowTaxpayerName = rowName == "-" ? null : rowName,
                RowTaxSource = rowSource == "-" ? null : rowSource
            });
        }

        // Process any data rows that were already buffered after headerIdx
        for (int i = headerIdx + 1; i < headBuffer.Count; i++)
            ProcessRow(headBuffer[i]);

        // Stream remaining rows directly from the enumerator
        while (enumerator.MoveNext())
            ProcessRow(enumerator.Current);

        if (entries.Count == 0)
            throw new InvalidOperationException("هیچ ردیف تراکنش معتبری در فایل یافت نشد.");

        static string? ResolveDominantSource(IEnumerable<TaxStatementEntryDto> list)
        {
            var top = list
                .Select(e => e.RowTaxSource)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .GroupBy(s => s!, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();
            return top?.Key;
        }

        var distinctNids = entries
            .Select(e => e.RowNationalId)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Only split if splitting is requested AND multiple distinct NationalIds exist in the file
        if (!splitByTaxpayer || distinctNids.Count <= 1)
        {
            var singleNid = distinctNids.FirstOrDefault();
            var singleName = entries.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                             ?? "پرونده مالیاتی بارگذاری‌شده";
            var singleSource = ResolveDominantSource(entries);
            if (singleNid != null)
            {
                foreach (var e in entries) e.RowNationalId ??= singleNid;
            }

            return new List<ParsedStatementResult>
            {
                new(
                    TaxpayerName: singleName,
                    NationalId: singleNid,
                    EconomicCode: null,
                    TaxSource: singleSource,
                    TaxOffice: firstTaxOffice,
                    Entries: entries,
                    Warnings: new List<string>())
            };
        }

        var buckets = new Dictionary<string, List<TaxStatementEntryDto>>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            var key = string.IsNullOrWhiteSpace(e.RowNationalId) ? "__UNASSIGNED__" : e.RowNationalId!;
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<TaxStatementEntryDto>();
                buckets[key] = list;
            }
            list.Add(e);
        }

        var results = new List<ParsedStatementResult>(buckets.Count);
        foreach (var (key, bucketEntries) in buckets)
        {
            int rOrder = 1;
            foreach (var be in bucketEntries) be.RowOrder = rOrder++;
            var nid = key == "__UNASSIGNED__" ? null : key;
            var name = bucketEntries.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                       ?? (nid != null ? $"پرونده مؤدی ({nid})" : "پرونده مالیاتی (بدون شناسه)");
            var src = ResolveDominantSource(bucketEntries);

            results.Add(new ParsedStatementResult(
                TaxpayerName: name,
                NationalId: nid,
                EconomicCode: null,
                TaxSource: src,
                TaxOffice: firstTaxOffice,
                Entries: bucketEntries,
                Warnings: new List<string>()));
        }

        return results;
    }
}
