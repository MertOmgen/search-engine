using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Contents;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.IntegrationTests.Contents;

public sealed class ContentDetailsServiceTests
{
    [Fact]
    public async Task GetByIdAsync_ShouldReturnContentDetails()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        var content = CreateContent(provider.Id);
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(content);
        await dbContext.SaveChangesAsync();
        var service = new ContentDetailsService(dbContext);

        var result = await service.GetByIdAsync(content.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(content.Id);
        result.Value.ProviderCode.Should().Be("json-provider");
        result.Value.ExternalId.Should().Be("video-1");
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNotFoundForMissingContent()
    {
        await using var dbContext = CreateDbContext();
        var service = new ContentDetailsService(dbContext);

        var result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private static Content CreateContent(Guid providerId)
    {
        return new Content(
            providerId,
            "video-1",
            "Travel video",
            "Travel video description",
            ContentType.Video,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(1_000, 50, 0, 0),
            new ContentScore(1m, 5m, 0.5m, 7m, DateTimeOffset.UtcNow),
            "{\"id\":\"video-1\"}");
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SearchEngineDbContext(options);
    }
}
