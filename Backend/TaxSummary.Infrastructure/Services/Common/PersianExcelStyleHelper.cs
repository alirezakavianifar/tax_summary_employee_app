using System.Drawing;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace TaxSummary.Infrastructure.Services.Common;

/// <summary>
/// Centralizes unified Persian Excel download styling across all EPPlus exporters:
/// - Headers: B Titr, bold, centered horizontally &amp; vertically, thin borders
/// - Body &amp; summary cells: B Nazanin, centered horizontally &amp; vertically, thin borders
/// - All cells inside each worksheet's used dimension have crisp thin borders on all 4 sides.
/// </summary>
public static class PersianExcelStyleHelper
{
    public const string HeaderFontName = "B Titr";
    public const string BodyFontName = "B Nazanin";

    private static readonly Color DefaultBorderColor = Color.FromArgb(148, 163, 184); // slate-400

    public static void ApplySheetDefaults(ExcelWorksheet ws)
    {
        ws.View.RightToLeft = true;
        ws.Cells.Style.Font.Name = BodyFontName;
        ws.Cells.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        ws.Cells.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
    }

    public static void ApplyTableHeaderStyle(ExcelRange range, Color? borderColor = null)
    {
        range.Style.Font.Name = HeaderFontName;
        range.Style.Font.Bold = true;
        range.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        range.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        ApplyAllBorders(range, ExcelBorderStyle.Thin, borderColor ?? DefaultBorderColor);
    }

    public static void ApplyTableBodyStyle(ExcelRange range, Color? borderColor = null)
    {
        range.Style.Font.Name = BodyFontName;
        range.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        range.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        ApplyAllBorders(range, ExcelBorderStyle.Thin, borderColor ?? DefaultBorderColor);
    }

    public static void ApplyAllBorders(
        ExcelRange range,
        ExcelBorderStyle style = ExcelBorderStyle.Thin,
        Color? color = null)
    {
        var c = color ?? DefaultBorderColor;
        range.Style.Border.Top.Style = style;
        range.Style.Border.Top.Color.SetColor(c);
        range.Style.Border.Bottom.Style = style;
        range.Style.Border.Bottom.Color.SetColor(c);
        range.Style.Border.Left.Style = style;
        range.Style.Border.Left.Color.SetColor(c);
        range.Style.Border.Right.Style = style;
        range.Style.Border.Right.Color.SetColor(c);
    }

    /// <summary>
    /// Standardizes every worksheet in an ExcelPackage right before saving:
    /// applies B Nazanin to body cells, B Titr to bold/filled header cells,
    /// centers all text horizontally &amp; vertically, and ensures thin borders on all 4 sides.
    /// </summary>
    public static void ApplyStandardWorkbookFormatting(ExcelPackage package)
    {
        if (package?.Workbook?.Worksheets == null) return;

        foreach (var ws in package.Workbook.Worksheets)
        {
            if (ws.Dimension == null) continue;

            ws.View.RightToLeft = true;
            var startRow = ws.Dimension.Start.Row;
            var endRow = ws.Dimension.End.Row;
            var startCol = ws.Dimension.Start.Column;
            var endCol = ws.Dimension.End.Column;

            // 1. Default entire used range to B Nazanin, center alignment, and thin borders
            var usedRange = ws.Cells[startRow, startCol, endRow, endCol];
            usedRange.Style.Font.Name = BodyFontName;
            usedRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            usedRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
            ApplyAllBorders(usedRange, ExcelBorderStyle.Thin, DefaultBorderColor);

            // 2. Promote bold/filled header rows at the top of the sheet to B Titr
            // (bounded scan keeps large multi-thousand-row exports instant).
            var headerScanEndRow = Math.Min(endRow, startRow + 15);
            for (var r = startRow; r <= headerScanEndRow; r++)
            {
                // Detect header rows: row with >= 2 bold non-empty cells that are NOT a "جمع" / total row
                var boldCount = 0;
                var nonEmptyCount = 0;
                var hasTotalLabel = false;
                var hasSolidFill = false;

                for (var c = startCol; c <= endCol; c++)
                {
                    var cell = ws.Cells[r, c];
                    var txt = cell.Value?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(txt))
                    {
                        nonEmptyCount++;
                        if (txt.Contains("جمع کل") || txt.StartsWith("مجموع"))
                        {
                            hasTotalLabel = true;
                        }
                        if (cell.Style.Font.Bold)
                        {
                            boldCount++;
                        }
                    }

                    if (cell.Style.Fill.PatternType == ExcelFillStyle.Solid)
                    {
                        var rgb = cell.Style.Fill.BackgroundColor.Rgb;
                        if (!string.IsNullOrEmpty(rgb) &&
                            !rgb.Equals("FFFFFFFF", StringComparison.OrdinalIgnoreCase) &&
                            !rgb.Equals("FFF8FAFC", StringComparison.OrdinalIgnoreCase) &&
                            !rgb.Equals("FFF1F5F9", StringComparison.OrdinalIgnoreCase))
                        {
                            hasSolidFill = true;
                        }
                    }
                }

                var isHeaderRow = !hasTotalLabel && nonEmptyCount > 0 && (boldCount >= 2 || (boldCount >= 1 && hasSolidFill && nonEmptyCount >= 2));
                if (isHeaderRow)
                {
                    var headerRange = ws.Cells[r, startCol, r, endCol];
                    headerRange.Style.Font.Name = HeaderFontName;
                    headerRange.Style.Font.Bold = true;
                }
            }
        }
    }
}
