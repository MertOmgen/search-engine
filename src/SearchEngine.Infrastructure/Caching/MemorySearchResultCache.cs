using Microsoft.Extensions.Caching.Memory;

namespace SearchEngine.Infrastructure.Caching;

/// <summary>
/// Caches search results in memory and invalidates them by moving to a new cache generation.
/// </summary>
public sealed class MemorySearchResultCache : ISearchResultCache
{
    private readonly IMemoryCache _memoryCache;
    private long _generation;

    /// <summary>Creates an in-memory search result cache.</summary>
    public MemorySearchResultCache(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    /// <inheritdoc />
    public bool TryGetValue<TValue>(string cacheKey, out TValue? value)
        where TValue : class
    {
        return _memoryCache.TryGetValue(BuildGenerationKey(cacheKey), out value);
    }

    /// <inheritdoc />
    public void Set<TValue>(string cacheKey, TValue value, TimeSpan duration)
        where TValue : class
    {
        _memoryCache.Set(BuildGenerationKey(cacheKey), value, duration);
    }

    /// <inheritdoc />
    public void Invalidate()
    {
        Interlocked.Increment(ref _generation);
    }

    private string BuildGenerationKey(string cacheKey)
    {
        var generation = Interlocked.Read(ref _generation);
        return $"search:generation={generation}:{cacheKey}";
    }
}
