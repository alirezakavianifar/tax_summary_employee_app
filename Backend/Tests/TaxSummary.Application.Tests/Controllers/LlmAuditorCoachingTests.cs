using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TaxSummary.Api.Controllers;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Controllers;

public class LlmAuditorCoachingTests
{
    private static SrsEmployeeScorecardDto SampleScorecard() => new()
    {
        AuditorName = "حسابرس نمونه",
        OfficeName = "اهواز",
        TotalCases = 40,
        TotalScore = 82.5m,
        TotalPositivePoints = 90m,
        TotalNegativeDeductions = -7.5m,
        ProvincialRank = 12,
        PerformanceTier = "B",
        TierTitleFa = "مطلوب",
        PeriodLabelFa = "آبان ۱۴۰۵",
        Indicators =
        [
            new() { IndicatorCode = "FR-01", IndicatorTitle = "صدور برگ تشخیص", IsNegative = false, TotalPoints = 45m },
            new() { IndicatorCode = "FR-07", IndicatorTitle = "تاخیر صدور", IsNegative = true, TotalPoints = -7.5m }
        ]
    };

    private static LlmAssistantController CreateController(
        ILlmProvider llm,
        IAuditorPerformanceService auditorService,
        TaxSummaryDbContext db)
    {
        var controller = new LlmAssistantController(
            llm,
            Options.Create(new OllamaOptions { Enabled = true, Model = "qwen3:14b" }),
            new Mock<IEmployeeReportService>().Object,
            new Mock<ITaxRefundService>().Object,
            new Mock<IExecutiveReportingService>().Object,
            auditorService,
            db,
            NullLogger<LlmAssistantController>.Instance);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Role, "Manager")
                ], "TestAuth"))
            }
        };

        return controller;
    }

    [Fact]
    public async Task AuditorCoaching_UsesDeterministicScorecardAndCachesRepeatCalls()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmCoachTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        var mockAuditor = new Mock<IAuditorPerformanceService>();
        mockAuditor.Setup(a => a.GetAuditorSrsScorecardAsync("حسابرس نمونه", null, null, It.IsAny<CancellationToken>(), null, null, null))
            .ReturnsAsync(Result.Success(SampleScorecard()));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), null, null, 260, 0.15, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "با امتیاز کل 82.5 و رتبه 12 عملکرد مطلوبی ثبت شده است.", "qwen3:14b", 1100));

        var controller = CreateController(mockLlm.Object, mockAuditor.Object, db);
        var req = new AuditorCoachingRequest("حسابرس نمونه");

        var first = await controller.AuditorCoaching(req, CancellationToken.None) as OkObjectResult;
        var second = await controller.AuditorCoaching(req, CancellationToken.None) as OkObjectResult;

        first.Should().NotBeNull();
        second.Should().NotBeNull();
        using var d1 = JsonDocument.Parse(JsonSerializer.Serialize(first!.Value));
        using var d2 = JsonDocument.Parse(JsonSerializer.Serialize(second!.Value));
        d1.RootElement.GetProperty("cached").GetBoolean().Should().BeFalse();
        d2.RootElement.GetProperty("cached").GetBoolean().Should().BeTrue();
        mockLlm.Verify(l => l.ChatAsync(
            It.IsAny<string>(), It.IsAny<string>(), null, null, 260, 0.15, false, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AuditorCoaching_WhenHallucinatedScoreReturned_FlagsUnmatchedNumber()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmCoachTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        var mockAuditor = new Mock<IAuditorPerformanceService>();
        mockAuditor.Setup(a => a.GetAuditorSrsScorecardAsync("حسابرس نمونه", null, null, It.IsAny<CancellationToken>(), null, null, null))
            .ReturnsAsync(Result.Success(SampleScorecard()));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), null, null, 260, 0.15, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "امتیاز کل 99.9 و رتبه 12 ثبت شده است.", "qwen3:14b", 950));

        var controller = CreateController(mockLlm.Object, mockAuditor.Object, db);

        var result = await controller.AuditorCoaching(new AuditorCoachingRequest("حسابرس نمونه"), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        var warnings = doc.RootElement.GetProperty("warningUnmatchedNumbers").EnumerateArray().Select(e => e.GetString()).ToArray();
        warnings.Should().Contain("99.9");
    }
}
