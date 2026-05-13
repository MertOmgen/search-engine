using FluentValidation;
using Microsoft.EntityFrameworkCore;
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
    private readonly ISearchResultCache _cache;
    private readonly SearchEngineDbContext _dbContext;
    private readonly IValidator<SearchContentsRequest> _validator;

    /// <summary>Creates a content search service.</summary>
    public ContentSearchService(SearchEngineDbContext dbContext, ISearchResultCache cache, IValidator<SearchContentsRequest> validator)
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

        var normalizedKeyword = request.Query?.Trim().ToLowerInvariant();
        var keywordTokens = Tokenize(normalizedKeyword);
        if (keywordTokens.Count > 0)
        {
            // Multi-word searches should behave like keyword search, not exact phrase search.
            // Applying every token as a translatable predicate keeps pagination counts correct
            // while still allowing tokens to match across title, description, and tags.
            foreach (var keywordToken in keywordTokens)
            {
                var token = keywordToken.ToLowerInvariant();
                query = query.Where(row =>
                    row.Content.Title.ToLower().Contains(token) ||
                    row.Content.Description.ToLower().Contains(token) ||
                    row.Content.TagsText.Contains(token));
            }
        }

        query = request.Type?.Trim().ToLowerInvariant() switch
        {
            "video" => query.Where(row => row.Content.ContentType == ContentType.Video),
            "article" or "text" => query.Where(row => row.Content.ContentType == ContentType.Article),
            _ => query
        };

        var descending = request.SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase);
        var useRelevanceSort = request.SortBy.Equals("relevance", StringComparison.OrdinalIgnoreCase) && keywordTokens.Count > 0;
        query = (request.SortBy.Trim().ToLowerInvariant(), descending) switch
        {
            ("popularity", true) => query.OrderByDescending(row => row.Content.Metrics.Views + row.Content.Metrics.Likes + row.Content.Metrics.Reactions + row.Content.Metrics.Comments),
            ("popularity", false) => query.OrderBy(row => row.Content.Metrics.Views + row.Content.Metrics.Likes + row.Content.Metrics.Reactions + row.Content.Metrics.Comments),
            ("publishedat", true) => query.OrderByDescending(row => row.Content.PublishedAt),
            ("publishedat", false) => query.OrderBy(row => row.Content.PublishedAt),
            ("relevance", _) when useRelevanceSort => query,
            ("finalscore", false) => query.OrderBy(row => row.Content.Score.FinalScore),
            _ => query.OrderByDescending(row => row.Content.Score.FinalScore)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        List<SearchContentDto> items;
        if (useRelevanceSort)
        {
            var relevanceRows = await query.ToListAsync(cancellationToken);
            var rows = (descending
                    ? relevanceRows.OrderByDescending(row => CalculateRelevanceScore(row.Content, normalizedKeyword!, keywordTokens))
                    : relevanceRows.OrderBy(row => CalculateRelevanceScore(row.Content, normalizedKeyword!, keywordTokens)))
                .ThenByDescending(row => CalculatePopularityScore(row.Content.Metrics))
                .ThenByDescending(row => row.Content.Score.FinalScore)
                .ThenByDescending(row => row.Content.PublishedAt)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToList();

            items = rows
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
        }
        else
        {
            var rows = await query
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            items = rows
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
        }

        var result = new PagedResult<SearchContentDto>(items, request.Page, request.PageSize, totalCount);
        _cache.Set(cacheKey, result, CacheDuration);

        return Result.Success(result);
    }

    private static long CalculatePopularityScore(ContentMetrics metrics)
    {
        return metrics.Views + metrics.Likes + metrics.Reactions + metrics.Comments;
    }

    private static int CalculateRelevanceScore(Content content, string normalizedKeyword, IReadOnlyList<string> keywordTokens)
    {
        var title = content.Title.ToLowerInvariant();
        var normalizedTags = SplitTags(content.Tags)
            .Select(tag => tag.ToLowerInvariant())
            .ToArray();

        // Tag/category matches represent explicit classification, so they outrank a title-only hit.
        var exactTitlePhraseMatch = title.Contains(normalizedKeyword) ? 80 : 0;
        var titleTokenMatches = keywordTokens.Count(token => title.Contains(token)) * 20;
        var exactTagMatches = keywordTokens.Sum(token => normalizedTags.Count(tag => tag.Equals(token, StringComparison.Ordinal))) * 140;
        var tagContainsMatches = keywordTokens.Sum(token => normalizedTags.Count(tag => tag.Contains(token, StringComparison.Ordinal) && !tag.Equals(token, StringComparison.Ordinal))) * 70;
        var titleContainsQuery = title.Contains(normalizedKeyword) ? 20 : 0;

        return exactTitlePhraseMatch + titleTokenMatches + exactTagMatches + tagContainsMatches + titleContainsQuery;
    }

    private static IReadOnlyList<string> SplitTags(IEnumerable<string> tags)
    {
        return tags
            .SelectMany(tag => tag.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<string> Tokenize(string? value)
    {
        return value?
            .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
    }

}
