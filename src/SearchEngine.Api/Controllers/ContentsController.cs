using Microsoft.AspNetCore.Mvc;
using SearchEngine.Api.Common;
using SearchEngine.Application.Contents;

namespace SearchEngine.Api.Controllers;

/// <summary>
/// Exposes content search and detail endpoints.
/// </summary>
[ApiController]
[Route("api/contents")]
public sealed class ContentsController : ControllerBase
{
    private readonly IContentDetailsService _detailsService;
    private readonly IContentSearchService _searchService;

    /// <summary>Creates a contents controller.</summary>
    public ContentsController(IContentSearchService searchService, IContentDetailsService detailsService)
    {
        _searchService = searchService;
        _detailsService = detailsService;
    }

    /// <summary>Searches normalized provider content.</summary>
    [HttpGet("search")]
    [ProducesResponseType(typeof(PagedResult<SearchContentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<SearchContentDto>>> Search(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? type,
        [FromQuery] string sortBy = "finalScore",
        [FromQuery] string sortDirection = "desc",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var request = new SearchContentsRequest(query, type, sortBy, sortDirection, page, pageSize);
        var result = await _searchService.SearchAsync(request, cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Gets content details by id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ContentDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContentDetailsDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _detailsService.GetByIdAsync(id, cancellationToken);

        return result.ToActionResult(this);
    }
}
