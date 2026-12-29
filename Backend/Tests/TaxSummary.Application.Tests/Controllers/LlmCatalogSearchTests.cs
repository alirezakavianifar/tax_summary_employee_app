using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Enums;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Controllers;

public class LlmCatalogSearchTests
{
    private static TaxSummaryDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmCatalogTest_{Guid.NewGuid()}")
            .Options;
        return new TaxSummaryDbContext(options);
    }

    private static LlmAssistantController CreateController(
        ILlmProvider llm,
        IExecutiveReportingService reporting,
        TaxSummaryDbContext db,
        string role = "Manager")
    {
        var controller = new LlmAssistantController(
            llm,
            Options.Create(new OllamaOptions { Enabled = true, EmbeddingModel = "qwen3-embedding:0.6b" }),
            new Mock<IEmployeeReportService>().Object,
            new Mock<ITaxRefundService>().Object,
            reporting,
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
                    new Claim(ClaimTypes.Name, "tester"),
                    new Claim(ClaimTypes.Role, role)
                ], "TestAuth"))
            }
        };

        return controller;
    }

    [Fact]
    public void VectorSimilarity_IdenticalNormalizedVectors_ReturnsOne()
    {
        var v = VectorSimilarity.Normalize([3f, 4f]);
        VectorSimilarity.CosineSimilarity(v, v).Should().BeApproximately(1.0, 1e-6);
    }

    [Fact]
    public void VectorSimilarity_OrthogonalVectors_ReturnsZero()
    {
        VectorSimilarity.CosineSimilarity([1f, 0f], [0f, 1f]).Should().BeApproximately(0.0, 1e-6);
    }

    [Fact]
    public void VectorSimilarity_RoundTripsBytesFaithfully()
    {
        var original = new[] { 0.1f, -0.25f, 0.75f, 1.0f };
        var bytes = VectorSimilarity.ToBytes(original);
        var restored = VectorSimilarity.FromBytes(bytes);
        restored.Should().Equal(original);
    }

    [Fact]
    public async Task CatalogSearch_NeverReturnsReportsExcludedByAuthorizedCatalog()
    {
        using var db = CreateInMemoryDb();
        var matchingVec = VectorSimilarity.ToBytes(VectorSimilarity.Normalize([1f, 0f, 0f]));

        db.LlmEmbeddingEntries.AddRange(
            new LlmEmbeddingEntry
            {
                SourceType = "report_catalog",
                SourceKey = "REP_PUBLIC",
                ContentHash = "h1",
                Model = "qwen3-embedding:0.6b",
                Dimensions = 3,
                VectorBlob = matchingVec
            },
            new LlmEmbeddingEntry
            {
                SourceType = "report_catalog",
                SourceKey = "REP_SECRET_ADMIN",
                ContentHash = "h2",
                Model = "qwen3-embedding:0.6b",
                Dimensions = 3,
                VectorBlob = matchingVec
            });
        await db.SaveChangesAsync();

        var mockReporting = new Mock<IExecutiveReportingService>();
        mockReporting.Setup(r => r.GetCatalogAsync("Manager", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<ReportDefinitionDto>
            {
                new() { Code = "REP_PUBLIC", Title = "گزارش عمومی", Description = "عمومی" }
            }));

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.EmbedAsync("ماده ۲۳۸", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmEmbeddingResult(true, [1f, 0f, 0f], 12));

        var controller = CreateController(mockLlm.Object, mockReporting.Object, db, role: "Manager");

        var result = await controller.SearchCatalog(new CatalogSemanticSearchRequest("ماده ۲۳۸", 5), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        var codes = doc.RootElement.GetProperty("results")
            .EnumerateArray()
            .Select(e => e.GetProperty("code").GetString())
            .ToList();

        codes.Should().ContainSingle().Which.Should().Be("REP_PUBLIC");
    }

    [Fact]
    public async Task CatalogReindex_SkipsUnchangedContentHash()
    {
        using var db = CreateInMemoryDb();
        var docText = "گزارش تست\nتوضیح تست\nOperational";
        var expectedHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes($"cat_v1|qwen3-embedding:0.6b|{docText}"))).ToLowerInvariant();

        db.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
        {
            SourceType = "report_catalog",
            SourceKey = "REP_TEST",
            ContentHash = expectedHash,
            Model = "qwen3-embedding:0.6b",
            Dimensions = 3,
            VectorBlob = VectorSimilarity.ToBytes([1f, 0f, 0f])
        });
        await db.SaveChangesAsync();

        var mockReporting = new Mock<IExecutiveReportingService>();
        mockReporting.Setup(r => r.GetCatalogAsync("Admin", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<ReportDefinitionDto>
            {
                new() { Code = "REP_TEST", Title = "گزارش تست", Description = "توضیح تست", Category = ReportCategory.Operational }
            }));

        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        var controller = CreateController(mockLlm.Object, mockReporting.Object, db, role: "Admin");

        var result = await controller.ReindexCatalog(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("indexed").GetInt32().Should().Be(0);
        doc.RootElement.GetProperty("skipped").GetInt32().Should().Be(1);
        mockLlm.Verify(l => l.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
