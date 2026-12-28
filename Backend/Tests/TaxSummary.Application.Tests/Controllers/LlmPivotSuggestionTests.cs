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

public class LlmPivotSuggestionTests
{
    private static readonly List<ReportColumnMetadataDto> SampleColumns =
    [
        new() { FieldName = "office_name", PersianLabel = "نام اداره", DataType = "string" },
        new() { FieldName = "tax_source", PersianLabel = "منبع مالیاتی", DataType = "string" },
        new() { FieldName = "fiscal_year", PersianLabel = "سال عملکرد", DataType = "number" },
        new() { FieldName = "assessed_tax", PersianLabel = "مالیات تشخیصی", DataType = "currency" },
    ];

    [Fact]
    public void Validator_ValidSpec_BuildsPivotQueryRequestDto()
    {
        var raw = new LlmPivotSuggestionRawDto
        {
            Supported = true,
            RowFields = ["office_name"],
            ColumnField = "tax_source",
            Values = [new LlmPivotValueRawDto { Field = "assessed_tax", Aggregation = "Sum", ShowAs = "PercentOfRowTotal" }],
            Filters = [new LlmPivotFilterRawDto { Field = "fiscal_year", Values = ["1403"], DateGranularity = "year" }],
            ExplanationFa = "جمع مالیات تشخیصی به تفکیک اداره و منبع"
        };

        var result = PivotSuggestionValidator.Validate(raw, SampleColumns);

        result.Supported.Should().BeTrue();
        result.RejectedFields.Should().BeEmpty();
        result.PivotRequest.Should().NotBeNull();
        result.PivotRequest!.RowFields.Should().ContainSingle(x => x.FieldName == "office_name");
        result.PivotRequest.ColumnFields.Should().ContainSingle(x => x.FieldName == "tax_source");
        result.PivotRequest.ValueFields.Should().ContainSingle(x => x.FieldName == "assessed_tax" && x.Aggregation == "Sum" && x.ShowAs == "PercentOfRowTotal");
        result.PivotRequest.PivotFilters.Should().ContainSingle(x => x.FieldName == "fiscal_year" && x.SelectedValues.Contains("1403"));
    }

    [Fact]
    public void Validator_InventedField_RejectsFieldSafely()
    {
        var raw = new LlmPivotSuggestionRawDto
        {
            Supported = true,
            RowFields = ["office_name", "fake_drop_table"],
            Values = [new LlmPivotValueRawDto { Field = "non_existent_amount", Aggregation = "Sum" }],
            ExplanationFa = "تست"
        };

        var result = PivotSuggestionValidator.Validate(raw, SampleColumns);

        result.Supported.Should().BeTrue();
        result.RejectedFields.Should().Contain("fake_drop_table");
        result.RejectedFields.Should().Contain("non_existent_amount");
        result.PivotRequest!.RowFields.Should().ContainSingle(x => x.FieldName == "office_name");
        result.PivotRequest.ValueFields.Should().BeEmpty();
    }

    [Fact]
    public void Validator_InvalidAggregation_RejectsValueField()
    {
        var raw = new LlmPivotSuggestionRawDto
        {
            Supported = true,
            RowFields = ["office_name"],
            Values = [new LlmPivotValueRawDto { Field = "assessed_tax", Aggregation = "EXECUTE_SQL" }],
            ExplanationFa = "تست"
        };

        var result = PivotSuggestionValidator.Validate(raw, SampleColumns);

        result.RejectedFields.Should().Contain("assessed_tax:EXECUTE_SQL");
        result.PivotRequest!.ValueFields.Should().BeEmpty();
    }

    [Fact]
    public void Validator_UnsupportedFlag_ReturnsSupportedFalse()
    {
        var raw = new LlmPivotSuggestionRawDto
        {
            Supported = false,
            ExplanationFa = "ستون درخواستی در گزارش وجود ندارد."
        };

        var result = PivotSuggestionValidator.Validate(raw, SampleColumns);

        result.Supported.Should().BeFalse();
        result.PivotRequest.Should().BeNull();
        result.ExplanationFa.Should().Contain("وجود ندارد");
    }

    [Fact]
    public async Task SuggestPivot_PassesJsonSchemaFormatAndThinkFalseToProvider()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmPivotTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        var mockReporting = new Mock<IExecutiveReportingService>();
        mockReporting.Setup(r => r.GetCatalogAsync("Admin", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<ReportDefinitionDto>
            {
                new() { Code = "REP_TEST", Title = "گزارش تست", Columns = SampleColumns }
            }));

        JsonElement? capturedFormat = null;
        bool? capturedThink = null;
        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                null,
                It.IsAny<JsonElement?>(),
                320,
                0.0,
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string, string?, JsonElement?, int, double, bool, CancellationToken>((_, _, _, fmt, _, _, think, _) =>
            {
                capturedFormat = fmt;
                capturedThink = think;
            })
            .ReturnsAsync(new LlmChatResult(
                true,
                """{"supported":true,"rowFields":["office_name"],"columnField":null,"values":[{"field":"assessed_tax","aggregation":"Sum"}],"filters":[],"explanationFa":"جمع مالیات تشخیصی ادارات"}""",
                "qwen3:14b",
                1400));

        var controller = new LlmAssistantController(
            mockLlm.Object,
            Options.Create(new OllamaOptions { Enabled = true, Model = "qwen3:14b" }),
            new Mock<IEmployeeReportService>().Object,
            new Mock<ITaxRefundService>().Object,
            mockReporting.Object,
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

        var result = await controller.SuggestPivot(
            new SuggestPivotRequest("REP_TEST", "جمع مالیات تشخیصی هر اداره"),
            CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        capturedFormat.HasValue.Should().BeTrue();
        capturedThink.Should().BeFalse();

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("supported").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("rejectedFields").GetArrayLength().Should().Be(0);
        (await db.LlmInteractionLogs.SingleAsync()).FeatureKey.Should().Be("suggest_pivot");
    }
}
