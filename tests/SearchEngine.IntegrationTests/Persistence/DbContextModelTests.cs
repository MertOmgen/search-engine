using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.IntegrationTests.Persistence;

public sealed class DbContextModelTests
{
    [Fact]
    public void Model_ShouldConfigureProviderContentIdentityAsUnique()
    {
        using var dbContext = CreateDbContext();

        var contentEntity = dbContext.Model.FindEntityType(typeof(Content));

        contentEntity.Should().NotBeNull();
        var uniqueIdentityIndex = contentEntity!.GetIndexes()
            .Single(index => index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Content.ProviderId), nameof(Content.ExternalId)]));
        uniqueIdentityIndex.IsUnique.Should().BeTrue();
    }

    [Fact]
    public void Model_ShouldOwnMetricsAndScoreValueObjects()
    {
        using var dbContext = CreateDbContext();

        var contentEntity = dbContext.Model.FindEntityType(typeof(Content));

        contentEntity.Should().NotBeNull();
        contentEntity!.FindNavigation(nameof(Content.Metrics))!.TargetEntityType.IsOwned().Should().BeTrue();
        contentEntity.FindNavigation(nameof(Content.Score))!.TargetEntityType.IsOwned().Should().BeTrue();
    }

    [Fact]
    public void Model_ShouldStoreRawPayloadAsTextForJsonAndXml()
    {
        using var dbContext = CreateDbContext();

        var contentEntity = dbContext.Model.FindEntityType(typeof(Content));

        contentEntity.Should().NotBeNull();
        contentEntity!.FindProperty(nameof(Content.RawPayload))!.GetColumnType().Should().Be("text");
    }

    [Fact]
    public void Model_ShouldStoreProviderTagsAsTextArray()
    {
        using var dbContext = CreateDbContext();

        var contentEntity = dbContext.Model.FindEntityType(typeof(Content));

        contentEntity.Should().NotBeNull();
        contentEntity!.FindProperty(nameof(Content.Tags))!.GetColumnType().Should().Be("text[]");
        contentEntity.FindProperty(nameof(Content.TagsText))!.GetColumnType().Should().Be("text");
    }

    [Fact]
    public void Model_ShouldConfigureProviderSyncRunRelationship()
    {
        using var dbContext = CreateDbContext();

        var syncRunEntity = dbContext.Model.FindEntityType(typeof(ProviderSyncRun));

        syncRunEntity.Should().NotBeNull();
        syncRunEntity!.GetForeignKeys()
            .Should()
            .Contain(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Provider));
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseNpgsql("Host=localhost;Database=search_engine_model_tests;Username=test;Password=test")
            .Options;

        return new SearchEngineDbContext(options);
    }
}
