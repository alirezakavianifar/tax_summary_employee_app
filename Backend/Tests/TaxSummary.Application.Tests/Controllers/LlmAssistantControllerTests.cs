using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TaxSummary.Api.Attributes;
using TaxSummary.Api.Controllers;
using TaxSummary.Application.DTOs.TaxRefund;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Controllers;

public class LlmAssistantControllerTests
{
    private static TaxSummaryDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmControllerTest_{Guid.NewGuid()}")
            .Options;
        return new TaxSummaryDbContext(options);
    }

    private static LlmAssistantController CreateController(
        ILlmProvider llm,
        OllamaOptions ollamaOptions,
        TaxSummary.Application.Services.IEmployeeReportService? reportService = null,
        TaxSummaryDbContext? dbContext = null,
        TaxSummary.Application.Services.ITaxRefundService? taxRefundService = null)
    {
        var controller = new LlmAssistantController(
            llm,
            Options.Create(ollamaOptions),
            reportService ?? new Mock<TaxSummary.Application.Services.IEmployeeReportService>().Object,
            taxRefundService ?? new Mock<TaxSummary.Application.Services.ITaxRefundService>().Object,
            dbContext ?? CreateInMemoryDb(),
            NullLogger<LlmAssistantController>.Instance);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Name, "admin"),
                    new Claim(ClaimTypes.Role, "Admin")
                ], "TestAuth"))
            }
        };

        return controller;
    }

    [Fact]
    public async Task Health_WhenDisabled_ReturnsEnabledFalseHealthyFalseWithoutCallingProvider()
    {
        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        using var db = CreateInMemoryDb();
        var controller = CreateController(
            mockLlm.Object,
            new OllamaOptions { Enabled = false, Model = "qwen3:14b", EmbeddingModel = "qwen3-embedding:0.6b" },
            dbContext: db);

        var result = await controller.Health(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("enabled").GetBoolean().Should().BeFalse();
        doc.RootElement.GetProperty("healthy").GetBoolean().Should().BeFalse();
        doc.RootElement.GetProperty("model").GetString().Should().Be("qwen3:14b");
        doc.RootElement.GetProperty("embeddingModel").GetString().Should().Be("qwen3-embedding:0.6b");
        mockLlm.Verify(x => x.IsHealthyAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Health_WhenEnabledAndHealthy_ReturnsEnabledTrueHealthyTrue()
    {
        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(x => x.IsHealthyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        using var db = CreateInMemoryDb();
        var controller = CreateController(
            mockLlm.Object,
            new OllamaOptions { Enabled = true, Model = "qwen3:14b", EmbeddingModel = "qwen3-embedding:0.6b" },
            dbContext: db);

        var result = await controller.Health(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("enabled").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("healthy").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Health_WhenEnabledAndUnhealthy_ReturnsEnabledTrueHealthyFalse()
    {
        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(x => x.IsHealthyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true }, dbContext: db);

        var result = await controller.Health(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("enabled").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("healthy").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void Controller_HasAuthorizeEnableRateLimitingLlmPolicyAndRequireModuleAccessAttributes()
    {
        var type = typeof(LlmAssistantController);

        type.GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();

        var rateLimit = type.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimit.Should().NotBeNull();
        rateLimit!.PolicyName.Should().Be("LlmPolicy");

        var moduleAccess = type.GetCustomAttribute<RequireModuleAccessAttribute>();
        moduleAccess.Should().NotBeNull();
        moduleAccess!.Arguments.Should().Contain("action_ai_assistant");
    }

    [Fact]
    public async Task RequireModuleAccessFilter_WhenNonAdminRoleDenied_Returns403Forbidden()
    {
        var mockRepo = new Mock<IMenuSettingsRepository>();
        var setting = MenuSetting.Create(
            "action_ai_assistant",
            "دستیار هوش مصنوعی محلی",
            "/admin/ai",
            "module_admin",
            "Sparkles",
            true,
            true,
            6,
            null,
            null,
            "Admin");
        mockRepo.Setup(r => r.GetByKeyAsync("action_ai_assistant", It.IsAny<CancellationToken>()))
            .ReturnsAsync(setting);

        var filter = new RequireModuleAccessFilter(
            "action_ai_assistant",
            mockRepo.Object,
            NullLogger<RequireModuleAccessFilter>.Instance);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Role, "Employee")
            ], "TestAuth"))
        };

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var executingContext = new ActionExecutingContext(
            actionContext,
            [],
            new Dictionary<string, object?>(),
            new object());

        var nextCalled = false;
        await filter.OnActionExecutionAsync(executingContext, () =>
        {
            nextCalled = true;
            return Task.FromResult<ActionExecutedContext>(null!);
        });

        nextCalled.Should().BeFalse();
        var objectResult = executingContext.Result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task DraftStatus_WhenProviderReturnsFaithfulDraft_ReturnsOkWithNoWarningsAndLogsInteraction()
    {
        var reportId = Guid.NewGuid();
        var mockReports = new Mock<TaxSummary.Application.Services.IEmployeeReportService>();
        mockReports.Setup(s => s.GenerateDescriptionAsync(reportId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success("همکار گرامی با ۱۲ سال سابقه خدمت در سال ۱۴۰۴ فعالیت داشته است."));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                null,
                320,
                0.15,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "ایشان با ۱۲ سال سابقه خدمت در سال ۱۴۰۴ عملکرد مطلوبی داشته‌اند.", "qwen3:14b", 1250));

        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true, Model = "qwen3:14b" }, mockReports.Object, db);

        var result = await controller.DraftStatus(new DraftStatusRequest(reportId), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("warningUnmatchedNumbers").GetArrayLength().Should().Be(0);
        doc.RootElement.GetProperty("durationMs").GetInt64().Should().Be(1250);

        var logged = await db.LlmInteractionLogs.SingleAsync();
        logged.FeatureKey.Should().Be("draft_status");
        logged.Succeeded.Should().BeTrue();
        logged.Model.Should().Be("qwen3:14b");
    }

    [Fact]
    public async Task DraftStatus_WhenProviderHallucinatesNumber_ReturnsWarningUnmatchedNumbers()
    {
        var reportId = Guid.NewGuid();
        var mockReports = new Mock<TaxSummary.Application.Services.IEmployeeReportService>();
        mockReports.Setup(s => s.GenerateDescriptionAsync(reportId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success("همکار گرامی با ۱۲ سال سابقه خدمت."));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                null,
                320,
                0.15,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "ایشان با ۱۲ سال سابقه و ۲۵۰ ساعت اضافه‌کاری فعالیت داشته‌اند.", "qwen3:14b", 900));

        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true, Model = "qwen3:14b" }, mockReports.Object, db);

        var result = await controller.DraftStatus(new DraftStatusRequest(reportId), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        var warnings = doc.RootElement.GetProperty("warningUnmatchedNumbers").EnumerateArray().Select(e => e.GetString()).ToArray();
        warnings.Should().ContainSingle().Which.Should().Be("250");
    }

    [Fact]
    public async Task DraftStatus_WhenProviderUnavailable_Returns503AndLogsFailure()
    {
        var reportId = Guid.NewGuid();
        var mockReports = new Mock<TaxSummary.Application.Services.IEmployeeReportService>();
        mockReports.Setup(s => s.GenerateDescriptionAsync(reportId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success("همکار گرامی با ۱۲ سال سابقه خدمت."));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                null,
                320,
                0.15,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(false, string.Empty, null, 100, "connection refused"));

        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true, Model = "qwen3:14b" }, mockReports.Object, db);

        var result = await controller.DraftStatus(new DraftStatusRequest(reportId), CancellationToken.None) as ObjectResult;

        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);

        var logged = await db.LlmInteractionLogs.SingleAsync();
        logged.Succeeded.Should().BeFalse();
        logged.ErrorCode.Should().Be("connection refused");
    }

    [Fact]
    public async Task DraftJustificationSection_WithInvalidSection_Returns400BadRequest()
    {
        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true });

        var result = await controller.DraftJustificationSection(
            new DraftJustificationSectionRequest(Guid.NewGuid(), "unknownSection"),
            CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task DraftJustificationSection_WhenFaithful_ReturnsOkWithNoWarningsAndLogsInteraction()
    {
        var caseId = Guid.NewGuid();
        var mockRefund = new Mock<TaxSummary.Application.Services.ITaxRefundService>();
        mockRefund.Setup(s => s.GenerateDefaultDraftAsync(caseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new JustificationReportDto
            {
                LegalGroundsAndReasoning = "بر اساس مواد ۲۴۲ و ۲۴۳ قانون مالیات‌های مستقیم مبلغ ۴۵۰,۰۰۰,۰۰۰ ریال قابل استرداد است."
            }));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                null,
                250,
                0.15,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "مستند به مواد ۲۴۲ و ۲۴۳ ق.م.م مبلغ ۴۵۰,۰۰۰,۰۰۰ ریال قابل استرداد می‌باشد.", "qwen3:14b", 1100));

        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true, Model = "qwen3:14b" }, dbContext: db, taxRefundService: mockRefund.Object);

        var result = await controller.DraftJustificationSection(
            new DraftJustificationSectionRequest(caseId, "legalGroundsAndReasoning"),
            CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("section").GetString().Should().Be("legalGroundsAndReasoning");
        doc.RootElement.GetProperty("warningUnmatchedNumbers").GetArrayLength().Should().Be(0);

        var logged = await db.LlmInteractionLogs.SingleAsync();
        logged.FeatureKey.Should().Be("draft_justification:legalGroundsAndReasoning");
        logged.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task DraftJustificationSection_WhenHallucinatedNumber_FlagsWarningUnmatchedNumbers()
    {
        var caseId = Guid.NewGuid();
        var mockRefund = new Mock<TaxSummary.Application.Services.ITaxRefundService>();
        mockRefund.Setup(s => s.GenerateDefaultDraftAsync(caseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new JustificationReportDto
            {
                AuditorConclusion = "مانده خالص قابل استرداد مبلغ ۴۵۰,۰۰۰,۰۰۰ ریال است."
            }));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                null,
                250,
                0.15,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "مانده خالص قابل استرداد مبلغ ۴۵۰,۰۰۰,۰۰۰ ریال طبق نامه ۹۸۷۶۵ است.", "qwen3:14b", 950));

        using var db = CreateInMemoryDb();
        var controller = CreateController(mockLlm.Object, new OllamaOptions { Enabled = true, Model = "qwen3:14b" }, dbContext: db, taxRefundService: mockRefund.Object);

        var result = await controller.DraftJustificationSection(
            new DraftJustificationSectionRequest(caseId, "auditorConclusion"),
            CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        var warnings = doc.RootElement.GetProperty("warningUnmatchedNumbers").EnumerateArray().Select(e => e.GetString()).ToArray();
        warnings.Should().ContainSingle().Which.Should().Be("98765");
    }
}
