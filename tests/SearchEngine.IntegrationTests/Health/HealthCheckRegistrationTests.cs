using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace SearchEngine.IntegrationTests.Health;

[Collection(SearchEngineApiCollection.Name)]
public sealed class HealthCheckRegistrationTests
{
    private readonly SearchEngineApiFactory _factory;

    public HealthCheckRegistrationTests(SearchEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void HealthChecks_ShouldIncludePostgresReadinessCheck()
    {
        var options = _factory.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>();

        options.Value.Registrations.Should().Contain(registration => registration.Name == "postgres");
    }
}
