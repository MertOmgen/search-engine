using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Contents;

namespace SearchEngine.IntegrationTests.Contents;

[Collection(SearchEngineApiCollection.Name)]
public sealed class SearchEndpointTests
{
    private readonly SearchEngineApiFactory _factory;

    public SearchEndpointTests(SearchEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Search_ShouldFilterVideoContentAndSortByFinalScoreDescending()
    {
        await _factory.ResetDatabaseAsync();
        await SeedSearchContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/contents/search?q=travel&type=video&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<SearchContentDto>>();
        result.Should().NotBeNull();
        result!.TotalCount.Should().Be(2);
        result.Items.Select(item => item.ExternalId).Should().Equal("video-high", "video-low");
        result.Items.Should().OnlyContain(item => item.ContentType == "video");
    }

    [Fact]
    public async Task Search_ShouldApplyPagination()
    {
        await _factory.ResetDatabaseAsync();
        await SeedSearchContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/contents/search?sortBy=finalScore&sortDirection=desc&page=2&pageSize=1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<SearchContentDto>>();
        result.Should().NotBeNull();
        result!.TotalCount.Should().Be(3);
        result.Items.Should().ContainSingle();
        result.Items.Single().ExternalId.Should().Be("video-high");
    }

    [Fact]
    public async Task Search_ShouldTreatTextTypeAsArticleAlias()
    {
        await _factory.ResetDatabaseAsync();
        await SeedSearchContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/contents/search?q=travel&type=text&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<SearchContentDto>>();
        result.Should().NotBeNull();
        result!.TotalCount.Should().Be(1);
        result.Items.Single().ExternalId.Should().Be("article-1");
        result.Items.Single().ContentType.Should().Be("article");
    }

    [Fact]
    public async Task Search_ShouldReturnProblemDetailsForInvalidPage()
    {
        await _factory.ResetDatabaseAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/contents/search?page=0");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Title.Should().Be("search.validation_failed");
    }

    private async Task SeedSearchContentAsync()
    {
        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            var provider = await dbContext.Providers.SingleAsync(provider => provider.Code == "json-provider");
            dbContext.Contents.Add(CreateContent(provider.Id, "video-low", "Budget travel", ContentType.Video, 5m));
            dbContext.Contents.Add(CreateContent(provider.Id, "video-high", "Luxury travel", ContentType.Video, 20m));
            dbContext.Contents.Add(CreateContent(provider.Id, "article-1", "Travel article", ContentType.Article, 50m));
            await dbContext.SaveChangesAsync();
        });
    }

    private static Content CreateContent(Guid providerId, string externalId, string title, ContentType contentType, decimal finalScore)
    {
        return new Content(
            providerId,
            externalId,
            title,
            $"{title} description",
            contentType,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            contentType == ContentType.Video ? new ContentMetrics(1_000, 50, 0, 0) : new ContentMetrics(0, 0, 5, 25),
            new ContentScore(finalScore, 0, 0, finalScore, DateTimeOffset.UtcNow),
            "{\"id\":\"" + externalId + "\"}");
    }
}
