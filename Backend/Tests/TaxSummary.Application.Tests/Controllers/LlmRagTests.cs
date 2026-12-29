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
using TaxSummary.Application.Services;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Controllers;

public class LlmRagTests
{
    private static LlmAssistantController CreateController(ILlmProvider llm, TaxSummaryDbContext db, string role = "Admin")
    {
        var controller = new LlmAssistantController(
            llm,
            Options.Create(new OllamaOptions { Enabled = true, Model = "qwen3:14b", EmbeddingModel = "qwen3-embedding:0.6b" }),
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
                    new Claim(ClaimTypes.Role, role)
                ], "TestAuth"))
            }
        };

        return controller;
    }

    [Fact]
    public void LegalChunker_RespectsArticleBoundariesAndMaxChars()
    {
        var text = "ماده 242 قانون مالیات‌های مستقیم: اداره امور مالیاتی موظف به استرداد اضافه پرداختی مودی ظرف سی روز از تاریخ درخواست است و در صورت وجود بدهی قطعی پس از کسر بدهی الباقی پرداخت می‌گردد.\n\n" +
                   "ماده 243 قانون مالیات‌های مستقیم: در صورتی که اداره امور مالیاتی در مهلت مقرر نسبت به استرداد اقدام ننماید، خسارت دیرکرد به نرخ 1.5 درصد در ماه از تاریخ درخواست تعلق می‌گیرد.";

        var chunks = LlmLegalChunker.Chunk(text, "ق.م.م", maxChars: 220);

        chunks.Should().HaveCount(2);
        chunks[0].Text.Should().Contain("ماده 242");
        chunks[1].Text.Should().Contain("ماده 243");
        chunks[0].ClauseLabel.Should().Contain("ق.م.م");
    }

    [Fact]
    public async Task RagSearch_RetrievalOnly_ReturnsCitationsWithoutCallingChat()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmRagTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        db.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
        {
            SourceType = "legal_circular",
            SourceKey = "qmm#1#0",
            ContentHash = "h1",
            Model = "qwen3-embedding:0.6b",
            Dimensions = 2,
            VectorBlob = VectorSimilarity.ToBytes(VectorSimilarity.Normalize([1f, 0f])),
            Title = "قانون مالیات‌های مستقیم",
            ClauseLabel = "ماده 242",
            TextExcerpt = "استرداد اضافه پرداختی مودی"
        });
        await db.SaveChangesAsync();

        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        mockLlm.Setup(l => l.EmbedAsync("ماده 242", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmEmbeddingResult(true, [1f, 0f], 15));

        var controller = CreateController(mockLlm.Object, db, role: "Expert");

        var result = await controller.RagSearch(new RagSearchRequest("ماده 242", TopK: 3, Summarize: false), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("citations").GetArrayLength().Should().Be(1);
        doc.RootElement.GetProperty("answer").ValueKind.Should().Be(JsonValueKind.Null);
        mockLlm.Verify(l => l.ChatAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<JsonElement?>(),
            It.IsAny<int>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RagSearch_WithSummarizeTrue_ReturnsCitationsAndGroundedAnswer()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmRagTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        db.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
        {
            SourceType = "legal_circular",
            SourceKey = "qmm#1#0",
            ContentHash = "h1",
            Model = "qwen3-embedding:0.6b",
            Dimensions = 2,
            VectorBlob = VectorSimilarity.ToBytes(VectorSimilarity.Normalize([1f, 0f])),
            Title = "قانون مالیات‌های مستقیم",
            ClauseLabel = "ماده 243",
            TextExcerpt = "در صورت تاخیر، ماهانه 1.5 درصد خسارت تعلق می‌گیرد."
        });
        await db.SaveChangesAsync();

        var mockLlm = new Mock<ILlmProvider>();
        mockLlm.Setup(l => l.EmbedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmEmbeddingResult(true, [1f, 0f], 15));
        mockLlm.Setup(l => l.ChatAsync(
                It.IsAny<string>(), It.IsAny<string>(), null, null, 260, 0.1, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmChatResult(true, "طبق [1] نرخ خسارت تاخیر 1.5 درصد ماهانه است.", "qwen3:14b", 1200));

        var controller = CreateController(mockLlm.Object, db, role: "Expert");

        var result = await controller.RagSearch(new RagSearchRequest("نرخ خسارت استرداد", TopK: 3, Summarize: true), CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("citations").GetArrayLength().Should().Be(1);
        doc.RootElement.GetProperty("answer").GetString().Should().Contain("1.5");
        doc.RootElement.GetProperty("warningUnmatchedNumbers").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task RagIndexDocument_SkipsUnchangedChunks()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"LlmRagTest_{Guid.NewGuid()}")
            .Options;
        using var db = new TaxSummaryDbContext(options);

        var chunk = LlmLegalChunker.Chunk("ماده 242 استرداد اضافه پرداختی", "صفحه 1").Single();
        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes($"rag_v1|qwen3-embedding:0.6b|ق.م.م|{chunk.ClauseLabel}|{chunk.Text}"))).ToLowerInvariant();

        db.LlmEmbeddingEntries.Add(new LlmEmbeddingEntry
        {
            SourceType = "legal_circular",
            SourceKey = "qmm#1#0",
            ContentHash = hash,
            Model = "qwen3-embedding:0.6b",
            Dimensions = 2,
            VectorBlob = VectorSimilarity.ToBytes([1f, 0f]),
            Title = "ق.م.م",
            ClauseLabel = chunk.ClauseLabel,
            TextExcerpt = chunk.Text
        });
        await db.SaveChangesAsync();

        var mockLlm = new Mock<ILlmProvider>(MockBehavior.Strict);
        var controller = CreateController(mockLlm.Object, db, role: "Admin");

        var result = await controller.RagIndexDocument(
            new RagIndexDocumentRequest("qmm", "ق.م.م", [new RagPageDto("صفحه 1", "ماده 242 استرداد اضافه پرداختی")]),
            CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result!.Value));
        doc.RootElement.GetProperty("indexed").GetInt32().Should().Be(0);
        doc.RootElement.GetProperty("skipped").GetInt32().Should().Be(1);
    }
}
