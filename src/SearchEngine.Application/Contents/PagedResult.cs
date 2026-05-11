namespace SearchEngine.Application.Contents;

/// <summary>
/// Represents a paginated response.
/// </summary>
public sealed class PagedResult<T>
{
    /// <summary>Creates a paginated response.</summary>
    public PagedResult(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    /// <summary>Gets the page items.</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Gets the one-based page number.</summary>
    public int Page { get; }

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; }

    /// <summary>Gets the total item count before pagination.</summary>
    public int TotalCount { get; }
}
