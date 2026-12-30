using System.Drawing;
using System.Globalization;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.TaxDebt;

namespace TaxSummary.Infrastructure.Services.TaxDebt;

/// <summary>
/// EPPlus 7 RTL multi-sheet Excel exporter for Tax Debt &amp; Statement Analysis.
/// Produces sheets matching main7.html: خلاصه تجمیعی، ریز تراکنش‌ها، جریمه دیرکرد، جریمه ماه‌به‌ماه.
/// </summary>
public class TaxDebtExcelExportService
{
    private static readonly Dictionary<string, string> FieldLabels = new(StringComparer.Ordinal)
    {
        ["debtType"] = "نوع بدهی",
        ["txnType"] = "نوع تراکنش",
        ["year"] = "سال مالیاتی",
        ["period"] = "دوره زمانی",
        ["desc"] = "شرح پرداخت",
        ["entity"] = "موجودیت"
    };

    public byte[] GenerateExcel(
        UpdateTaxStatementIdentityDto identity,
        string yearsSpan,
        List<TaxStatementEntryDto> allEntries,
        TaxStatementExportRequestDto request,
        TaxDebtCalculationEngine engine)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var package = new ExcelPackage();

        var scope = (request.ExportScope ?? "full").Trim().ToLowerInvariant();
        var todayShamsi = TaxDebtCalculationEngine.GetTodayJalali().Format();

        var meta = new List<(string Label, string Value)>
        {
            ("نام شرکت / مؤدی:", string.IsNullOrWhiteSpace(identity.TaxpayerName) ? "—" : identity.TaxpayerName),
            ("شناسه / شماره ملی:", string.IsNullOrWhiteSpace(identity.NationalId) ? "—" : identity.NationalId),
            ("منبع مالیاتی:", string.IsNullOrWhiteSpace(identity.TaxSource) ? "—" : identity.TaxSource),
            ("بازه سنوات پرونده:", string.IsNullOrWhiteSpace(yearsSpan) ? "—" : yearsSpan),
            ("تاریخ تهیه گزارش:", todayShamsi)
        };

        var penalties = engine.ComputePenalties(allEntries);

        if (scope == "penalty")
        {
            AddPenaltySheets(package, meta, penalties);
        }
        else if (scope == "allrows")
        {
            AddAllRowsSheet(package, meta, allEntries);
        }
        else
        {
            var groups = engine.BuildGroups(
                allEntries,
                request.GroupBy,
                request.YearFilter,
                request.Search,
                request.SortBy);

            var selectedSet = request.SelectedGroupKeys != null && request.SelectedGroupKeys.Count > 0
                ? new HashSet<string>(request.SelectedGroupKeys, StringComparer.Ordinal)
                : null;

            var chosen = selectedSet != null
                ? groups.Where(g => selectedSet.Contains(g.Key)).ToList()
                : groups;

            if (chosen.Count == 0) chosen = groups;

            AddSummarySheet(package, meta, chosen, request.GroupBy);
            AddDetailSheet(package, meta, chosen);
            if (penalties.Count > 0)
            {
                AddPenaltySheets(package, meta, penalties);
            }
        }

        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    private static void AddSummarySheet(
        ExcelPackage package,
        List<(string Label, string Value)> baseMeta,
        List<TaxDebtGroupSummaryDto> chosen,
        string groupBy)
    {
        var fields = (string.IsNullOrWhiteSpace(groupBy) ? "debtType" : groupBy).Split('+');
        var labels = fields.Select(f => FieldLabels.GetValueOrDefault(f, f)).ToList();

        var meta = new List<(string, string)>(baseMeta)
        {
            ("مبنای گروه‌بندی:", string.Join(" + ", labels))
        };

        var headers = new List<string> { "ردیف" };
        headers.AddRange(labels);
        headers.AddRange(new[]
        {
            "تعداد سند",
            "جمع بدهکاری (ریال)",
            "جمع بستانکاری (ریال)",
            "تهاتر شده (ریال)",
            "پرداختی تسویه‌شده (ریال)",
            "مانده خالص (ریال)",
            "آخرین پرداخت/اعمال"
        });

        var aligns = new List<string> { "center" };
        aligns.AddRange(fields.Select(_ => "text"));
        aligns.AddRange(new[] { "center", "num", "num", "num", "num", "num", "center" });

        var widths = new List<double> { 8 };
        widths.AddRange(fields.Select(_ => 36.0));
        widths.AddRange(new[] { 13.0, 22.0, 22.0, 22.0, 22.0, 22.0, 18.0 });

        decimal sD = 0, sC = 0, sN = 0, sOff = 0, sPay = 0;
        int sCnt = 0;
        string sLast = string.Empty;

        var rows = new List<object?[]>();
        for (int idx = 0; idx < chosen.Count; idx++)
        {
            var g = chosen[idx];
            sD += g.Debit; sC += g.Credit; sN += g.Net; sCnt += g.Count;
            sOff += g.CreditOffset; sPay += g.CreditPayment;
            if (string.CompareOrdinal(g.LastPaymentDate, sLast) > 0) sLast = g.LastPaymentDate;

            var nameParts = fields.Length == 1
                ? new[] { g.DisplayName }
                : g.DisplayName.Split(" / ");

            var r = new List<object?> { idx + 1 };
            for (int f = 0; f < fields.Length; f++)
                r.Add(f < nameParts.Length ? nameParts[f] : string.Empty);

            r.Add(g.Count);
            r.Add((long)Math.Ceiling(g.Debit));
            r.Add((long)Math.Ceiling(g.Credit));
            r.Add((long)Math.Ceiling(g.CreditOffset));
            r.Add((long)Math.Ceiling(g.CreditPayment));
            r.Add((long)Math.Ceiling(g.Net));
            r.Add(string.IsNullOrEmpty(g.LastPaymentDate) ? "—" : g.LastPaymentDate);
            rows.Add(r.ToArray());
        }

        var totalRow = new List<object?> { string.Empty, "جمع کل" };
        for (int f = 1; f < fields.Length; f++) totalRow.Add(string.Empty);
        totalRow.Add(sCnt);
        totalRow.Add((long)Math.Ceiling(sD));
        totalRow.Add((long)Math.Ceiling(sC));
        totalRow.Add((long)Math.Ceiling(sOff));
        totalRow.Add((long)Math.Ceiling(sPay));
        totalRow.Add((long)Math.Ceiling(sN));
        totalRow.Add(string.IsNullOrEmpty(sLast) ? "—" : sLast);

        BuildStyledSheet(
            package,
            "خلاصه تجمیعی",
            "گزارش تجمیعی صورت وضعیت بدهی مالیاتی",
            meta,
            headers,
            aligns,
            widths,
            rows,
            totalRow.ToArray());
    }

    private static void AddDetailSheet(
        ExcelPackage package,
        List<(string Label, string Value)> meta,
        List<TaxDebtGroupSummaryDto> chosen)
    {
        var headers = new List<string>
        {
            "ردیف", "گروه تجمیعی", "سال مالیاتی", "دوره", "نوع بدهی", "نوع تراکنش",
            "ماهیت", "دسته", "مبلغ (ریال)", "بدهکاری (ریال)", "بستانکاری (ریال)",
            "تاریخ ارزش", "تاریخ اعمال", "تاریخ تسویه", "شرح پرداخت"
        };
        var aligns = new List<string>
        {
            "center", "text", "center", "center", "text", "center",
            "center", "center", "num", "num", "num",
            "center", "center", "center", "text"
        };
        var widths = new List<double> { 8, 32, 12, 9, 34, 18, 12, 12, 21, 21, 21, 14, 14, 14, 44 };

        var rows = new List<object?[]>();
        int idx = 1;
        long tAmt = 0, tDr = 0, tCr = 0;

        foreach (var g in chosen)
        {
            foreach (var it in g.Items)
            {
                bool isCredit = it.Credit > 0;
                var cat = isCredit ? TaxDebtCalculationEngine.ClassifyCredit(it) : string.Empty;
                var catLabel = cat == "offset" ? "تهاتر" : cat == "payment" ? "پرداختی" : "—";

                var amt = (long)Math.Ceiling(it.Amount);
                var dr = (long)Math.Ceiling(it.Debit);
                var cr = (long)Math.Ceiling(it.Credit);
                tAmt += amt; tDr += dr; tCr += cr;

                rows.Add(new object?[]
                {
                    idx++,
                    g.DisplayName,
                    it.Year,
                    it.Period,
                    TaxDebtCalculationEngine.DisplayDebtType(it.DebtType),
                    it.TxnType,
                    it.Dir == "debit" ? "بدهکاری" : "بستانکاری",
                    catLabel,
                    amt,
                    dr,
                    cr,
                    it.ValueDate,
                    it.ApplyDate,
                    it.SettleDate,
                    it.Desc
                });
            }
        }

        var totalRow = new object?[] { "", "جمع کل اسناد", "", "", "", "", "", "", tAmt, tDr, tCr, "", "", "", "" };

        BuildStyledSheet(
            package,
            "ریز تراکنش‌ها",
            "ریز اسناد و تراکنش‌های صورت وضعیت مالیاتی",
            meta,
            headers,
            aligns,
            widths,
            rows,
            totalRow);
    }

    private static void AddAllRowsSheet(
        ExcelPackage package,
        List<(string Label, string Value)> meta,
        List<TaxStatementEntryDto> allEntries)
    {
        var headers = new List<string>
        {
            "ردیف", "سال مالیاتی", "دوره", "نوع بدهی", "نوع تراکنش",
            "ماهیت", "دسته", "مبلغ (ریال)", "تاریخ ارزش", "تاریخ اعمال", "تاریخ تسویه", "شرح پرداخت"
        };
        var aligns = new List<string>
        {
            "center", "center", "center", "text", "center",
            "center", "center", "num", "center", "center", "center", "text"
        };
        var widths = new List<double> { 8, 13, 10, 36, 18, 13, 13, 22, 15, 15, 15, 46 };

        long tAmt = 0;
        var rows = new List<object?[]>(allEntries.Count);
        for (int idx = 0; idx < allEntries.Count; idx++)
        {
            var it = allEntries[idx];
            bool isCredit = it.Credit > 0;
            var cat = isCredit ? TaxDebtCalculationEngine.ClassifyCredit(it) : string.Empty;
            var catLabel = cat == "offset" ? "تهاتر" : cat == "payment" ? "پرداختی" : "—";
            var amt = (long)Math.Ceiling(it.Amount);
            tAmt += amt;

            rows.Add(new object?[]
            {
                idx + 1,
                it.Year,
                it.Period,
                TaxDebtCalculationEngine.DisplayDebtType(it.DebtType),
                it.TxnType,
                isCredit ? "بستانکاری" : "بدهکاری",
                catLabel,
                amt,
                it.ValueDate,
                it.ApplyDate,
                it.SettleDate,
                it.Desc
            });
        }

        var totalRow = new object?[] { "", "", "", "جمع کل ردیف‌ها", "", "", "", tAmt, "", "", "", "" };

        BuildStyledSheet(
            package,
            "کل تراکنش‌ها",
            "ریز کامل تراکنش‌های صورت وضعیت مالیاتی",
            meta,
            headers,
            aligns,
            widths,
            rows,
            totalRow);
    }

    private static void AddPenaltySheets(
        ExcelPackage package,
        List<(string Label, string Value)> meta,
        List<TaxDebtPenaltyGroupDto> penalties)
    {
        var penHeaders = new List<string>
        {
            "ردیف", "سال مالیاتی", "دوره", "نوع بدهی", "مبلغ ارزیابی (ریال)",
            "تاریخ ارزش ارزیابی", "تاریخ اولین بستانکاری", "مدت تأخیر (روز)",
            "مدت تأخیر (ماه)", "نرخ ماهانه", "جریمه محاسبه‌شده (ریال)"
        };
        var penAligns = new List<string>
        {
            "center", "center", "center", "text", "num",
            "center", "center", "center", "center", "center", "num"
        };
        var penWidths = new List<double> { 8, 13, 10, 34, 22, 16, 16, 15, 14, 24, 22 };

        long tBase = 0, tPen = 0;
        int tDays = 0;
        var penRows = new List<object?[]>(penalties.Count);

        for (int idx = 0; idx < penalties.Count; idx++)
        {
            var p = penalties[idx];
            var baseAmt = (long)Math.Ceiling(p.BaseAmount);
            var penAmt = (long)Math.Ceiling(p.Penalty);
            tBase += baseAmt;
            tPen += penAmt;
            tDays += p.DelayDays;

            penRows.Add(new object?[]
            {
                idx + 1, p.Year, p.Period, p.DebtType, baseAmt,
                p.StartDate, p.EndDate, p.DelayDays, p.DelayMonths, p.RateLabel, penAmt
            });
        }

        var penTotal = new object?[] { "", "", "", "جمع کل جرایم دیرکرد", tBase, "", "", tDays, tDays / 30, "", tPen };

        BuildStyledSheet(
            package,
            "جریمه دیرکرد",
            "گزارش محاسبه خودکار جریمه دیرکرد پرداخت",
            meta,
            penHeaders,
            penAligns,
            penWidths,
            penRows,
            penTotal);

        var mHeaders = new List<string>
        {
            "ردیف", "سال مالیاتی", "دوره", "نوع بدهی", "شماره ماه",
            "از تاریخ", "تا تاریخ", "تعداد روز", "جریمه ماه (ریال)"
        };
        var mAligns = new List<string> { "center", "center", "center", "text", "center", "center", "center", "center", "num" };
        var mWidths = new List<double> { 8, 13, 10, 34, 11, 15, 15, 12, 22 };

        var mRows = new List<object?[]>();
        int mIdx = 1;
        long mSum = 0;
        foreach (var p in penalties)
        {
            foreach (var m in p.MonthlyRows)
            {
                var mp = (long)Math.Ceiling(m.Penalty);
                mSum += mp;
                mRows.Add(new object?[] { mIdx++, p.Year, p.Period, p.DebtType, m.Index, m.From, m.To, m.Days, mp });
            }
        }

        var mTotal = new object?[] { "", "", "", "جمع کل جرایم ماهانه", "", "", "", "", mSum };

        BuildStyledSheet(
            package,
            "جریمه ماه‌به‌ماه",
            "جدول تفکیکی جریمه دیرکرد به صورت ماه‌به‌ماه",
            meta,
            mHeaders,
            mAligns,
            mWidths,
            mRows,
            mTotal);
    }

    private static void BuildStyledSheet(
        ExcelPackage package,
        string sheetName,
        string title,
        List<(string Label, string Value)> meta,
        List<string> headers,
        List<string> colAligns,
        List<double> widths,
        List<object?[]> dataRows,
        object?[]? totalRow)
    {
        var safeName = sheetName.Length > 31 ? sheetName[..31] : sheetName;
        var ws = package.Workbook.Worksheets.Add(safeName);
        ws.View.RightToLeft = true;
        ws.Cells.Style.Font.Name = Common.PersianExcelStyleHelper.BodyFontName;
        ws.Cells.Style.Font.Size = 10;

        int totalCols = Math.Max(headers.Count, 1);
        for (int i = 0; i < widths.Count && i < totalCols; i++)
            ws.Column(i + 1).Width = widths[i];

        int r = 1;

        // Title Banner
        ws.Cells[r, 1, r, totalCols].Merge = true;
        ws.Cells[r, 1].Value = title;
        ws.Cells[r, 1].Style.Font.Size = 13;
        ws.Cells[r, 1].Style.Font.Bold = true;
        ws.Cells[r, 1].Style.Font.Color.SetColor(Color.White);
        ws.Cells[r, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
        ws.Cells[r, 1].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(15, 23, 42));
        ws.Cells[r, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
        ws.Cells[r, 1].Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        ws.Row(r).Height = 28;
        r++;

        // Meta Rows
        foreach (var (k, v) in meta)
        {
            ws.Cells[r, 1].Value = k;
            ws.Cells[r, 1].Style.Font.Bold = true;
            ws.Cells[r, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
            ws.Cells[r, 1].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(241, 245, 249));
            ws.Cells[r, 1].Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(203, 213, 225));
            ws.Cells[r, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

            int endCol = Math.Min(totalCols, 4);
            if (endCol > 1)
            {
                if (endCol > 2) ws.Cells[r, 2, r, endCol].Merge = true;
                ws.Cells[r, 2].Value = v;
                ws.Cells[r, 2, r, endCol].Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(203, 213, 225));
                ws.Cells[r, 2].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
            }
            ws.Row(r).Height = 21;
            r++;
        }

        ws.Row(r).Height = 10;
        r++;

        // Table Header
        for (int c = 0; c < headers.Count; c++)
        {
            var cell = ws.Cells[r, c + 1];
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.Color.SetColor(Color.White);
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(30, 58, 138));
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            cell.Style.WrapText = true;
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(30, 58, 138));
        }
        ws.Row(r).Height = 26;
        r++;

        // Data Rows
        for (int ri = 0; ri < dataRows.Count; ri++)
        {
            var row = dataRows[ri];
            bool isEven = ri % 2 == 1;
            var bg = isEven ? Color.FromArgb(248, 250, 252) : Color.White;

            for (int c = 0; c < headers.Count; c++)
            {
                var cell = ws.Cells[r, c + 1];
                var val = c < row.Length ? row[c] : null;
                var align = c < colAligns.Count ? colAligns[c] : "center";

                cell.Value = val;
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(bg);
                cell.Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(203, 213, 225));
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;

                if (align == "num")
                {
                    cell.Style.Numberformat.Format = "#,##0";
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Left;
                }
                else if (align == "text")
                {
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
                    cell.Style.WrapText = true;
                }
                else
                {
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }
            }
            ws.Row(r).Height = 22;
            r++;
        }

        // Total Row
        if (totalRow != null)
        {
            for (int c = 0; c < headers.Count; c++)
            {
                var cell = ws.Cells[r, c + 1];
                var val = c < totalRow.Length ? totalRow[c] : null;
                var align = c < colAligns.Count ? colAligns[c] : "center";

                cell.Value = val;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(226, 232, 240));
                cell.Style.Border.Top.Style = ExcelBorderStyle.Medium;
                cell.Style.Border.Top.Color.SetColor(Color.FromArgb(71, 85, 105));
                cell.Style.Border.Bottom.Style = ExcelBorderStyle.Double;
                cell.Style.Border.Bottom.Color.SetColor(Color.FromArgb(15, 23, 42));
                cell.Style.Border.Left.Style = ExcelBorderStyle.Thin;
                cell.Style.Border.Left.Color.SetColor(Color.FromArgb(148, 163, 184));
                cell.Style.Border.Right.Style = ExcelBorderStyle.Thin;
                cell.Style.Border.Right.Color.SetColor(Color.FromArgb(148, 163, 184));
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;

                if (align == "num")
                {
                    cell.Style.Numberformat.Format = "#,##0";
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Left;
                }
                else if (align == "text")
                {
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
                }
                else
                {
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }
            }
            ws.Row(r).Height = 25;
        }
    }
}
