using FluentAssertions;
using TaxSummary.Application.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class LlmSafetyTests
{
    [Fact]
    public void PiiRedactor_MasksIranianIban_PreservesSurroundingText()
    {
        var input = "شماره شبا IR820540102680020817909002 برای پرداخت تایید شد.";

        var result = PiiRedactor.Redact(input);

        result.ReplacementCount.Should().Be(1);
        result.RedactedText.Should().Be("شماره شبا [IBAN_REDACTED] برای پرداخت تایید شد.");
    }

    [Fact]
    public void PiiRedactor_MasksMobileNumbers_LatinAndPersianDigits()
    {
        var input = "تلفن: 09123456789 و همراه دیگر: ۰۹۳۵۱۲۳۴۵۶۷";

        var result = PiiRedactor.Redact(input);

        result.ReplacementCount.Should().Be(2);
        result.RedactedText.Should().NotContain("09123456789");
        result.RedactedText.Should().NotContain("09351234567");
        result.RedactedText.Should().Contain("[MOBILE_REDACTED]");
    }

    [Fact]
    public void PiiRedactor_MasksLabeledNationalId()
    {
        var input = "مودی با کد ملی: 0012345678 و شناسه ملی 10100430706 بررسی شد.";

        var result = PiiRedactor.Redact(input);

        result.ReplacementCount.Should().Be(2);
        result.RedactedText.Should().Be("مودی با کد ملی: [ID_REDACTED] و شناسه ملی [ID_REDACTED] بررسی شد.");
    }

    [Fact]
    public void PiiRedactor_LeavesNormalTextUntouched()
    {
        var input = "جمع مالیات تشخیصی در سال ۱۴۰۳ برابر با ۴۵۰,۰۰۰,۰۰۰ ریال است.";

        var result = PiiRedactor.Redact(input);

        result.ReplacementCount.Should().Be(0);
        result.RedactedText.Should().Contain("450,000,000");
    }

    [Fact]
    public void NumericFidelityValidator_WhenAllNumbersMatchGroundTruth_ReturnsFaithful()
    {
        var groundTruth = """{"totalPaidRials": 2500000000, "delayMonths": 4, "fiscalYear": "1402"}""";
        var generated = "در سال عملکرد ۱۴۰۲ مبلغ ۲,۵۰۰,۰۰۰,۰۰۰ ریال پرداخت شده است.";

        var result = NumericFidelityValidator.Validate(generated, groundTruth);

        result.IsFaithful.Should().BeTrue();
        result.UnmatchedNumbers.Should().BeEmpty();
    }

    [Fact]
    public void NumericFidelityValidator_WhenHallucinatedNumberPresent_FlagsUnmatched()
    {
        var groundTruth = """{"principalRefundRials": 450000000, "fiscalYear": "1402"}""";
        var generated = "مبلغ اصل استرداد ۴۵۰,۰۰۰,۰۰۰ ریال مربوط به سال ۱۴۰۲ و با نامه شماره ۹۸۷۶۵ است.";

        var result = NumericFidelityValidator.Validate(generated, groundTruth);

        result.IsFaithful.Should().BeFalse();
        result.UnmatchedNumbers.Should().ContainSingle().Which.Should().Be("98765");
    }
}
