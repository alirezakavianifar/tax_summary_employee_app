using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using TaxSummary.Api.Attributes;
using TaxSummary.Application.Services.Llm;
using TaxSummary.Infrastructure.Services.Llm;

namespace TaxSummary.Api.Controllers;

[ApiController]
[Route("api/llm")]
[Authorize]
[EnableRateLimiting("LlmPolicy")]
[RequireModuleAccess("action_ai_assistant")]
public sealed class LlmAssistantController : ControllerBase
{
    private readonly ILlmProvider _llm;
    private readonly OllamaOptions _options;

    public LlmAssistantController(ILlmProvider llm, IOptions<OllamaOptions> options)
    {
        _llm = llm;
        _options = options.Value;
    }

    /// <summary>
    /// Returns local offline Ollama availability and configured model tags without leaking host secrets.
    /// </summary>
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var healthy = _options.Enabled && await _llm.IsHealthyAsync(ct);
        return Ok(new
        {
            enabled = _options.Enabled,
            healthy,
            model = _options.Model,
            embeddingModel = _options.EmbeddingModel
        });
    }
}
