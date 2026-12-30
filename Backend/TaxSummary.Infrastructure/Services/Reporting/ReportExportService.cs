using System.Drawing;
using System.Globalization;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using OfficeOpenXml.Table.PivotTable;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Service implementation for EPPlus 7 Persian RTL Excel generation and export
/// </summary>
public class ReportExportService : IReportExportService
{
    public Task<Result<byte[]>> ExportToExcelAsync(
        string reportTitle,
        string reportCode,
        List<ReportColumnMetadataDto> columns,
        List<Dictionary<string, object?>> rows,
        Dictionary<string, object?>? summaryAggregates,
        string? appliedFilterSummary,
        CancellationToken ct = default)
    {
        try
        {
            var bytes = GenerateRtlExcel(
                reportTitle,
                reportCode,
                columns,
                rows,
                summaryAggregates,
                appliedFilterSummary);

            return Task.FromResult(Result.Success<byte[]>(bytes));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure<byte[]>($"خطا در صدور فایل اکسل گزارش: {ex.Message}"));
        }
    }

    public Task<Result<byte[]>> ExportToPdfAsync(
        string reportTitle,
        string reportCode,
        List<ReportColumnMetadataDto> columns,
        List<Dictionary<string, object?>> rows,
        Dictionary<string, object?>? summaryAggregates,
        string? appliedFilterSummary,
        CancellationToken ct = default)
    {
        // Reserved for future PDF generator integration; return informative message
        return Task.FromResult(Result.Failure<byte[]>("امکان خروجی PDF در حال حاضر فعال نیست. لطفاً از خروجی اکسل استفاده فرمایید."));
    }

    public Task<Result<byte[]>> ExportPivotToExcelAsync(
        PivotExecutionResultDto pivotResult,
        string? appliedFilterSummary,
        List<ReportColumnMetadataDto>? rawColumns = null,
        List<Dictionary<string, object?>>? rawRows = null,
        CancellationToken ct = default)
    {
        try
        {
            var bytes = GeneratePivotRtlExcel(pivotResult, appliedFilterSummary, rawColumns, rawRows);
            return Task.FromResult(Result.Success<byte[]>(bytes));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure<byte[]>($"خطا در صدور فایل اکسل جدول محوری: {ex.Message}"));
        }
    }

    public static byte[] GenerateRtlExcel(
        string reportTitle,
        string reportCode,
        List<ReportColumnMetadataDto> columns,
        List<Dictionary<string, object?>> rows,
        Dictionary<string, object?>? summaryAggregates,
        string? appliedFilterSummary)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        using var package = new ExcelPackage();
        var sheetName = string.IsNullOrWhiteSpace(reportCode) 
            ? "Report" 
            : (reportCode.Length > 30 ? reportCode[..30] : reportCode);
        var worksheet = package.Workbook.Worksheets.Add(sheetName);

        // Enforce RTL Layout & Typography
        worksheet.View.RightToLeft = true;
        worksheet.Cells.Style.Font.Name = Common.PersianExcelStyleHelper.BodyFontName;
        worksheet.Cells.Style.Font.Size = 10;

        int colCount = Math.Max(columns.Count, 1);
        int currentRow = 1;

        // 1. Organization Header Block
        worksheet.Cells[currentRow, 1, currentRow, colCount].Merge = true;
        worksheet.Cells[currentRow, 1].Value = "اداره کل امور مالیاتی استان خوزستان";
        worksheet.Cells[currentRow, 1].Style.Font.Size = 14;
        worksheet.Cells[currentRow, 1].Style.Font.Bold = true;
        worksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        worksheet.Row(currentRow).Height = 25;
        currentRow++;

        // 2. Report Title & Generation Time
        worksheet.Cells[currentRow, 1, currentRow, colCount].Merge = true;
        var persianCalendar = new PersianCalendar();
        var now = DateTime.UtcNow;
        var shamsiDate = $"{persianCalendar.GetYear(now):0000}/{persianCalendar.GetMonth(now):00}/{persianCalendar.GetDayOfMonth(now):00}";
        worksheet.Cells[currentRow, 1].Value = $"{reportTitle} (کد: {reportCode}) | تاریخ گزارش: {shamsiDate}";
        worksheet.Cells[currentRow, 1].Style.Font.Size = 11;
        worksheet.Cells[currentRow, 1].Style.Font.Bold = true;
        worksheet.Cells[currentRow, 1].Style.Font.Color.SetColor(Color.FromArgb(71, 85, 105)); // Slate 600
        worksheet.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        currentRow++;

        // 3. Filter Parameters Box (if provided)
        if (!string.IsNullOrWhiteSpace(appliedFilterSummary))
        {
            worksheet.Cells[currentRow, 1, currentRow, colCount].Merge = true;
            worksheet.Cells[currentRow, 1].Value = $"فیلترهای اعمال‌شده: {appliedFilterSummary}";
            worksheet.Cells[currentRow, 1].Style.Font.Size = 9;
            worksheet.Cells[currentRow, 1].Style.Font.Italic = true;
            worksheet.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
            worksheet.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(241, 245, 249)); // Slate 100
            currentRow++;
        }

        currentRow++; // Blank spacer row

        // 4. Column Headers
        int headerRow = currentRow;
        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            var cell = worksheet.Cells[headerRow, i + 1];
            cell.Value = col.PersianLabel;
            cell.Style.Font.Bold = true;
            cell.Style.Font.Color.SetColor(Color.White);
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(30, 41, 59)); // Slate 800
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(15, 23, 42));
        }
        worksheet.Row(headerRow).Height = 26;
        currentRow++;

        // 5. Data Rows
        int dataStartRow = currentRow;
        foreach (var row in rows)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                var cell = worksheet.Cells[currentRow, i + 1];
                row.TryGetValue(col.FieldName, out var val);

                FormatAndSetCellValue(cell, val, col.DataType);
            }
            currentRow++;
        }
        int dataEndRow = currentRow - 1;

        // Apply bulk lightweight borders across the entire data range at once (1000x faster than cell-by-cell)
        if (dataEndRow >= dataStartRow)
        {
            var dataRange = worksheet.Cells[dataStartRow, 1, dataEndRow, colCount];
            dataRange.Style.Border.Top.Style = ExcelBorderStyle.Hair;
            dataRange.Style.Border.Bottom.Style = ExcelBorderStyle.Hair;
            dataRange.Style.Border.Left.Style = ExcelBorderStyle.Hair;
            dataRange.Style.Border.Right.Style = ExcelBorderStyle.Hair;
            dataRange.Style.Border.Top.Color.SetColor(Color.FromArgb(226, 232, 240));
            dataRange.Style.Border.Bottom.Color.SetColor(Color.FromArgb(226, 232, 240));
            dataRange.Style.Border.Left.Color.SetColor(Color.FromArgb(226, 232, 240));
            dataRange.Style.Border.Right.Color.SetColor(Color.FromArgb(226, 232, 240));
        }

        // 6. Summary Aggregates Row (with Native Excel SUM Formulas)
        if (dataEndRow >= dataStartRow)
        {
            worksheet.Cells[currentRow, 1].Value = "جمع کل";
            worksheet.Cells[currentRow, 1].Style.Font.Bold = true;

            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                var cell = worksheet.Cells[currentRow, i + 1];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(226, 232, 240)); // Slate 200
                cell.Style.Border.Top.Style = ExcelBorderStyle.Double;
                cell.Style.Border.Bottom.Style = ExcelBorderStyle.Double;

                if (col.HasAggregateSum)
                {
                    var colLetter = GetExcelColumnLetter(i + 1);
                    cell.Formula = $"SUM({colLetter}{dataStartRow}:{colLetter}{dataEndRow})";
                    cell.Style.Numberformat.Format = "#,##0";
                }
                else if (i > 0 && summaryAggregates != null && summaryAggregates.TryGetValue(col.FieldName, out var sumVal) && sumVal != null)
                {
                    FormatAndSetCellValue(cell, sumVal, col.DataType);
                }
            }
        }

        // Freeze Panes
        worksheet.View.FreezePanes(dataStartRow, 1);

        // Fast sample-based AutoFit (samples first 80 rows instead of 30,000 to prevent 90s freeze)
        if (dataEndRow >= dataStartRow)
        {
            int sampleEndRow = Math.Min(dataStartRow + 80, dataEndRow);
            worksheet.Cells[headerRow, 1, sampleEndRow, colCount].AutoFitColumns(13, 50);
        }
        else
        {
            for (int i = 1; i <= colCount; i++)
            {
                worksheet.Column(i).Width = 16;
            }
        }

        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    private static void FormatAndSetCellValue(ExcelRange cell, object? val, string dataType)
    {
        if (val == null || val == DBNull.Value)
        {
            cell.Value = "-";
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            return;
        }

        switch (dataType.ToLowerInvariant())
        {
            case "year" or "id" or "code":
                if (long.TryParse(val.ToString(), out var idVal))
                {
                    cell.Value = idVal;
                    cell.Style.Numberformat.Format = "0";
                }
                else
                {
                    cell.Value = val.ToString();
                }
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                break;

            case "currency":
                if (decimal.TryParse(val.ToString(), out var decCurr))
                {
                    cell.Value = decCurr;
                    cell.Style.Numberformat.Format = "#,##0";
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Left;
                }
                else 
                {
                    cell.Value = val.ToString();
                }
                break;

            case "number":
                if (decimal.TryParse(val.ToString(), out var dec))
                {
                    if (dec >= 1300 && dec <= 1500 && Math.Floor(dec) == dec)
                    {
                        cell.Value = (int)dec;
                        cell.Style.Numberformat.Format = "0000";
                        cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    }
                    else
                    {
                        cell.Value = dec;
                        cell.Style.Numberformat.Format = "#,##0";
                        cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Left;
                    }
                }
                else 
                {
                    cell.Value = val.ToString();
                }
                break;

            case "date":
                cell.Value = val.ToString();
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                break;

            case "badge" or "bool":
                cell.Value = val.ToString();
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                break;

            default:
                cell.Value = val.ToString();
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
                break;
        }
    }

    private static string GetExcelColumnLetter(int columnNumber)
    {
        int dividend = columnNumber;
        string columnLabel = string.Empty;
        while (dividend > 0)
        {
            int modulo = (dividend - 1) % 26;
            columnLabel = Convert.ToChar(65 + modulo) + columnLabel;
            dividend = (dividend - modulo) / 26;
        }
        return columnLabel;
    }

    public static byte[] GeneratePivotRtlExcel(
        PivotExecutionResultDto pivotResult,
        string? appliedFilterSummary,
        List<ReportColumnMetadataDto>? rawColumns,
        List<Dictionary<string, object?>>? rawRows)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("جدول محوری");
        ws.View.RightToLeft = true;
        ws.Cells.Style.Font.Name = Common.PersianExcelStyleHelper.BodyFontName;
        ws.Cells.Style.Font.Size = 10;

        var buckets = pivotResult.ColumnBuckets;
        var measures = pivotResult.Measures;
        var hasColumnCrossTab = buckets.Count > 0;

        // Column layout:
        // Col 1: Row Dimension Hierarchy Label
        // Next columns: for each bucket, 1 col per measure
        // Final columns: Row Totals (1 col per measure) when hasColumnCrossTab
        int dataColsPerSection = Math.Max(measures.Count, 1);
        int crossTabCols = hasColumnCrossTab ? buckets.Count * dataColsPerSection : 0;
        int totalCols = 1 + crossTabCols + dataColsPerSection;

        int currentRow = 1;

        // 1. Organization Header
        ws.Cells[currentRow, 1, currentRow, totalCols].Merge = true;
        ws.Cells[currentRow, 1].Value = "اداره کل امور مالیاتی استان خوزستان";
        ws.Cells[currentRow, 1].Style.Font.Size = 14;
        ws.Cells[currentRow, 1].Style.Font.Bold = true;
        ws.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        ws.Row(currentRow).Height = 25;
        currentRow++;

        // 2. Title & Timestamp
        var pc = new PersianCalendar();
        var now = DateTime.UtcNow;
        var shamsiDate = $"{pc.GetYear(now):0000}/{pc.GetMonth(now):00}/{pc.GetDayOfMonth(now):00}";
        ws.Cells[currentRow, 1, currentRow, totalCols].Merge = true;
        ws.Cells[currentRow, 1].Value = FormulaInjectionSanitizer.SanitizeForExport(
            $"جدول محوری: {pivotResult.ReportTitle} (کد: {pivotResult.ReportCode}) | تاریخ: {shamsiDate} | کل رکوردها: {pivotResult.TotalSourceRowCount:N0}");
        ws.Cells[currentRow, 1].Style.Font.Size = 11;
        ws.Cells[currentRow, 1].Style.Font.Bold = true;
        ws.Cells[currentRow, 1].Style.Font.Color.SetColor(Color.FromArgb(71, 85, 105));
        ws.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        currentRow++;

        // 3. Pivot Layout & Filter Summary
        var rowDimDesc = pivotResult.RowDimensions.Count > 0
            ? string.Join(" ⟵ ", pivotResult.RowDimensions.Select(d => d.PersianLabel))
            : "کل داده‌ها";
        var colDimDesc = pivotResult.ColumnDimensions.Count > 0
            ? string.Join(" / ", pivotResult.ColumnDimensions.Select(d => d.PersianLabel))
            : "بدون تفکیک ستونی";

        string sortDesc = string.Empty;
        if (pivotResult.ActiveSort != null)
        {
            var dirText = string.Equals(pivotResult.ActiveSort.Direction, "asc", StringComparison.OrdinalIgnoreCase) ? "صعودی" : "نزولی";
            if (string.Equals(pivotResult.ActiveSort.TargetType, "RowDimension", StringComparison.OrdinalIgnoreCase))
            {
                sortDesc = $" | مرتب‌سازی: {rowDimDesc} ({dirText})";
            }
            else
            {
                var mLabel = pivotResult.Measures.FirstOrDefault(m => m.Key == pivotResult.ActiveSort.MeasureKey)?.PersianLabel ?? string.Empty;
                if (string.Equals(pivotResult.ActiveSort.TargetType, "Cell", StringComparison.OrdinalIgnoreCase))
                {
                    var bLabel = pivotResult.ColumnBuckets.FirstOrDefault(b => b.BucketKey == pivotResult.ActiveSort.BucketKey)?.DisplayLabel ?? string.Empty;
                    sortDesc = $" | مرتب‌سازی: {bLabel} / {mLabel} ({dirText})";
                }
                else
                {
                    sortDesc = $" | مرتب‌سازی: جمع کل / {mLabel} ({dirText})";
                }
            }
        }

        ws.Cells[currentRow, 1, currentRow, totalCols].Merge = true;
        ws.Cells[currentRow, 1].Value = FormulaInjectionSanitizer.SanitizeForExport(
            $"سطرها: {rowDimDesc} | ستون‌ها: {colDimDesc}{sortDesc}" +
            (!string.IsNullOrWhiteSpace(appliedFilterSummary) ? $" | فیلترها: {appliedFilterSummary}" : ""));
        ws.Cells[currentRow, 1].Style.Font.Size = 9;
        ws.Cells[currentRow, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
        ws.Cells[currentRow, 1].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(241, 245, 249));
        currentRow++;

        currentRow++; // blank spacer

        // 4. Table Headers (2-tier when cross-tab + multiple measures, or 2-tier always when cross-tab for clarity)
        int headerStartRow = currentRow;
        if (hasColumnCrossTab)
        {
            int topHeaderRow = currentRow;
            int subHeaderRow = currentRow + 1;

            ws.Cells[topHeaderRow, 1, subHeaderRow, 1].Merge = true;
            ws.Cells[topHeaderRow, 1].Value = FormulaInjectionSanitizer.SanitizeForExport(rowDimDesc);
            StylePivotHeaderCell(ws.Cells[topHeaderRow, 1, subHeaderRow, 1], Color.FromArgb(15, 23, 42));

            int colIdx = 2;
            foreach (var bucket in buckets)
            {
                if (measures.Count > 1)
                {
                    ws.Cells[topHeaderRow, colIdx, topHeaderRow, colIdx + measures.Count - 1].Merge = true;
                }
                ws.Cells[topHeaderRow, colIdx].Value = FormulaInjectionSanitizer.SanitizeForExport(bucket.DisplayLabel);
                StylePivotHeaderCell(
                    ws.Cells[topHeaderRow, colIdx, topHeaderRow, colIdx + measures.Count - 1],
                    bucket.IsOtherBucket ? Color.FromArgb(71, 85, 105) : Color.FromArgb(30, 41, 59));

                for (int mIdx = 0; mIdx < measures.Count; mIdx++)
                {
                    ws.Cells[subHeaderRow, colIdx + mIdx].Value = FormulaInjectionSanitizer.SanitizeForExport(measures[mIdx].PersianLabel);
                    StylePivotHeaderCell(ws.Cells[subHeaderRow, colIdx + mIdx], Color.FromArgb(51, 65, 85));
                }

                colIdx += measures.Count;
            }

            // Row Totals Header Section
            if (measures.Count > 1)
            {
                ws.Cells[topHeaderRow, colIdx, topHeaderRow, colIdx + measures.Count - 1].Merge = true;
            }
            ws.Cells[topHeaderRow, colIdx].Value = "جمع کل ردیف";
            StylePivotHeaderCell(
                ws.Cells[topHeaderRow, colIdx, topHeaderRow, colIdx + measures.Count - 1],
                Color.FromArgb(180, 83, 9));

            for (int mIdx = 0; mIdx < measures.Count; mIdx++)
            {
                ws.Cells[subHeaderRow, colIdx + mIdx].Value = FormulaInjectionSanitizer.SanitizeForExport(measures[mIdx].PersianLabel);
                StylePivotHeaderCell(ws.Cells[subHeaderRow, colIdx + mIdx], Color.FromArgb(146, 64, 14));
            }

            ws.Row(topHeaderRow).Height = 24;
            ws.Row(subHeaderRow).Height = 22;
            currentRow += 2;
        }
        else
        {
            ws.Cells[currentRow, 1].Value = FormulaInjectionSanitizer.SanitizeForExport(rowDimDesc);
            StylePivotHeaderCell(ws.Cells[currentRow, 1], Color.FromArgb(15, 23, 42));

            for (int mIdx = 0; mIdx < measures.Count; mIdx++)
            {
                ws.Cells[currentRow, 2 + mIdx].Value = FormulaInjectionSanitizer.SanitizeForExport(measures[mIdx].PersianLabel);
                StylePivotHeaderCell(ws.Cells[currentRow, 2 + mIdx], Color.FromArgb(30, 41, 59));
            }
            ws.Row(currentRow).Height = 25;
            currentRow++;
        }

        // 5. Matrix Data Rows
        int dataStartRow = currentRow;
        var hasMultipleLevels = pivotResult.RowDimensions.Count > 1;
        var additiveAllCols = hasColumnCrossTab && !pivotResult.IsColumnTruncated &&
            measures.All(m => m.ShowAs.Equals("Value", StringComparison.OrdinalIgnoreCase) &&
                              (m.Aggregation.Equals("Sum", StringComparison.OrdinalIgnoreCase) ||
                               m.Aggregation.Equals("Count", StringComparison.OrdinalIgnoreCase)));

        foreach (var rowNode in pivotResult.Rows)
        {
            var indentPrefix = rowNode.Level > 0 ? new string(' ', rowNode.Level * 3) + "↳ " : "";
            var labelText = rowNode.IsSubtotal ? $"{indentPrefix}{rowNode.Value} (جمع گروه)" : $"{indentPrefix}{rowNode.Value}";

            var labelCell = ws.Cells[currentRow, 1];
            labelCell.Value = FormulaInjectionSanitizer.SanitizeForExport(labelText);
            labelCell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

            int colIdx = 2;
            if (hasColumnCrossTab)
            {
                foreach (var bucket in buckets)
                {
                    foreach (var m in measures)
                    {
                        var cellKey = $"{bucket.BucketKey}::{m.Key}";
                        rowNode.Cells.TryGetValue(cellKey, out var cellVal);
                        WritePivotNumericCell(ws.Cells[currentRow, colIdx], cellVal, m);
                        colIdx++;
                    }
                }
            }

            // Row Totals section
            for (int mIdx = 0; mIdx < measures.Count; mIdx++)
            {
                var m = measures[mIdx];
                var targetCell = ws.Cells[currentRow, colIdx];

                if (additiveAllCols && buckets.Count > 0)
                {
                    // Build native Excel formula summing across each bucket's column for measure mIdx
                    var formulaRefs = new List<string>(buckets.Count);
                    for (int bIdx = 0; bIdx < buckets.Count; bIdx++)
                    {
                        int bucketMeasureCol = 2 + bIdx * measures.Count + mIdx;
                        formulaRefs.Add($"{GetExcelColumnLetter(bucketMeasureCol)}{currentRow}");
                    }
                    targetCell.Formula = $"SUM({string.Join(",", formulaRefs)})";
                    ApplyPivotMeasureFormat(targetCell, m);
                }
                else
                {
                    rowNode.RowTotals.TryGetValue(m.Key, out var totalVal);
                    WritePivotNumericCell(targetCell, totalVal, m);
                }

                targetCell.Style.Font.Bold = true;
                targetCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                targetCell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(255, 251, 235)); // Amber 50
                colIdx++;
            }

            if (rowNode.IsSubtotal)
            {
                var rowRange = ws.Cells[currentRow, 1, currentRow, totalCols];
                rowRange.Style.Font.Bold = true;
                rowRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                rowRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(241, 245, 249));
                rowRange.Style.Border.Top.Style = ExcelBorderStyle.Thin;
                rowRange.Style.Border.Top.Color.SetColor(Color.FromArgb(148, 163, 184));
            }

            currentRow++;
        }
        int dataEndRow = currentRow - 1;

        if (dataEndRow >= dataStartRow)
        {
            var bodyRange = ws.Cells[dataStartRow, 1, dataEndRow, totalCols];
            bodyRange.Style.Border.Bottom.Style = ExcelBorderStyle.Hair;
            bodyRange.Style.Border.Left.Style = ExcelBorderStyle.Hair;
            bodyRange.Style.Border.Right.Style = ExcelBorderStyle.Hair;
            bodyRange.Style.Border.Bottom.Color.SetColor(Color.FromArgb(226, 232, 240));
            bodyRange.Style.Border.Left.Color.SetColor(Color.FromArgb(226, 232, 240));
            bodyRange.Style.Border.Right.Color.SetColor(Color.FromArgb(226, 232, 240));
        }

        // 6. Grand Total Row
        ws.Cells[currentRow, 1].Value = "جمع کل نهایی";
        ws.Cells[currentRow, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

        int gtCol = 2;
        var canUseVerticalSum = !hasMultipleLevels && !pivotResult.IsRowTruncated && dataEndRow >= dataStartRow;

        if (hasColumnCrossTab)
        {
            foreach (var bucket in buckets)
            {
                foreach (var m in measures)
                {
                    var cell = ws.Cells[currentRow, gtCol];
                    var isAdditive = m.ShowAs.Equals("Value", StringComparison.OrdinalIgnoreCase) &&
                                     (m.Aggregation.Equals("Sum", StringComparison.OrdinalIgnoreCase) ||
                                      m.Aggregation.Equals("Count", StringComparison.OrdinalIgnoreCase));

                    if (canUseVerticalSum && isAdditive)
                    {
                        var colLetter = GetExcelColumnLetter(gtCol);
                        cell.Formula = $"SUM({colLetter}{dataStartRow}:{colLetter}{dataEndRow})";
                        ApplyPivotMeasureFormat(cell, m);
                    }
                    else
                    {
                        pivotResult.ColumnTotals.TryGetValue($"{bucket.BucketKey}::{m.Key}", out var cTot);
                        WritePivotNumericCell(cell, cTot, m);
                    }
                    gtCol++;
                }
            }
        }

        foreach (var m in measures)
        {
            var cell = ws.Cells[currentRow, gtCol];
            var isAdditive = m.ShowAs.Equals("Value", StringComparison.OrdinalIgnoreCase) &&
                             (m.Aggregation.Equals("Sum", StringComparison.OrdinalIgnoreCase) ||
                              m.Aggregation.Equals("Count", StringComparison.OrdinalIgnoreCase));

            if (canUseVerticalSum && isAdditive)
            {
                var colLetter = GetExcelColumnLetter(gtCol);
                cell.Formula = $"SUM({colLetter}{dataStartRow}:{colLetter}{dataEndRow})";
                ApplyPivotMeasureFormat(cell, m);
            }
            else
            {
                pivotResult.GrandTotals.TryGetValue(m.Key, out var gTot);
                WritePivotNumericCell(cell, gTot, m);
            }
            gtCol++;
        }

        var gtRange = ws.Cells[currentRow, 1, currentRow, totalCols];
        gtRange.Style.Font.Bold = true;
        gtRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
        gtRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(226, 232, 240));
        gtRange.Style.Border.Top.Style = ExcelBorderStyle.Double;
        gtRange.Style.Border.Bottom.Style = ExcelBorderStyle.Double;

        ws.View.FreezePanes(dataStartRow, 2);
        ws.Cells[headerStartRow, 1, Math.Min(dataStartRow + 100, currentRow), totalCols].AutoFitColumns(13, 45);
        ws.Column(1).Width = Math.Max(ws.Column(1).Width, 26);

        // 7. Optional Native Excel PivotTable + RawData sheets (Option A interactive mode)
        if (rawColumns != null && rawColumns.Count > 0 && rawRows != null && rawRows.Count > 0)
        {
            AddNativeExcelPivotSheets(package, pivotResult, rawColumns, rawRows);
        }

        Common.PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);
        return package.GetAsByteArray();
    }

    private static void AddNativeExcelPivotSheets(
        ExcelPackage package,
        PivotExecutionResultDto pivotResult,
        List<ReportColumnMetadataDto> rawColumns,
        List<Dictionary<string, object?>> rawRows)
    {
        var wsRaw = package.Workbook.Worksheets.Add("داده‌های_مبنا");
        wsRaw.View.RightToLeft = true;
        wsRaw.Cells.Style.Font.Name = Common.PersianExcelStyleHelper.BodyFontName;
        wsRaw.Cells.Style.Font.Size = 9;

        // Deduplicate column headers because Excel PivotTable requires unique column headers
        var usedHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var headerByField = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int c = 0; c < rawColumns.Count; c++)
        {
            var col = rawColumns[c];
            var baseHeader = string.IsNullOrWhiteSpace(col.PersianLabel) ? col.FieldName : col.PersianLabel.Trim();
            var uniqueHeader = baseHeader;
            int suffix = 2;
            while (!usedHeaders.Add(uniqueHeader))
            {
                uniqueHeader = $"{baseHeader} ({suffix++})";
            }
            headerByField[col.FieldName] = uniqueHeader;

            var hCell = wsRaw.Cells[1, c + 1];
            hCell.Value = FormulaInjectionSanitizer.SanitizeForExport(uniqueHeader);
            hCell.Style.Font.Bold = true;
            hCell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            hCell.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(30, 41, 59));
            hCell.Style.Font.Color.SetColor(Color.White);
        }

        for (int r = 0; r < rawRows.Count; r++)
        {
            var row = rawRows[r];
            for (int c = 0; c < rawColumns.Count; c++)
            {
                var col = rawColumns[c];
                row.TryGetValue(col.FieldName, out var val);
                if (val is string s)
                    val = FormulaInjectionSanitizer.SanitizeForExport(s);
                FormatAndSetCellValue(wsRaw.Cells[r + 2, c + 1], val, col.DataType);
            }
        }

        var dataRange = wsRaw.Cells[1, 1, rawRows.Count + 1, rawColumns.Count];
        wsRaw.Cells[1, 1, Math.Min(80, rawRows.Count + 1), rawColumns.Count].AutoFitColumns(12, 40);

        var wsNativePivot = package.Workbook.Worksheets.Add("PivotTable_اکسل");
        wsNativePivot.View.RightToLeft = true;
        wsNativePivot.Cells.Style.Font.Name = Common.PersianExcelStyleHelper.BodyFontName;
        wsNativePivot.Cells[1, 1].Value = "جدول محوری تعاملی بومی اکسل (برای ویرایش فیلدها، روی جدول کلیک کنید)";
        wsNativePivot.Cells[1, 1].Style.Font.Bold = true;
        wsNativePivot.Cells[1, 1].Style.Font.Size = 11;

        var pivot = wsNativePivot.PivotTables.Add(wsNativePivot.Cells["A3"], dataRange, "TaxSummaryPivot");
        pivot.ShowHeaders = true;
        pivot.ShowDrill = true;
        pivot.GrandTotalCaption = "جمع کل";

        foreach (var rd in pivotResult.RowDimensions)
        {
            if (headerByField.TryGetValue(rd.FieldName, out var hName) && pivot.Fields[hName] != null)
            {
                pivot.RowFields.Add(pivot.Fields[hName]);
            }
        }

        foreach (var cd in pivotResult.ColumnDimensions)
        {
            if (headerByField.TryGetValue(cd.FieldName, out var hName) && pivot.Fields[hName] != null)
            {
                pivot.ColumnFields.Add(pivot.Fields[hName]);
            }
        }

        foreach (var m in pivotResult.Measures)
        {
            var targetFieldName = m.FieldName.Equals(PivotMatrixBuilder.RowCountFieldName, StringComparison.OrdinalIgnoreCase)
                ? rawColumns[0].FieldName
                : m.FieldName;

            if (!headerByField.TryGetValue(targetFieldName, out var hName) || pivot.Fields[hName] == null)
                continue;

            var df = pivot.DataFields.Add(pivot.Fields[hName]);
            df.Function = m.Aggregation.ToLowerInvariant() switch
            {
                "sum" => DataFieldFunctions.Sum,
                "average" => DataFieldFunctions.Average,
                "min" => DataFieldFunctions.Min,
                "max" => DataFieldFunctions.Max,
                "count" or "countdistinct" => DataFieldFunctions.Count,
                _ => DataFieldFunctions.Count
            };
            df.Format = m.DataType == "percent" ? "0.00" : "#,##0";
        }
    }

    private static void StylePivotHeaderCell(ExcelRange range, Color bgColor)
    {
        range.Style.Font.Bold = true;
        range.Style.Font.Color.SetColor(Color.White);
        range.Style.Fill.PatternType = ExcelFillStyle.Solid;
        range.Style.Fill.BackgroundColor.SetColor(bgColor);
        range.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        range.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        range.Style.WrapText = true;
        range.Style.Border.BorderAround(ExcelBorderStyle.Thin, Color.FromArgb(15, 23, 42));
    }

    private static void WritePivotNumericCell(ExcelRange cell, decimal? val, PivotMeasureMetaDto measure)
    {
        if (!val.HasValue)
        {
            cell.Value = "-";
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            return;
        }

        cell.Value = val.Value;
        ApplyPivotMeasureFormat(cell, measure);
    }

    private static void ApplyPivotMeasureFormat(ExcelRange cell, PivotMeasureMetaDto measure)
    {
        cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Left;
        if (measure.DataType == "percent")
        {
            cell.Style.Numberformat.Format = "0.00\"%\"";
        }
        else if (measure.Aggregation.Equals("Average", StringComparison.OrdinalIgnoreCase))
        {
            cell.Style.Numberformat.Format = "#,##0.##";
        }
        else
        {
            cell.Style.Numberformat.Format = "#,##0";
        }
    }
}
