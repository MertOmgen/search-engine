using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Caching;
using SearchEngine.Infrastructure.Contents;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.IntegrationTests.Contents;

public sealed class ContentSearchServiceTests
{
    [Fact]
    public async Task SearchAsync_ShouldFilterByTypeAndSortByFinalScore()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "video-low", "Budget travel", ContentType.Video, 5m));
        dbContext.Contents.Add(CreateContent(provider.Id, "video-high", "Luxury travel", ContentType.Video, 20m));
        dbContext.Contents.Add(CreateContent(provider.Id, "article-1", "Travel article", ContentType.Article, 50m));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest("travel", "video", "finalScore", "desc", 1, 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(2);
        result.Value.Items.Select(item => item.ExternalId).Should().Equal("video-high", "video-low");
        result.Value.Items.Should().OnlyContain(item => item.ContentType == "video");
    }

    [Fact]
    public async Task SearchAsync_ShouldFilterArticleContentAndSearchTags()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("XML Provider", "xml-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "article-1", "Clean Architecture in Go", ContentType.Article, 50m, ["programming", "architecture"]));
        dbContext.Contents.Add(CreateContent(provider.Id, "article-2", "Kubernetes Basics", ContentType.Article, 25m, ["devops", "kubernetes"]));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest("architecture", "article", "finalScore", "desc", 1, 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Single().ExternalId.Should().Be("article-1");
        result.Value.Items.Single().Tags.Should().Equal("programming", "architecture");
    }

    [Fact]
    public async Task SearchAsync_ShouldMatchEveryKeywordTokenAcrossTitleDescriptionAndTags()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "go-api", "Building RESTful APIs with Go", ContentType.Video, 60m, ["programming", "api", "rest"]));
        dbContext.Contents.Add(CreateContent(provider.Id, "go-only", "Advanced Go Concurrency Patterns", ContentType.Video, 90m, ["programming", "concurrency"]));
        dbContext.Contents.Add(CreateContent(provider.Id, "api-only", "REST API Design", ContentType.Video, 80m, ["api", "rest"]));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest("go api", null, "relevance", "desc", 1, 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Single().ExternalId.Should().Be("go-api");
    }

    [Fact]
    public async Task SearchAsync_ShouldApplyPagination()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "video-1", "First video", ContentType.Video, 30m));
        dbContext.Contents.Add(CreateContent(provider.Id, "video-2", "Second video", ContentType.Video, 20m));
        dbContext.Contents.Add(CreateContent(provider.Id, "video-3", "Third video", ContentType.Video, 10m));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest(null, null, "finalScore", "desc", 2, 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(3);
        result.Value.Items.Should().ContainSingle();
        result.Value.Items.Single().ExternalId.Should().Be("video-2");
    }

    [Fact]
    public async Task SearchAsync_ShouldSortRelevanceByKeywordMatchesBeforePopularityAndFinalScore()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(
            provider.Id,
            "title-and-tag",
            "Docker Kubernetes Guide",
            ContentType.Video,
            10m,
            ["devops", "kubernetes"],
            new ContentMetrics(100, 5, 0, 0)));
        dbContext.Contents.Add(CreateContent(
            provider.Id,
            "tag-only-popular",
            "Container Operations",
            ContentType.Video,
            80m,
            ["kubernetes"],
            new ContentMetrics(50_000, 2_000, 0, 0)));
        dbContext.Contents.Add(CreateContent(
            provider.Id,
            "title-only",
            "Kubernetes Basics",
            ContentType.Video,
            30m,
            ["containers"],
            new ContentMetrics(500, 20, 0, 0)));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest("kubernetes", null, "relevance", "desc", 1, 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(item => item.ExternalId).Should().Equal("title-and-tag", "tag-only-popular", "title-only");
    }

    [Fact]
    public async Task SearchAsync_ShouldSortPopularityByProviderInteractionSignals()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "low", "Low Kubernetes", ContentType.Video, 90m, ["kubernetes"], new ContentMetrics(100, 5, 0, 0)));
        dbContext.Contents.Add(CreateContent(provider.Id, "high", "High Kubernetes", ContentType.Video, 10m, ["kubernetes"], new ContentMetrics(10_000, 500, 0, 0)));
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest("kubernetes", null, "popularity", "desc", 1, 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(item => item.ExternalId).Should().Equal("high", "low");
    }

    [Fact]
    public async Task SearchAsync_ShouldReturnValidationFailureForInvalidRequest()
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);

        var result = await service.SearchAsync(new SearchContentsRequest(null, null, "finalScore", "desc", 0, 20), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(SearchEngine.Domain.Common.ErrorType.Validation);
    }

    private static ContentSearchService CreateService(SearchEngineDbContext dbContext)
    {
        return new ContentSearchService(
            dbContext,
            new MemorySearchResultCache(new MemoryCache(new MemoryCacheOptions())),
            new SearchContentsRequestValidator());
    }

    private static Content CreateContent(
        Guid providerId,
        string externalId,
        string title,
        ContentType contentType,
        decimal finalScore,
        IEnumerable<string>? tags = null,
        ContentMetrics? metrics = null)
    {
        return new Content(
            providerId,
            externalId,
            title,
            $"{title} description",
            contentType,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            metrics ?? (contentType == ContentType.Video ? new ContentMetrics(1_000, 50, 0, 0) : new ContentMetrics(0, 0, 5, 25)),
            new ContentScore(finalScore, 0, 0, finalScore, DateTimeOffset.UtcNow),
            "{\"id\":\"" + externalId + "\"}",
            tags);
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SearchEngineDbContext(options);
    }
}
