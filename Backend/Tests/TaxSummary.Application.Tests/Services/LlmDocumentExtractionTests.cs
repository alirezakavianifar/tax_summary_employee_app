using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TaxSummary.Api.Controllers;
using TaxSummary.Domain.Common;
using TaxSummary.Application.DTOs.TaxRefund;
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class LlmDocumentExtractionTests
{
    private static byte[] BuildTextPdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText(text, 12, new PdfPoint(50, 750), font);
        return builder.Build();
    }

    private static (LlmAssistantController Controller, Mock<ILlmProvider> Llm, Mock<ITaxRefundService> Refunds)
        CreateController(bool enabled = true)
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmDocExt_{Guid.NewGuid()}")
            .Options;
        var db = new TaxSummaryDbContext(options);

        var llm = new Mock<ILlmProvider>();
        var reports = new Mock<IEmployeeReportService>();
        var refunds = new Mock<ITaxRefundService>();
        var exec = new Mock<IExecutiveReportingService>();
        var auditor = new Mock<IAuditorPerformanceService>();

        var controller = new LlmAssistantController(
            llm.Object,
            Options.Create(new OllamaOptions { Enabled = enabled, Model = "qwen3:14b" }),
            reports.Object,
            refunds.Object,
            exec.Object,
            auditor.Object,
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

        return (controller, llm, refunds);
    }

    [Fact]
    public void RefundDocumentTextExtractor_DetectsScannedOrEmptyPdf()
    {
        var pdfBytes = BuildTextPdf("Hi");
        using var ms = new MemoryStream(pdfBytes);

        var result = RefundDocumentTextExtractor.ExtractFromStream(ms);

        result.LooksScanned.Should().BeTrue();
        result.PageCount.Should().Be(1);
        result.Warning.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ExtractDocumentMetadata_ReturnsNotFound_WhenDocumentMissing()
    {
        var (controller, llm, refunds) = CreateController();
        refunds.Setup(r => r.GetDocumentStreamAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<(Stream, string, string)>("Document not found"));

        var actionResult = await controller.ExtractDocumentMetadata(
            new ExtractDocumentMetadataRequest(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        actionResult.Should().BeOfType<NotFoundObjectResult>();
        llm.Verify(l => l.ChatAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<System.Text.Json.JsonElement?>(),
            It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ExtractDocumentMetadata_ParsesJson_AndFlagsUnmatchedNumbers()
    {
        var (controller, llm, refunds) = CreateController();
        var pdfBytes = BuildTextPdf("Official Tax Refund Inquiry Letter No 12345 Date 1404/05/12 Amount 5000000 Rials");

        refunds.Setup(r => r.GetDocumentStreamAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<(Stream, string, string)>((new MemoryStream(pdfBytes), "application/pdf", "test.pdf")));

        llm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<System.Text.Json.JsonElement?>(),
                It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(
                Success: true,
                Content: "```json\n{\"letterNumber\":\"12345\",\"issueDateJalali\":\"1404/05/12\",\"issuingAuthority\":\"Tax Office\",\"amountRials\":9999999,\"documentTypeSuggestion\":\"Letter\",\"shortSummary\":\"Test summary\"}\n```",
                Model: "qwen3:14b",
                DurationMs: 120,
                Error: null));

        var actionResult = await controller.ExtractDocumentMetadata(
            new ExtractDocumentMetadataRequest(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        var ok = actionResult.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<ExtractedDocumentMetadataDto>().Subject;
        dto.ExtractedByLlm.Should().BeTrue();
        dto.LetterNumber.Should().Be("12345");
        dto.AmountRials.Should().Be(9999999);
        dto.Warnings.Should().Contain(w => w.Contains("9999999"));
    }

    [Fact]
    public async Task ExtractDocumentMetadata_HandlesMalformedLlmJsonGracefully()
    {
        var (controller, llm, refunds) = CreateController();
        var pdfBytes = BuildTextPdf("Official Tax Refund Inquiry Letter No 67890 Date 1404/06/01 Amount 2500000 Rials");

        refunds.Setup(r => r.GetDocumentStreamAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<(Stream, string, string)>((new MemoryStream(pdfBytes), "application/pdf", "test.pdf")));

        llm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<System.Text.Json.JsonElement?>(),
                It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(
                Success: true,
                Content: "Not valid JSON at all",
                Model: "qwen3:14b",
                DurationMs: 80,
                Error: null));

        var actionResult = await controller.ExtractDocumentMetadata(
            new ExtractDocumentMetadataRequest(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        var ok = actionResult.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<ExtractedDocumentMetadataDto>().Subject;
        dto.ExtractedByLlm.Should().BeTrue();
        dto.Warnings.Should().NotBeEmpty();
    }
}
