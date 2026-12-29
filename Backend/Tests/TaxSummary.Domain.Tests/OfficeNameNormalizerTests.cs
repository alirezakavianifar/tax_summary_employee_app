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
    public void GetCanonicalKey_MatchesArabicAndPersianAndPrefixes(string first, string second)
    {
        var k1 = OfficeNameNormalizer.GetCanonicalKey(first);
        var k2 = OfficeNameNormalizer.GetCanonicalKey(second);

        k1.Should().NotBeNullOrEmpty();
        k1.Should().Be(k2);
    }

    [Theory]
    [InlineData("160100")]
    [InlineData("160110")]
    [InlineData("۱۶۰۹۰۰")]
    [InlineData("")]
    [InlineData("   ")]
    public void GetCanonicalKey_SkipsNumericAhvazOfficeAndGroupCodes(string input)
    {
        OfficeNameNormalizer.GetCanonicalKey(input).Should().BeEmpty();
    }

    [Fact]
    public void PrefersPersianScript_DistinguishesArabicYehAndKaf()
    {
        OfficeNameNormalizer.PrefersPersianScript("آغاجاری").Should().BeTrue();
        OfficeNameNormalizer.PrefersPersianScript("اداره امور مالياتي شهرستان آغاجاري").Should().BeFalse();
    }
}
