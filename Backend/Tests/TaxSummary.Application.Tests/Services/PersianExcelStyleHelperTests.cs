using System.Drawing;
using FluentAssertions;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using TaxSummary.Infrastructure.Services.Common;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class PersianExcelStyleHelperTests
{
    [Fact]
    public void ApplyStandardWorkbookFormatting_SetsBTitrHeaders_BNazaninBody_Center_AndThinBorders()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Test");

        // Header row
        ws.Cells[1, 1].Value = "ID";
        ws.Cells[1, 2].Value = "نام مودی";
        ws.Cells[1, 1, 1, 2].Style.Font.Bold = true;
        ws.Cells[1, 1, 1, 2].Style.Fill.PatternType = ExcelFillStyle.Solid;
        ws.Cells[1, 1, 1, 2].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(15, 23, 42));

        // Data row
        ws.Cells[2, 1].Value = 101;
        ws.Cells[2, 2].Value = "شرکت نمونه";

        // Total row
        ws.Cells[3, 1].Value = "جمع کل";
        ws.Cells[3, 2].Value = 101;
        ws.Cells[3, 1, 3, 2].Style.Font.Bold = true;

        PersianExcelStyleHelper.ApplyStandardWorkbookFormatting(package);

        ws.View.RightToLeft.Should().BeTrue();

        // Header assertions
        ws.Cells[1, 1].Style.Font.Name.Should().Be("B Titr");
        ws.Cells[1, 2].Style.Font.Name.Should().Be("B Titr");
        ws.Cells[1, 1].Style.Font.Bold.Should().BeTrue();
        ws.Cells[1, 1].Style.HorizontalAlignment.Should().Be(ExcelHorizontalAlignment.Center);
        ws.Cells[1, 1].Style.VerticalAlignment.Should().Be(ExcelVerticalAlignment.Center);
        ws.Cells[1, 1].Style.Border.Top.Style.Should().Be(ExcelBorderStyle.Thin);
        ws.Cells[1, 1].Style.Border.Bottom.Style.Should().Be(ExcelBorderStyle.Thin);
        ws.Cells[1, 1].Style.Border.Left.Style.Should().Be(ExcelBorderStyle.Thin);
        ws.Cells[1, 1].Style.Border.Right.Style.Should().Be(ExcelBorderStyle.Thin);

        // Body & Total row assertions
        ws.Cells[2, 1].Style.Font.Name.Should().Be("B Nazanin");
        ws.Cells[2, 2].Style.Font.Name.Should().Be("B Nazanin");
        ws.Cells[2, 2].Style.HorizontalAlignment.Should().Be(ExcelHorizontalAlignment.Center);
        ws.Cells[2, 2].Style.Border.Bottom.Style.Should().Be(ExcelBorderStyle.Thin);

        ws.Cells[3, 1].Style.Font.Name.Should().Be("B Nazanin");
        ws.Cells[3, 2].Style.Font.Name.Should().Be("B Nazanin");
    }
}
