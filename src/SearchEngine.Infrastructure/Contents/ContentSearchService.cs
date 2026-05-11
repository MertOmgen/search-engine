using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Infrastructure.Caching;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Infrastructure.Contents;

/// <summary>
/// Searches normalized content with EF Core and short-lived in-memory caching.
/// </summary>
public sealed class ContentSearchService : IContentSearchService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(2);
    private readonly IMemoryCache _cache;
    private readonly SearchEngineDbContext _dbContext;
    private readonly IValidator<SearchContentsRequest> _validator;

    /// <summary>Creates a content search service.</summary>
    public ContentSearchService(SearchEngineDbContext dbContext, IMemoryCache cache, IValidator<SearchContentsRequest> validator)
    {
        _dbContext = dbContext;
        _cache = cache;
        _validator = validator;
    }

    /// <inheritdoc />
    public async Task<Result<PagedResult<SearchContentDto>>> SearchAsync(SearchContentsRequest request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var message = string.Join("; ", validation.Errors.Select(error => error.ErrorMessage));
            return Result.Failure<PagedResult<SearchContentDto>>(
                new Error("search.validation_failed", message, ErrorType.Validation));
        }

        var cacheKey = SearchCacheKeyBuilder.Build(request);
        if (_cache.TryGetValue<PagedResult<SearchContentDto>>(cacheKey, out var cachedResult))
        {
            return Result.Success(cachedResult!);
        }

        var query = from content in _dbContext.Contents.AsNoTracking()
                    join provider in _dbContext.Providers.AsNoTracking()
                        on content.ProviderId equals provider.Id
                    select new
                    {
                        Content = content,
                        ProviderCode = provider.Code
                    };

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var normalizedKeyword = request.Query.Trim().ToLowerInvariant();
            query = query.Where(row =>
                row.Content.Title.ToLower().Contains(normalizedKeyword) ||
                row.Content.Description.ToLower().Contains(normalizedKeyword) ||
                row.Content.TagsText.Contains(normalizedKeyword));
        }

        query = request.Type?.Trim().ToLowerInvariant() switch
        {
            "video" => query.Where(row => row.Content.ContentType == ContentType.Video),
            "article" => query.Where(row => row.Content.ContentType == ContentType.Article),
            _ => query
        };

        var descending = request.SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase);
        query = (request.SortBy.Trim().ToLowerInvariant(), descending) switch
        {
            ("popularity", true) => query.OrderByDescending(row => row.Content.Metrics.Views + row.Content.Metrics.Likes + row.Content.Metrics.Reactions + row.Content.Metrics.Comments),
            ("popularity", false) => query.OrderBy(row => row.Content.Metrics.Views + row.Content.Metrics.Likes + row.Content.Metrics.Reactions + row.Content.Metrics.Comments),
            ("publishedat", true) => query.OrderByDescending(row => row.Content.PublishedAt),
            ("publishedat", false) => query.OrderBy(row => row.Content.PublishedAt),
            ("finalscore" or "relevance", false) => query.OrderBy(row => row.Content.Score.FinalScore),
            _ => query.OrderByDescending(row => row.Content.Score.FinalScore)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new SearchContentDto(
                row.Content.Id,
                row.ProviderCode,
                row.Content.ExternalId,
                row.Content.Title,
                row.Content.ContentType.ToString().ToLowerInvariant(),
                row.Content.Score.FinalScore,
                row.Content.PublishedAt,
                row.Content.Tags))
            .ToList();

        var result = new PagedResult<SearchContentDto>(items, request.Page, request.PageSize, totalCount);
        _cache.Set(cacheKey, result, CacheDuration);

        return Result.Success(result);
    }
}
