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
            List<List<string>> aoa;
            var ext = Path.GetExtension(fileName).ToLowerInvariant();

            if (ext == ".csv")
            {
                using var reader = new StreamReader(workStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var text = await reader.ReadToEndAsync(ct);
                aoa = ParseCsv(text);
            }
            else if (ext == ".xlsx")
            {
                aoa = ReadXlsxAsArrayOfArrays(workStream);
            }
            else
            {
                throw new InvalidOperationException("فرمت فایل اکسل/CSV پشتیبانی نمی‌شود. صرفاً فایل‌های xlsx و csv مجاز هستند.");
            }

            return MapArrayToResults(aoa, splitByTaxpayer);
        }
        finally
        {
            if (ownedMs != null)
                await ownedMs.DisposeAsync();
        }
    }

    private static List<List<string>> ReadXlsxAsArrayOfArrays(Stream stream)
    {
        stream.Position = 0;
        var sheets = MiniExcel.GetSheetNames(stream).ToList();
        if (sheets.Count == 0)
            throw new InvalidOperationException("هیچ برگه کاری (Worksheet) در فایل اکسل یافت نشد.");

        stream.Position = 0;
        var rawRows = stream.Query(sheetName: sheets[0], useHeaderRow: false).ToList();
        var aoa = new List<List<string>>(rawRows.Count);

        foreach (var rowObj in rawRows)
        {
            if (rowObj is not IDictionary<string, object> dict) continue;
            var rowList = new List<string>(dict.Count);
            foreach (var kv in dict)
            {
                rowList.Add(kv.Value?.ToString()?.Trim() ?? string.Empty);
            }
            aoa.Add(rowList);
        }

        return aoa;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var aoa = new List<List<string>>();
        var row = new List<string>();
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
                    aoa.Add(row);
                    row = new List<string>();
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
            aoa.Add(row);
        }

        return aoa;
    }

    private static List<ParsedStatementResult> MapArrayToResults(List<List<string>> aoa, bool splitByTaxpayer)
    {
        if (aoa.Count == 0)
            throw new InvalidOperationException("فایل بارگذاری‌شده خالی است.");

        int headerIdx = 0;
        for (int i = 0; i < Math.Min(aoa.Count, 25); i++)
        {
            var normRow = aoa[i].Select(TaxDebtCalculationEngine.Norm).ToList();
            if (normRow.Contains("نوع بدهی") &&
                (normRow.Contains("مبلغ") || normRow.Contains("بدهکار") || normRow.Contains("بدهکار (ریال)")))
            {
                headerIdx = i;
                break;
            }
        }

        var hdr = aoa[headerIdx].Select(TaxDebtCalculationEngine.Norm).ToList();
        int FindCol(params string[] names)
        {
            foreach (var n in names)
            {
                var idx = hdr.IndexOf(TaxDebtCalculationEngine.Norm(n));
                if (idx >= 0) return idx;
            }
            return -1;
        }

        int cDebtType = FindCol("نوع بدهی");
        int cTxnType = FindCol("نوع تراکنش", "منشاء");
        int cYear = FindCol("سال مالیاتی", "سال");
        int cPeriod = FindCol("دوره زمانی", "دوره");
        int cDesc = FindCol("شرح پرداخت", "مرجع مالیات", "توضیحات");
        int cEntity = FindCol("موجودیت", "شعبه");
        int cTxnId = FindCol("شناسه تراکنش");
        int cDir = FindCol("شاخص بدهکاری/بستانکاری", "شاخص بدهکاری / بستانکاری", "ماهیت");
        int cAmount = FindCol("مبلغ");
        int cDebitCol = FindCol("بدهکار", "بدهکار (ریال)");
        int cCreditCol = FindCol("بستانکار", "بستانکار (ریال)");
        int cValueDate = FindCol("تاریخ ارزش", "تاریخ");
        int cApplyDate = FindCol("تاریخ اعمال");
        int cSettleMark = FindCol("نشان تسویه");
        int cSettleDate = FindCol("تاریخ تسویه");
        int cNationalId = FindCol("شناسه ملی", "شماره ملی", "کد ملی", "شناسه ملی/شماره ملی", "تین سنیم مودی", "کد/شناسه ملی", "NationalId", "TaxpayerId");
        int cEntityId = FindCol("شناسه موجودیت");
        int cTaxpayerName = FindCol("نام مؤدی", "نام مودی", "نام شرکت", "نام شخص حقوقی", "TaxpayerName", "CompanyName");
        int cTaxSource = FindCol("منبع مالیاتی", "نام منبع", "منبع", "TaxSource", "SourceName");

        if (cAmount < 0 && cDebitCol < 0 && cCreditCol < 0)
            throw new InvalidOperationException("ستون «مبلغ» (یا ستون‌های «بدهکار»/«بستانکار») در فایل پیدا نشد.");

        string GetCell(List<string> r, int idx) =>
            idx >= 0 && idx < r.Count && !string.IsNullOrWhiteSpace(r[idx]) && !string.Equals(r[idx].Trim(), "nan", StringComparison.OrdinalIgnoreCase)
                ? r[idx].Trim()
                : "-";

        var entries = new List<TaxStatementEntryDto>();
        int order = 1;

        for (int i = headerIdx + 1; i < aoa.Count; i++)
        {
            var r = aoa[i];
            decimal amt = 0m;
            string dir = "debit";

            if (cAmount >= 0)
            {
                amt = cAmount < r.Count ? TaxDebtCalculationEngine.ParseNum(r[cAmount]) : 0m;
                if (amt == 0m) continue;

                var dNorm = TaxDebtCalculationEngine.Norm(cDir >= 0 && cDir < r.Count ? r[cDir] : string.Empty);
                if (dNorm.Contains("بدهکار", StringComparison.Ordinal)) dir = "debit";
                else if (dNorm.Contains("بستانکار", StringComparison.Ordinal)) dir = "credit";
                else dir = amt >= 0 ? "debit" : "credit";
            }
            else
            {
                var dr = cDebitCol >= 0 && cDebitCol < r.Count ? TaxDebtCalculationEngine.ParseNum(r[cDebitCol]) : 0m;
                var cr = cCreditCol >= 0 && cCreditCol < r.Count ? TaxDebtCalculationEngine.ParseNum(r[cCreditCol]) : 0m;
                if (dr == 0m && cr == 0m) continue;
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
                ValueDate = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cValueDate)),
                ApplyDate = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cApplyDate)),
                SettleMark = GetCell(r, cSettleMark),
                SettleDate = TaxDebtCalculationEngine.ToEnglishDigits(GetCell(r, cSettleDate)),
                Dir = dir,
                Amount = amt,
                Debit = effectiveDir == "debit" ? absAmt : 0m,
                Credit = effectiveDir == "credit" ? absAmt : 0m,
                RowNationalId = rowNid,
                RowTaxpayerName = rowName == "-" ? null : rowName,
                RowTaxSource = rowSource == "-" ? null : rowSource
            });
        }

        if (entries.Count == 0)
            throw new InvalidOperationException("هیچ ردیف تراکنش معتبری در فایل یافت نشد.");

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
            var singleSource = entries.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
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
                    TaxOffice: null,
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
            var src = bucketEntries.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

            results.Add(new ParsedStatementResult(
                TaxpayerName: name,
                NationalId: nid,
                EconomicCode: null,
                TaxSource: src,
                TaxOffice: null,
                Entries: bucketEntries,
                Warnings: new List<string>()));
        }

        return results;
    }
}
