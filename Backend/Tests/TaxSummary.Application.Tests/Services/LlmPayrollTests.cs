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
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class LlmPayrollTests
{
    private static (LlmAssistantController Controller, TaxSummaryDbContext Db, Mock<ILlmProvider> Llm) CreateController()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmPayroll_{Guid.NewGuid()}")
            .Options;
        var db = new TaxSummaryDbContext(options);

        var llm = new Mock<ILlmProvider>();
        var controller = new LlmAssistantController(
            llm.Object,
            Options.Create(new OllamaOptions { Enabled = true, Model = "qwen3:14b" }),
            new Mock<IEmployeeReportService>().Object,
            new Mock<ITaxRefundService>().Object,
            new Mock<IExecutiveReportingService>().Object,
            new Mock<IAuditorPerformanceService>().Object,
            db,
            NullLogger<LlmAssistantController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(ClaimTypes.Name, "tester"),
                        new Claim(ClaimTypes.Role, "Admin")
                    }, "TestAuth"))
                }
            }
        };

        return (controller, db, llm);
    }

    [Fact]
    public async Task GetPayrollCycleBriefing_ReturnsReadOnlySummary_WithoutMutatingCycleStatus()
    {
        var (controller, db, llm) = CreateController();
        var cycle = PayrollCycle.Create("دوره آزمایشی", "Overtime", 1404, 10, Guid.NewGuid());
        db.PayrollCycles.Add(cycle);
        db.PayrollValidationRules.Add(PayrollValidationRules.CreateDefault());
        await db.SaveChangesAsync();

        llm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
                It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "دوره در وضعیت Draft است.", "qwen3:14b", 90, null));

        var action = await controller.GetPayrollCycleBriefing(
            new PayrollCycleBriefingRequest(cycle.Id), CancellationToken.None);

        action.Should().BeOfType<OkObjectResult>();
        var reloaded = await db.PayrollCycles.AsNoTracking().SingleAsync(c => c.Id == cycle.Id);
        reloaded.Status.Should().Be(PayrollCycleStatus.Draft);
    }

    [Fact]
    public async Task AskPayrollRuleQuestion_InjectsAuthoritativeRulesFromDb()
    {
        var (controller, db, llm) = CreateController();
        var rules = PayrollValidationRules.CreateDefault();
        rules.Update(95, 115, true, 25, true, 80, false, 30);
        db.PayrollValidationRules.Add(rules);
        await db.SaveChangesAsync();

        string? capturedPrompt = null;
        llm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
                It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string?, JsonElement?, int, double, bool, CancellationToken>((_, u, _, _, _, _, _, _) => capturedPrompt = u)
            .ReturnsAsync(new LlmChatResult(true, "سقف اضافه کار استاندارد 95 ساعت است.", "qwen3:14b", 75, null));

        var action = await controller.AskPayrollRuleQuestion(
            new PayrollRuleQaRequest("سقف اضافه کار چقدر است؟"), CancellationToken.None);

        action.Should().BeOfType<OkObjectResult>();
        capturedPrompt.Should().Contain("95");
        capturedPrompt.Should().Contain("115");
    }
}
