using Microsoft.AspNetCore.Mvc;
using SearchEngine.Api.Common;
using SearchEngine.Application.Ai;
using SearchEngine.Domain.Common;

namespace SearchEngine.Api.Controllers;

/// <summary>
/// Exposes optional AI-assisted operations for manual verification.
/// </summary>
[ApiController]
[Route("api/ai")]
public sealed class AiController : ControllerBase
{
    private readonly ISemanticSearchService _semanticSearchService;

    /// <summary>Creates the AI controller.</summary>
    public AiController(ISemanticSearchService semanticSearchService)
    {
        _semanticSearchService = semanticSearchService;
    }

    /// <summary>Ranks content by semantic similarity for a natural-language query.</summary>
    [HttpPost("semantic-search")]
    [ProducesResponseType(typeof(IReadOnlyList<SemanticSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<SemanticSearchResultDto>>> SemanticSearch(
        [FromBody] SemanticSearchRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            var error = new Error("ai.request_required", "Request body is required.", ErrorType.Validation);
            return Result.Failure<IReadOnlyList<SemanticSearchResultDto>>(error).ToActionResult(this);
        }

        var result = await _semanticSearchService.SearchAsync(request, cancellationToken);
        return result.ToActionResult(this);
    }
}
