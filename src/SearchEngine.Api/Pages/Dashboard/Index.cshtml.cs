using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SearchEngine.Application.Contents;

namespace SearchEngine.Api.Pages.Dashboard;

/// <summary>
/// Page model for the content search dashboard.
/// </summary>
public sealed class IndexModel : PageModel
{
    private const int DashboardPageSize = 3;
    private const int PopularSourceItemCount = 5;
    private const int MaxPopularTagCount = 6;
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
    public string SortBy { get; set; } = "relevance";

    /// <summary>Gets or sets the sort direction.</summary>
    [BindProperty(SupportsGet = true)]
    public string SortDirection { get; set; } = "desc";

    /// <summary>Gets or sets the one-based page number.</summary>
    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Gets the current search results.</summary>
    public PagedResult<SearchContentDto> Results { get; private set; }

    /// <summary>Gets the most frequent tags/categories from the most popular provider content.</summary>
    public IReadOnlyList<string> PopularTags { get; private set; } = [];

    /// <summary>Gets related searches derived from the current result set or popular tags.</summary>
    public IReadOnlyList<string> RelatedSearches { get; private set; } = [];

    /// <summary>Gets the error message shown when search fails.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Gets whether the user submitted a searchable keyword or type filter.</summary>
    public bool HasSearchCriteria => !string.IsNullOrWhiteSpace(Query) || !string.IsNullOrWhiteSpace(Type);

    /// <summary>Loads the dashboard search results.</summary>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        SortBy = NormalizeSortBy(SortBy);
        SortDirection = "desc";

        var popularResult = await _contentSearchService.SearchAsync(
            new SearchContentsRequest(null, null, "popularity", "desc", 1, PopularSourceItemCount),
            cancellationToken);

        if (popularResult.IsFailure)
        {
            ErrorMessage = popularResult.Error.Message;
            Results = new PagedResult<SearchContentDto>([], PageNumber, DashboardPageSize, 0);
            return;
        }

        PopularTags = BuildTags(popularResult.Value.Items, MaxPopularTagCount);
        RelatedSearches = PopularTags;

        if (!HasSearchCriteria)
        {
            Results = new PagedResult<SearchContentDto>([], 1, DashboardPageSize, 0);
            return;
        }

        var request = new SearchContentsRequest(Query, Type, SortBy, SortDirection, PageNumber, DashboardPageSize);
        var result = await _contentSearchService.SearchAsync(request, cancellationToken);

        if (result.IsFailure)
        {
            ErrorMessage = result.Error.Message;
            Results = new PagedResult<SearchContentDto>([], PageNumber, DashboardPageSize, 0);
            return;
        }

        Results = result.Value;
        RelatedSearches = BuildTags(Results.Items, MaxPopularTagCount);
        if (RelatedSearches.Count == 0)
        {
            RelatedSearches = PopularTags;
        }
    }

    private static string NormalizeSortBy(string? sortBy)
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "popularity" => "popularity",
            _ => "relevance"
        };
    }

    private static IReadOnlyList<string> BuildTags(IEnumerable<SearchContentDto> items, int maxCount)
    {
        // Providers can send comma-separated category/tag values; split them into independent search chips.
        return items
            .SelectMany(item => item.Tags)
            .SelectMany(tag => tag.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Take(maxCount)
            .Select(group => group.Key)
            .ToArray();
    }
}
