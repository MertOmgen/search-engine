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
    public async Task Dashboard_ShouldRenderTurkishGridWithFiltersAndFiveRowsPerPage()
    {
        await _factory.ResetDatabaseAsync();
        await SeedDashboardContentAsync();
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("İçerik Arama Paneli");
        html.Should().Contain("Anahtar Kelime");
        html.Should().Contain("Başlık");
        html.Should().Contain("İçerik Türü");
        html.Should().Contain("Skor");
        html.Should().Contain("#2dc44d");
        html.Should().Contain("#a7e0c0");
        html.Should().Contain(".content-row:nth-child(even)");
        html.Should().NotContain("radial-gradient");
        html.Should().Contain("grid-filter");
        html.Should().NotContain(">Provider<");
        html.Should().NotContain(">Published<");
        html.Should().NotContain(">Search<");
        CountOccurrences(html, "<tr class=\"content-row\">").Should().Be(5);
    }

    private async Task SeedDashboardContentAsync()
    {
        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            var provider = await dbContext.Providers.SingleAsync(provider => provider.Code == "json-provider");

            for (var index = 1; index <= 6; index++)
            {
                dbContext.Contents.Add(new Content(
                    provider.Id,
                    $"video-{index}",
                    $"Video {index}",
                    $"Video {index} description",
                    ContentType.Video,
                    new DateTimeOffset(2026, 5, index, 0, 0, 0, TimeSpan.Zero),
                    new ContentMetrics(1_000 + index, 50, 0, 0),
                    new ContentScore(index, 0, 0, index, DateTimeOffset.UtcNow),
                    "{\"id\":\"video-" + index + "\"}"));
            }

            await dbContext.SaveChangesAsync();
        });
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
