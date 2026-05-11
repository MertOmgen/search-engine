using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Domain.Contents;

namespace SearchEngine.IntegrationTests.Dashboard;

[Collection(SearchEngineApiCollection.Name)]
public sealed class DashboardEndpointTests
{
    private readonly SearchEngineApiFactory _factory;

    public DashboardEndpointTests(SearchEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Dashboard_ShouldRenderUdemyStyleSearchLandingWithPopularTags()
    {
        await _factory.ResetDatabaseAsync();
        await SeedDashboardContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Ne öğrenmek istersiniz?");
        html.Should().Contain("Popüler");
        html.Should().Contain("Popüler kategoriler");
        html.Should().Contain("devops");
        html.Should().Contain("kubernetes");
        html.Should().Contain("#2dc44d");
        html.Should().Contain("#a7e0c0");
        html.Should().NotContain("course-card");
    }

    [Fact]
    public async Task Dashboard_ShouldRenderSearchResultsCardsRelatedSearchesAndThreeItemsPerPage()
    {
        await _factory.ResetDatabaseAsync();
        await SeedDashboardContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/dashboard?Query=kubernetes&SortBy=relevance&PageNumber=1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Başlık");
        html.Should().Contain("İçerik Türü");
        html.Should().Contain("Skor");
        html.Should().Contain("Related searches");
        html.Should().Contain("En Alakalı");
        html.Should().Contain("En Popüler");
        html.Should().Contain("Sayfa 1 / 2");
        html.Should().Contain(">90.6<");
        html.Should().NotContain("90.5675");
        html.Should().NotContain("Provider");
        html.Should().NotContain("Published");
        CountOccurrences(html, "class=\"course-card\"").Should().Be(3);
    }

    private async Task SeedDashboardContentAsync()
    {
        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            var provider = await dbContext.Providers.SingleAsync(provider => provider.Code == "json-provider");

            dbContext.Contents.Add(CreateContent(provider.Id, "video-1", "Kubernetes Fundamentals", 90.5675m, new ContentMetrics(10_000, 500, 0, 0), ["devops", "kubernetes"]));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-2", "Advanced Kubernetes", 80m, new ContentMetrics(8_000, 400, 0, 0), ["devops, kubernetes"]));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-3", "Docker for Teams", 70m, new ContentMetrics(7_000, 300, 0, 0), ["containers", "devops", "kubernetes"]));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-4", "Go APIs", 60m, new ContentMetrics(6_000, 200, 0, 0), ["programming", "api", "kubernetes"]));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-5", "Testing Kubernetes", 50m, new ContentMetrics(5_000, 100, 0, 0), ["testing", "kubernetes"]));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-6", "Architecture Notes", 40m, new ContentMetrics(4_000, 90, 0, 0), ["architecture", "programming", "kubernetes"]));

            await dbContext.SaveChangesAsync();
        });
    }

    private static Content CreateContent(Guid providerId, string externalId, string title, decimal finalScore, ContentMetrics metrics, IEnumerable<string> tags)
    {
        return new Content(
            providerId,
            externalId,
            title,
            $"{title} description",
            ContentType.Video,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            metrics,
            new ContentScore(finalScore, 0, 0, finalScore, DateTimeOffset.UtcNow),
            "{\"id\":\"" + externalId + "\"}",
            tags);
    }

    private static int CountOccurrences(string value, string token)
    {
        var count = 0;
        var startIndex = 0;

        while ((startIndex = value.IndexOf(token, startIndex, StringComparison.Ordinal)) >= 0)
        {
            count++;
            startIndex += token.Length;
        }

        return count;
    }
}
