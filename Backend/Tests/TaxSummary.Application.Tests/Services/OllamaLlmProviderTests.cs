using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Options;
using TaxSummary.Infrastructure.Services.Llm;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class OllamaLlmProviderTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;
        public int CallCount { get; private set; }
        public string? LastRequestBody { get; private set; }
        public Uri? LastRequestUri { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequestUri = request.RequestUri;
            LastRequestBody = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : null;
            return await _handler(request, cancellationToken);
        }
    }

    private static (OllamaLlmProvider Provider, StubHttpMessageHandler Handler, LlmConcurrencyGate Gate) CreateProvider(
        OllamaOptions options,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handlerFunc)
    {
        var handler = new StubHttpMessageHandler(handlerFunc);
        var httpClient = new HttpClient(handler);
        var wrappedOptions = Options.Create(options);
        var gate = new LlmConcurrencyGate(wrappedOptions);
        var provider = new OllamaLlmProvider(httpClient, wrappedOptions, gate);
        return (provider, handler, gate);
    }

    [Fact]
    public async Task IsHealthyAsync_WhenDisabled_ReturnsFalseWithoutHttpCall()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = false },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var gateScope = gate;

        var result = await provider.IsHealthyAsync();

        result.Should().BeFalse();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task ChatAsync_WhenDisabled_ReturnsLlmDisabledWithoutHttpCall()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = false },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var gateScope = gate;

        var result = await provider.ChatAsync("sys", "user");

        result.Success.Should().BeFalse();
        result.Error.Should().Be("LLM_DISABLED");
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task ChatAsync_SendsThinkFalseStreamFalseKeepAliveAndOptionalFormatSchema()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = true, Model = "qwen3:14b", KeepAlive = "5m", NumCtx = 2048 },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"model":"qwen3:14b","message":{"role":"assistant","content":"{\"ok\":true}"}}""",
                    Encoding.UTF8,
                    "application/json")
            }));
        using var gateScope = gate;

        using var schemaDoc = JsonDocument.Parse("""{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""");
        var result = await provider.ChatAsync(
            systemPrompt: "sys",
            userPrompt: "user",
            jsonSchemaFormat: schemaDoc.RootElement,
            numPredict: 128,
            temperature: 0.0,
            think: false);

        result.Success.Should().BeTrue();
        result.Content.Should().Be("{\"ok\":true}");
        result.Model.Should().Be("qwen3:14b");
        handler.CallCount.Should().Be(1);
        handler.LastRequestUri!.PathAndQuery.Should().Be("/api/chat");

        using var reqDoc = JsonDocument.Parse(handler.LastRequestBody!);
        var root = reqDoc.RootElement;
        root.GetProperty("model").GetString().Should().Be("qwen3:14b");
        root.GetProperty("stream").GetBoolean().Should().BeFalse();
        root.GetProperty("think").GetBoolean().Should().BeFalse();
        root.GetProperty("keep_alive").GetString().Should().Be("5m");
        root.GetProperty("options").GetProperty("num_ctx").GetInt32().Should().Be(2048);
        root.GetProperty("options").GetProperty("num_predict").GetInt32().Should().Be(128);
        root.TryGetProperty("format", out _).Should().BeTrue();
    }

    [Fact]
    public async Task ChatAsync_WhenGateSaturated_ReturnsLlmBusy()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = true, MaxConcurrentRequests = 1, QueueWaitSeconds = 0 },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var gateScope = gate;

        var acquired = await gate.WaitAsync(TimeSpan.FromSeconds(1));
        acquired.Should().BeTrue();
        try
        {
            var result = await provider.ChatAsync("sys", "user");

            result.Success.Should().BeFalse();
            result.Error.Should().Be("LLM_BUSY");
            handler.CallCount.Should().Be(0);
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task ChatAsync_WhenHttpThrows_ReturnsFailureAndReleasesGate()
    {
        var (provider, _, gate) = CreateProvider(
            new OllamaOptions { Enabled = true, MaxConcurrentRequests = 1, QueueWaitSeconds = 1 },
            (_, _) => throw new HttpRequestException("connection refused"));
        using var gateScope = gate;

        var first = await provider.ChatAsync("sys", "user");
        first.Success.Should().BeFalse();
        first.Error.Should().Contain("connection refused");

        // Gate must have been released so a subsequent caller can acquire immediately
        var canAcquireAgain = await gate.WaitAsync(TimeSpan.FromMilliseconds(200));
        canAcquireAgain.Should().BeTrue();
        gate.Release();
    }

    [Fact]
    public async Task EmbedAsync_WhenEnabled_ParsesFloatVector()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = true, EmbeddingModel = "qwen3-embedding:0.6b", KeepAlive = "5m" },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"model":"qwen3-embedding:0.6b","embeddings":[[0.1,0.2,0.3]]}""",
                    Encoding.UTF8,
                    "application/json")
            }));
        using var gateScope = gate;

        var result = await provider.EmbedAsync("گزارش توجیهی");

        result.Success.Should().BeTrue();
        result.Vector.Should().Equal(0.1f, 0.2f, 0.3f);
        handler.CallCount.Should().Be(1);
        handler.LastRequestUri!.PathAndQuery.Should().Be("/api/embed");
    }

    [Fact]
    public async Task EmbedAsync_WhenDisabled_ReturnsLlmDisabled()
    {
        var (provider, handler, gate) = CreateProvider(
            new OllamaOptions { Enabled = false },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var gateScope = gate;

        var result = await provider.EmbedAsync("test");

        result.Success.Should().BeFalse();
        result.Error.Should().Be("LLM_DISABLED");
        handler.CallCount.Should().Be(0);
    }
}
