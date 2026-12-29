using FluentAssertions;
using TaxSummary.Domain.Common;
using Xunit;

namespace TaxSummary.Domain.Tests;

public class OfficeNameNormalizerTests
{
    [Theory]
    [InlineData("آغاجاری", "اداره امور مالياتي شهرستان آغاجاري")]
    [InlineData("دزفول", "مديريت امور مالياتي شهرستان دزفول")]
    [InlineData("حقوقی", "اداره حقوقي")]
    [InlineData("درآمد", "اداره درآمد")]
    [InlineData("روابط عمومی", "اداره روابط عمومي")]
    [InlineData("اداره منابع انسانی و رفاه", "اداره منابع انساني و رفاه")]
    [InlineData("مسجد سلیمان", "اداره امور مالياتي شهرستان مسجد سليمان")]
    [InlineData("هفتکل", "اداره امور مالياتي شهرستان هفتگل")]
    public void GetCanonicalKey_MatchesArabicAndPersianAndPrefixes(string first, string second)
    {
        var k1 = OfficeNameNormalizer.GetCanonicalKey(first);
        var k2 = OfficeNameNormalizer.GetCanonicalKey(second);

        k1.Should().NotBeNullOrEmpty();
        k1.Should().Be(k2);
    }

    [Theory]
    [InlineData("1601", "160100", "code:160100")]
    [InlineData("1602", "اداره امور مالياتي 160200شهرستان اهواز", "code:160200")]
    [InlineData("۱۶۰۹", "۱۶۰۹۰۰", "code:160900")]
    [InlineData("اداره امور مالياتي 161300 شهرستان اهواز (حسابرسي ويژه)", "161300", "code:161300")]
    [InlineData("آبادان31", "اداره امور مالياتي 163100 شهرستان آبادان", "code:163100")]
    [InlineData("دزفول26", "اداره امور مالياتي 162600 شهرستان دزفول", "code:162600")]
    [InlineData("ماهشهر43", "اداره امور مالياتي 164300 شهرستان بندر ماهشهر", "code:164300")]
    [InlineData("بندرامام48", "اداره امور مالياتي 164800 شهرستان بندر امام خميني", "code:164800")]
    public void GetCanonicalKey_MatchesNumberedOfficeVariants(string first, string second, string expectedKey)
    {
        OfficeNameNormalizer.GetCanonicalKey(first).Should().Be(expectedKey);
        OfficeNameNormalizer.GetCanonicalKey(second).Should().Be(expectedKey);
    }

    [Theory]
    [InlineData("160110")]
    [InlineData("160120")]
    [InlineData("160130")]
    [InlineData("160140")]
    [InlineData("160150")]
    [InlineData("۱۶۰۹۱۰")]
    [InlineData("")]
    [InlineData("   ")]
    public void GetCanonicalKey_SkipsAuditGroupAndBlankCodes(string input)
    {
        OfficeNameNormalizer.GetCanonicalKey(input).Should().BeEmpty();
    }

    [Theory]
    [InlineData("160100", true)]
    [InlineData("۱۶۲۲۰۰", true)]
    [InlineData("1601", false)]
    [InlineData("160110", false)]
    [InlineData("اداره امور مالياتي 160100شهرستان اهواز", false)]
    public void IsCanonicalSixDigitCode_IdentifiesExactSixDigitOfficeCodes(string input, bool expected)
    {
        OfficeNameNormalizer.IsCanonicalSixDigitCode(input).Should().Be(expected);
    }

    [Fact]
    public void PrefersPersianScript_DistinguishesArabicYehAndKaf()
    {
        OfficeNameNormalizer.PrefersPersianScript("آغاجاری").Should().BeTrue();
        OfficeNameNormalizer.PrefersPersianScript("اداره امور مالياتي شهرستان آغاجاري").Should().BeFalse();
    }
}
