using FluentAssertions;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class ReportUpdateDateExtractorTests
{
    [Theory]
    [InlineData("col1", "تاریخ بروزرسانی")]
    [InlineData("col2", "تاریخ به‌روزرسانی")]
    [InlineData("LastUpdated", "آخرین تغییر")]
    [InlineData("updated_at", "زمان")]
    public void FindUpdateDateColumn_AutoDetectsPersianAndEnglishColumns(string fieldName, string label)
    {
        var cols = new List<ReportColumnMetadataDto>
        {
            new() { FieldName = "tin", PersianLabel = "تین سنیم" },
            new() { FieldName = fieldName, PersianLabel = label }
        };

        var found = ReportUpdateDateExtractor.FindUpdateDateColumn(cols);
        found.Should().NotBeNull();
        found!.FieldName.Should().Be(fieldName);
    }

    [Fact]
    public void FindUpdateDateColumn_ReturnsNull_WhenNoUpdateDateColumnExists()
    {
        var cols = new List<ReportColumnMetadataDto>
        {
            new() { FieldName = "tin", PersianLabel = "تین سنیم" },
            new() { FieldName = "fiscalYear", PersianLabel = "سال عملکرد" },
            new() { FieldName = "filingDate", PersianLabel = "تاریخ اظهارنامه" }
        };

        ReportUpdateDateExtractor.FindUpdateDateColumn(cols).Should().BeNull();
    }

    [Fact]
    public void FindUpdateDateColumn_HonorsExplicitOverrideAndNone()
    {
        var cols = new List<ReportColumnMetadataDto>
        {
            new() { FieldName = "updated_at", PersianLabel = "تاریخ بروزرسانی" },
            new() { FieldName = "custom_dt", PersianLabel = "تاریخ سفارشی" }
        };

        ReportUpdateDateExtractor.FindUpdateDateColumn(cols, "none").Should().BeNull();
        ReportUpdateDateExtractor.FindUpdateDateColumn(cols, "custom_dt")?.FieldName.Should().Be("custom_dt");
    }

    [Fact]
    public void ExtractLatestDateUtc_ParsesJalaliPersianAndEnglishDigits_AndIgnoresInvalidDates()
    {
        var now = new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        var rows = new List<Dictionary<string, object?>>
        {
            new() { ["dt"] = "۱۴۰۵-۰۹-۰۸" },
            new() { ["dt"] = "1405/10/08" },
            new() { ["dt"] = "۱۴۰۵-۱۰-۰۸" },
            new() { ["dt"] = "invalid-date" },
            new() { ["dt"] = "1499-01-01" } // future date rejected
        };

        var latest = ReportUpdateDateExtractor.ExtractLatestDateUtc(rows, "dt", now);
        latest.Should().NotBeNull();
        latest!.Value.Year.Should().Be(2026);
        latest.Value.Month.Should().Be(12);
        latest.Value.Day.Should().Be(29);
    }
}
