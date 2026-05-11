namespace SearchEngine.Infrastructure.Caching;

/// <summary>
/// Provides search result cache operations with whole-cache invalidation support.
/// </summary>
public interface ISearchResultCache
{
    /// <summary>Attempts to get a cached value by key.</summary>
    bool TryGetValue<TValue>(string cacheKey, out TValue? value)
        where TValue : class;

    /// <summary>Stores a value by key for the given duration.</summary>
    void Set<TValue>(string cacheKey, TValue value, TimeSpan duration)
        where TValue : class;

    /// <summary>Invalidates all previously cached search results.</summary>
    void Invalidate();
}
