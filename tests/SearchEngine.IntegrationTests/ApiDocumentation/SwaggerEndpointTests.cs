using System.Net;
using FluentAssertions;

namespace SearchEngine.IntegrationTests.ApiDocumentation;

[Collection(SearchEngineApiCollection.Name)]
public sealed class SwaggerEndpointTests
{
    private readonly SearchEngineApiFactory _factory;

    public SwaggerEndpointTests(SearchEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SwaggerJson_ShouldIncludeControllerXmlSummaries()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var swaggerJson = await response.Content.ReadAsStringAsync();
        swaggerJson.Should().Contain("Searches normalized provider content.");
        swaggerJson.Should().Contain("Synchronizes all active providers.");
    }
}
