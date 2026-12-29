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
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class LlmTaxDebtTests
{
    private static (LlmAssistantController Controller, Mock<ILlmProvider> Llm) CreateController()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmTaxDebt_{Guid.NewGuid()}")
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

        return (controller, llm);
    }

    [Fact]
    public async Task ClassifyTaxDebtCredits_RegexMatchedRows_BypassLlmCompletely()
    {
        var (controller, llm) = CreateController();

        var action = await controller.ClassifyTaxDebtCredits(new ClassifyTaxDebtCreditsRequest(new List<CreditClassificationCandidateDto>
        {
            new("تخصیص مجدد", "انتقال از دوره قبل"),
            new("تعدیلات", "اصلاح سند"),
            new("واریز بانکی", "فیش بانک ملی")
        }), CancellationToken.None);

        action.Should().BeOfType<OkObjectResult>();
        llm.Verify(l => l.ChatAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
            It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ClassifyTaxDebtCredits_DeduplicatesUnclassifiedDescriptions()
    {
        var (controller, llm) = CreateController();
        string? capturedPrompt = null;

        llm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
                It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string?, JsonElement?, int, double, bool, CancellationToken>((_, u, _, _, _, _, _, _) => capturedPrompt = u)
            .ReturnsAsync(new LlmChatResult(true,
                "{\"items\":[{\"key\":\"سایر|مورد خاص\",\"category\":\"offset\",\"confidence\":0.8,\"reasonFa\":\"مورد تهاتری\"}]}",
                "qwen3:14b", 100, null));

        var action = await controller.ClassifyTaxDebtCredits(new ClassifyTaxDebtCreditsRequest(new List<CreditClassificationCandidateDto>
        {
            new("سایر", "مورد خاص"),
            new("سایر", "مورد خاص"),
            new("سایر", "مورد خاص")
        }), CancellationToken.None);

        var ok = action.Should().BeOfType<OkObjectResult>().Subject;
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        doc.RootElement.GetProperty("uniqueUnclassifiedCount").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("llmSuggestedCount").GetInt32().Should().Be(1);
        capturedPrompt.Should().NotBeNull();
    }

    [Fact]
    public void ParseSqlMappingSuggestions_RejectsInventedTargetFields()
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "col_a", "col_b" };
        var raw = "{\"mappings\":[{\"columnName\":\"col_a\",\"suggestedField\":\"nationalId\",\"confidence\":0.95,\"reasonFa\":\"ملی\"},{\"columnName\":\"col_b\",\"suggestedField\":\"inventedField\",\"confidence\":0.9,\"reasonFa\":\"bad\"}]}";

        var (accepted, rejected) = TaxDebtLlmClassifier.ParseSqlMappingSuggestions(raw, allowed);

        accepted.Should().ContainSingle(x => x.ColumnName == "col_a" && x.SuggestedField == "nationalId");
        rejected.Should().ContainSingle(x => x == "col_b");
    }
}
