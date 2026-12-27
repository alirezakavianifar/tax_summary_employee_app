using Microsoft.Extensions.Options;

namespace TaxSummary.Infrastructure.Services.Llm;

/// <summary>
/// Singleton concurrency gate shared across transient typed HttpClient instances of OllamaLlmProvider
/// so CPU-only inference requests are serialized safely.
/// </summary>
public sealed class LlmConcurrencyGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore;

    public LlmConcurrencyGate(IOptions<OllamaOptions> options)
    {
        var maxConcurrent = Math.Max(1, options.Value.MaxConcurrentRequests);
        _semaphore = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct = default)
        => _semaphore.WaitAsync(timeout, ct);

    public void Release() => _semaphore.Release();

    public void Dispose() => _semaphore.Dispose();
}
