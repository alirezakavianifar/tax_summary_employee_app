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

namespace TaxSummary.Application.Tests.Controllers;

public class LlmColumnMappingTests
{
    private static LlmAssistantController CreateController(ILlmProvider llm, TaxSummaryDbContext db)
    {
        var controller = new LlmAssistantController(
            llm,
            Options.Create(new OllamaOptions { Enabled = true, Model = "qwen3:14b" }),
            new Mock<IEmployeeReportService>().Object,
            new Mock<ITaxRefundService>().Object,
            new Mock<IExecutiveReportingService>().Object,
            new Mock<IAuditorPerformanceService>().Object,
            db,
            NullLogger<LlmAssistantController>.Instance);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Role, "Admin")
                ], "TestAuth"))
            }
        };

        return controller;
    }

    [Fact]
    public async Task SuggestColumnMapping_WhenAllColumnsMatchedDeterministically_NeverCallsLlmProvider()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmColMapTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);
        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        var controller = CreateController(mockLlm.Object, db);

        var req = new SuggestColumnMappingRequest(
        [
            new("c_01", "نام حسابرس"),
            new("c_02", "نام اداره سنیم")
        ]);

        var result = await controller.SuggestColumnMapping(req, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("deterministicCount").GetInt32().Should().Be(2);
        doc.RootElement.GetProperty("llmSuggestedCount").GetInt32().Should().Be(0);
        mockLlm.Verify(l => l.ChatAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
            It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SuggestColumnMapping_SendsOnlyUnmappedHeadersAndPreservesDeterministicMatches()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmColMapTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        string? capturedPayload = null;
        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                It.IsAny<JsonElement?>(),
                320,
                0.0,
                false,
                It.IsAny<CancellationToken>()))
            .Callback<string, string, string?, JsonElement?, int, double, bool, CancellationToken>((_, user, _, _, _, _, _, _) => capturedPayload = user)
            .ReturnsAsync(new LlmChatResult(
                true,
                """{"mappings":[{"fieldName":"c_unknown","suggestedRole":"final_tax","confidence":0.85,"reasonFa":"عنوان به مبلغ نهایی اشاره دارد"}]}""",
                "qwen3:14b",
                1200));

        var controller = CreateController(mockLlm.Object, db);
        var req = new SuggestColumnMappingRequest(
        [
            new("c_01", "نام حسابرس"),
            new("c_unknown", "مبلغ برگ آخر", "450000000")
        ]);

        var result = await controller.SuggestColumnMapping(req, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        capturedPayload.Should().NotBeNull();
        capturedPayload.Should().NotContain("c_01");
        capturedPayload.Should().Contain("c_unknown");

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("deterministicCount").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("llmSuggestedCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public void Validator_CoercesUnknownRoleAndLowConfidenceToUnknown()
    {
        var raw = new LlmColumnMappingRawResponseDto
        {
            Mappings =
            [
                new() { FieldName = "c_1", SuggestedRole = "invented_role", Confidence = 0.95, ReasonFa = "تست" },
                new() { FieldName = "c_2", SuggestedRole = "office_name", Confidence = 0.45, ReasonFa = "کم" },
                new() { FieldName = "c_3", SuggestedRole = "tax_source", Confidence = 0.80, ReasonFa = "خوب" },
                new() { FieldName = "c_not_allowed", SuggestedRole = "tax_source", Confidence = 0.99, ReasonFa = "خارج از لیست" }
            ]
        };

        var result = ColumnMappingSuggestionValidator.Validate(
            raw,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "c_1", "c_2", "c_3" });

        result.Should().HaveCount(3);
        result.Single(x => x.FieldName == "c_1").SuggestedRole.Should().Be("unknown");
        result.Single(x => x.FieldName == "c_2").SuggestedRole.Should().Be("unknown");
        result.Single(x => x.FieldName == "c_3").SuggestedRole.Should().Be("tax_source");
    }
}
