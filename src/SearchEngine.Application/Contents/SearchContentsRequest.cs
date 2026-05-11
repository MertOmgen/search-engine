namespace SearchEngine.Application.Contents;

/// <summary>
/// Contains filter, sort, and paging parameters for content search.
/// </summary>
public sealed class SearchContentsRequest
{
    /// <summary>Creates a content search request.</summary>
    public SearchContentsRequest(string? query, string? type, string sortBy, string sortDirection, int page, int pageSize)
    {
        Query = query;
        Type = type;
        SortBy = sortBy;
        SortDirection = sortDirection;
        Page = page;
        PageSize = pageSize;
    }

    /// <summary>Gets the optional keyword query.</summary>
    public string? Query { get; }

    /// <summary>Gets the optional content type filter.</summary>
    public string? Type { get; }

    /// <summary>Gets the requested sort field.</summary>
    public string SortBy { get; }

    /// <summary>Gets the requested sort direction.</summary>
    public string SortDirection { get; }

    /// <summary>Gets the one-based page number.</summary>
    public int Page { get; }

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; }
}
