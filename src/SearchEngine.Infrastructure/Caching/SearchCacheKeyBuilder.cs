using SearchEngine.Application.Contents;

namespace SearchEngine.Infrastructure.Caching;

/// <summary>
/// Builds deterministic cache keys for content search requests.
/// </summary>
public static class SearchCacheKeyBuilder
{
    /// <summary>Builds a cache key for a search request.</summary>
    public static string Build(SearchContentsRequest request)
    {
        return string.Join(
            ':',
            "contents",
            "search",
            $"q={Normalize(request.Query)}",
            $"type={Normalize(request.Type)}",
            $"sort={Normalize(request.SortBy)}",
            $"dir={Normalize(request.SortDirection)}",
            $"page={request.Page}",
            $"size={request.PageSize}");
    }

    private static string Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value.Trim().ToLowerInvariant();
}
