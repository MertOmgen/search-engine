using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Persistence;
using SearchEngine.Infrastructure.Providers;

namespace SearchEngine.IntegrationTests.Providers;

public sealed class ProviderSyncRunQueryServiceTests
{
    [Fact]
    public async Task ListAsync_ShouldReturnRecentSyncRunsWithProviderCode()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        var syncRun = new ProviderSyncRun(provider.Id);
        syncRun.Complete(3, 3, 0);
        dbContext.Providers.Add(provider);
        dbContext.ProviderSyncRuns.Add(syncRun);
        await dbContext.SaveChangesAsync();
        var service = new ProviderSyncRunQueryService(dbContext);

        var result = await service.ListAsync(CancellationToken.None);

        result.Should().ContainSingle();
        result.Single().ProviderCode.Should().Be("json-provider");
        result.Single().Status.Should().Be("Completed");
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SearchEngineDbContext(options);
    }
}
