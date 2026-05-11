using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;

namespace SearchEngine.IntegrationTests.Providers;

[Collection(SearchEngineApiCollection.Name)]
public sealed class ProviderSyncEndpointTests
{
    private readonly SearchEngineApiFactory _factory;

    public ProviderSyncEndpointTests(SearchEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Sync_ShouldPersistProviderContentAndSyncRuns()
    {
        await _factory.ResetDatabaseAsync();
        _factory.ProviderClients.QueueSuccess("json-provider", CreateVideoItem("json-provider", "shared-1", "JSON video"));
        _factory.ProviderClients.QueueSuccess("xml-provider", CreateArticleItem("xml-provider", "shared-1", "XML article"));
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/providers/sync", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await response.Content.ReadFromJsonAsync<ProviderSyncSummaryDto>();
        summary.Should().NotBeNull();
        summary!.TotalProviders.Should().Be(2);
        summary.SucceededItems.Should().Be(2);

        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            var contents = await dbContext.Contents.Where(content => content.ExternalId == "shared-1").ToListAsync();
            contents.Should().HaveCount(2);
            contents.Select(content => content.ProviderId).Should().OnlyHaveUniqueItems();
            contents.Should().Contain(content => content.Tags.Contains("provider-sync"));

            var syncRuns = await dbContext.ProviderSyncRuns.ToListAsync();
            syncRuns.Should().HaveCount(2);
            syncRuns.Should().OnlyContain(run => run.Status == ProviderSyncStatus.Completed);
        });
    }

    [Fact]
    public async Task Sync_ShouldUpdateExistingProviderContentOnSecondRun()
    {
        await _factory.ResetDatabaseAsync();
        _factory.ProviderClients.QueueSuccess("json-provider", CreateVideoItem("json-provider", "json-1", "Original title"));
        _factory.ProviderClients.QueueSuccess("json-provider", CreateVideoItem("json-provider", "json-1", "Updated title"));
        _factory.ProviderClients.QueueSuccess("xml-provider");
        _factory.ProviderClients.QueueSuccess("xml-provider");
        using var client = _factory.CreateClient();

        var firstResponse = await client.PostAsync("/api/providers/sync", content: null);
        var secondResponse = await client.PostAsync("/api/providers/sync", content: null);

        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            var jsonProvider = await dbContext.Providers.SingleAsync(provider => provider.Code == "json-provider");
            var contents = await dbContext.Contents
                .Where(content => content.ProviderId == jsonProvider.Id && content.ExternalId == "json-1")
                .ToListAsync();

            contents.Should().ContainSingle();
            contents.Single().Title.Should().Be("Updated title");

            var syncRunCount = await dbContext.ProviderSyncRuns.CountAsync();
            syncRunCount.Should().Be(4);
        });
    }

    private static ProviderContentItem CreateVideoItem(string providerCode, string externalId, string title)
    {
        return new ProviderContentItem(
            providerCode,
            externalId,
            title,
            $"{title} description.",
            ContentType.Video,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(1_000, 50, 0, 0),
            "{\"id\":\"" + externalId + "\"}",
            ["provider-sync"]);
    }

    private static ProviderContentItem CreateArticleItem(string providerCode, string externalId, string title)
    {
        return new ProviderContentItem(
            providerCode,
            externalId,
            title,
            $"{title} description.",
            ContentType.Article,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(0, 0, 5, 25),
            "<content><id>" + externalId + "</id></content>",
            ["provider-sync"]);
    }
}
