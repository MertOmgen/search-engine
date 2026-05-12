using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Contents;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Domain.Scoring;
using SearchEngine.Infrastructure.Caching;
using SearchEngine.Infrastructure.Persistence;
using SearchEngine.Infrastructure.Providers;

namespace SearchEngine.IntegrationTests.Providers;

public sealed class ProviderSyncServiceTests
{
    [Fact]
    public async Task SyncAsync_ShouldPersistFetchedProviderItemsAndSyncRun()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        await dbContext.SaveChangesAsync();
        var client = new FakeProviderClient(
            "json-provider",
            Result.Success<IReadOnlyList<ProviderContentItem>>(
            [
                CreateItem("json-provider", "video-1", "First title")
            ]));
        var service = CreateService(dbContext, client);

        var result = await service.SyncAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalItems.Should().Be(1);
        result.Value.SucceededItems.Should().Be(1);
        dbContext.Contents.Should().ContainSingle(content => content.ProviderId == provider.Id && content.ExternalId == "video-1");
        dbContext.ProviderSyncRuns.Should().ContainSingle(run => run.ProviderId == provider.Id && run.Status == ProviderSyncStatus.Completed);
    }

    [Fact]
    public async Task SyncAsync_ShouldUpsertByProviderAndExternalId()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Providers.Add(new Provider("JSON Provider", "json-provider", "https://provider.test"));
        await dbContext.SaveChangesAsync();
        var client = new QueueProviderClient(
            "json-provider",
            Result.Success<IReadOnlyList<ProviderContentItem>>([CreateItem("json-provider", "video-1", "First title")]),
            Result.Success<IReadOnlyList<ProviderContentItem>>([CreateItem("json-provider", "video-1", "Updated title")]));
        var service = CreateService(dbContext, client);

        await service.SyncAsync(CancellationToken.None);
        await service.SyncAsync(CancellationToken.None);

        dbContext.Contents.Should().ContainSingle(content => content.ExternalId == "video-1");
        dbContext.Contents.Single().Title.Should().Be("Updated title");
    }

    [Fact]
    public async Task SyncAsync_ShouldNotTrackProviderRowsLoadedForReadOnlyClientSelection()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Providers.Add(new Provider("JSON Provider", "json-provider", "https://provider.test"));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        var client = new FakeProviderClient(
            "json-provider",
            Result.Success<IReadOnlyList<ProviderContentItem>>(
            [
                CreateItem("json-provider", "video-1", "First title")
            ]));
        var service = CreateService(dbContext, client);

        var result = await service.SyncAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        dbContext.ChangeTracker.Entries<Provider>().Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldInvalidateSearchCacheAfterSuccessfulPersistence()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Providers.Add(new Provider("JSON Provider", "json-provider", "https://provider.test"));
        await dbContext.SaveChangesAsync();
        var client = new FakeProviderClient(
            "json-provider",
            Result.Success<IReadOnlyList<ProviderContentItem>>(
            [
                CreateItem("json-provider", "video-1", "First title")
            ]));
        var searchCache = new SpySearchResultCache();
        var service = CreateService(dbContext, client, searchCache);

        var result = await service.SyncAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        searchCache.InvalidateCount.Should().Be(1);
    }

    [Fact]
    public async Task SyncAsync_ShouldRecreateMissingDefaultProviderBeforeFetchingContent()
    {
        await using var dbContext = CreateDbContext();
        var client = new FakeProviderClient(
            "json-provider",
            Result.Success<IReadOnlyList<ProviderContentItem>>(
            [
                CreateItem("json-provider", "video-1", "First title")
            ]));
        var service = CreateService(dbContext, client);

        var result = await service.SyncAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalProviders.Should().Be(1);
        dbContext.Providers.Should().ContainSingle(provider => provider.Code == "json-provider");
        var restoredProvider = dbContext.Providers.Single(provider => provider.Code == "json-provider");
        restoredProvider.BaseUrl.Should().Be(DefaultProviderDefinition.Json.BaseUrl);
        dbContext.Contents.Should().ContainSingle(content => content.ProviderId == restoredProvider.Id && content.ExternalId == "video-1");
    }

    private static ProviderSyncService CreateService(SearchEngineDbContext dbContext, IContentProviderClient client, ISearchResultCache? searchCache = null)
    {
        var scoringService = new ContentScoringService(
            [new VideoScoringStrategy(), new ArticleScoringStrategy()],
            () => new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero));

        return new ProviderSyncService(dbContext, [client], scoringService, searchCache ?? new SpySearchResultCache());
    }

    private static ProviderContentItem CreateItem(string providerCode, string externalId, string title)
    {
        return new ProviderContentItem(
            providerCode,
            externalId,
            title,
            "Provider item description.",
            ContentType.Video,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(1_000, 50, 0, 0),
            "{\"id\":\"video-1\"}");
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SearchEngineDbContext(options);
    }

    private sealed class FakeProviderClient : IContentProviderClient
    {
        private readonly Result<IReadOnlyList<ProviderContentItem>> _result;

        public FakeProviderClient(string providerCode, Result<IReadOnlyList<ProviderContentItem>> result)
        {
            ProviderCode = providerCode;
            _result = result;
        }

        public string ProviderCode { get; }

        public Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_result);
        }
    }

    private sealed class QueueProviderClient : IContentProviderClient
    {
        private readonly Queue<Result<IReadOnlyList<ProviderContentItem>>> _results;

        public QueueProviderClient(string providerCode, params Result<IReadOnlyList<ProviderContentItem>>[] results)
        {
            ProviderCode = providerCode;
            _results = new Queue<Result<IReadOnlyList<ProviderContentItem>>>(results);
        }

        public string ProviderCode { get; }

        public Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_results.Dequeue());
        }
    }

    private sealed class SpySearchResultCache : ISearchResultCache
    {
        public int InvalidateCount { get; private set; }

        public bool TryGetValue<TValue>(string cacheKey, out TValue? value)
            where TValue : class
        {
            value = null;
            return false;
        }

        public void Set<TValue>(string cacheKey, TValue value, TimeSpan duration)
            where TValue : class
        {
        }

        public void Invalidate()
        {
            InvalidateCount++;
        }
    }
}
