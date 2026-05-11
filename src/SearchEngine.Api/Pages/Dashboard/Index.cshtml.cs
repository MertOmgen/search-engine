using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SearchEngine.Application.Contents;

namespace SearchEngine.Api.Pages.Dashboard;

/// <summary>
/// Page model for the content search dashboard.
/// </summary>
public sealed class IndexModel : PageModel
{
    private const int DashboardPageSize = 5;
    private readonly IContentSearchService _contentSearchService;

    /// <summary>Creates the dashboard page model.</summary>
    public IndexModel(IContentSearchService contentSearchService)
    {
        _contentSearchService = contentSearchService;
        Results = new PagedResult<SearchContentDto>([], 1, DashboardPageSize, 0);
    }

    /// <summary>Gets or sets the keyword query.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Query { get; set; }

    /// <summary>Gets or sets the content type filter.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Type { get; set; }

    /// <summary>Gets or sets the sort field.</summary>
    [BindProperty(SupportsGet = true)]
    public string SortBy { get; set; } = "finalScore";

    /// <summary>Gets or sets the sort direction.</summary>
    [BindProperty(SupportsGet = true)]
    public string SortDirection { get; set; } = "desc";

    /// <summary>Gets or sets the one-based page number.</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Gets the current search results.</summary>
    public PagedResult<SearchContentDto> Results { get; private set; }

    /// <summary>Gets the error message shown when search fails.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Loads the dashboard search results.</summary>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var request = new SearchContentsRequest(Query, Type, SortBy, SortDirection, PageNumber, DashboardPageSize);
        var result = await _contentSearchService.SearchAsync(request, cancellationToken);

        if (result.IsFailure)
        {
            ErrorMessage = result.Error.Message;
            Results = new PagedResult<SearchContentDto>([], PageNumber, DashboardPageSize, 0);
            return;
        }

        Results = result.Value;
    }
}
