using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using SearchEngine.Application.Ai;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Infrastructure.Ai;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.IntegrationTests.Ai;

public sealed class SemanticSearchServiceTests
{
    [Fact]
    public async Task SearchAsync_ShouldGenerateCandidateEmbeddingsInSingleBatch()
    {
        await using var dbContext = CreateDbContext();
        var provider = new Provider("JSON Provider", "json-provider", "https://provider.test");
        dbContext.Providers.Add(provider);
        dbContext.Contents.Add(CreateContent(provider.Id, "kube", "Kubernetes Guide", 20m, ["kubernetes", "devops"]));
        dbContext.Contents.Add(CreateContent(provider.Id, "cooking", "Cooking Basics", 10m, ["food"]));
        await dbContext.SaveChangesAsync();
        var embeddingGenerator = new RecordingEmbeddingGenerator();
        var service = new SemanticSearchService(
            dbContext,
            embeddingGenerator,
            Options.Create(new SemanticSearchOptions { Enabled = true, DefaultTake = 5, MaxTake = 10, MaxCandidateCount = 10 }));

        var result = await service.SearchAsync(new SemanticSearchRequest("kubernetes", 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : string.Empty);
        result.Value.Select(item => item.ExternalId).Should().StartWith("kube");
        embeddingGenerator.InputBatches.Should().HaveCount(2);
        embeddingGenerator.InputBatches[0].Should().Equal("kubernetes");
        embeddingGenerator.InputBatches[1].Should().HaveCount(2);
    }

    private static Content CreateContent(Guid providerId, string externalId, string title, decimal finalScore, IEnumerable<string> tags)
    {
        return new Content(
            providerId,
            externalId,
            title,
            $"{title} description",
            ContentType.Article,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(0, 0, 5, 20),
            new ContentScore(finalScore, 0, 0, finalScore, DateTimeOffset.UtcNow),
            "{\"id\":\"" + externalId + "\"}",
            tags);
    }

    private static SearchEngineDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SearchEngineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new SearchEngineDbContext(options);
    }

    private sealed class RecordingEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public List<string[]> InputBatches { get; } = [];

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var batch = values.ToArray();
            InputBatches.Add(batch);

            var embeddings = batch.Select(value =>
            {
                var normalized = value.ToLowerInvariant();
                var vector = normalized.Contains("kubernetes", StringComparison.Ordinal)
                    ? new ReadOnlyMemory<float>([1f, 0f])
                    : new ReadOnlyMemory<float>([0f, 1f]);

                return new Embedding<float>(vector);
            });

            return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings));
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            return null;
        }

        public void Dispose()
        {
        }
    }
}
