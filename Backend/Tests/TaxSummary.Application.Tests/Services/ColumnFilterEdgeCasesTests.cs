using FluentAssertions;
using TaxSummary.Infrastructure.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class ColumnFilterEdgeCasesTests
{
    [Fact]
    public void BuildSearchTermVariants_GeneratesPersianAndArabicScriptVariants()
    {
        var variants = SqlServerReportService.BuildSearchTermVariants("مالیاتی");

        variants.Should().Contain("مالیاتی");
        variants.Should().Contain("مالياتي");
    }

    [Fact]
    public void BuildSearchTermVariants_GeneratesPersianAndEnglishDigitVariants()
    {
        var fromPersian = SqlServerReportService.BuildSearchTermVariants("۱۶۰۱");
        fromPersian.Should().Contain("۱۶۰۱");
        fromPersian.Should().Contain("1601");

        var fromEnglish = SqlServerReportService.BuildSearchTermVariants("1603");
        fromEnglish.Should().Contain("1603");
        fromEnglish.Should().Contain("۱۶۰۳");
    }

    [Fact]
    public void BuildSearchTermVariants_HandlesBlankInput()
    {
        SqlServerReportService.BuildSearchTermVariants("   ").Should().BeEmpty();
    }
}
