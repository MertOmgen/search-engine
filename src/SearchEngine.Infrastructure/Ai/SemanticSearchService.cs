using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using SearchEngine.Application.Ai;
using SearchEngine.Domain.Common;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Infrastructure.Ai;

/// <summary>
/// Ranks normalized content by embedding similarity using Microsoft.Extensions.AI abstractions.
/// </summary>
public sealed class SemanticSearchService : ISemanticSearchService
{
    private readonly SearchEngineDbContext _dbContext;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddingGenerator;
    private readonly SemanticSearchOptions _options;

    /// <summary>Creates the semantic search service.</summary>
    public SemanticSearchService(
        SearchEngineDbContext dbContext,
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
        IOptions<SemanticSearchOptions> options)
    {
        _dbContext = dbContext;
        _embeddingGenerator = embeddingGenerator;
        _options = options.Value;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SemanticSearchResultDto>>> SearchAsync(SemanticSearchRequest request, CancellationToken cancellationToken)
    {
        var validationResult = Validate(request);
        if (validationResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<SemanticSearchResultDto>>(validationResult.Error);
        }

        var take = NormalizeTake(request.Take);

        try
        {
            var candidates = await LoadCandidatesAsync(take, cancellationToken);
            if (candidates.Count == 0)
            {
                return Result.Success<IReadOnlyList<SemanticSearchResultDto>>([]);
            }

            var queryEmbeddings = await _embeddingGenerator.GenerateAsync([request.Query.Trim()], cancellationToken: cancellationToken);
            var queryVector = queryEmbeddings[0].Vector;
            var candidateEmbeddings = await _embeddingGenerator.GenerateAsync(
                candidates.Select(candidate => candidate.EmbeddingInput),
                cancellationToken: cancellationToken);
            var rankedResults = new List<SemanticSearchResultDto>(candidates.Count);

            for (var index = 0; index < candidates.Count; index++)
            {
                var candidate = candidates[index];
                var candidateVector = candidateEmbeddings[index].Vector;
                var semanticScore = CalculateCosineSimilarity(queryVector, candidateVector);

                rankedResults.Add(new SemanticSearchResultDto(
                    candidate.Id,
                    candidate.ProviderCode,
                    candidate.ExternalId,
                    candidate.Title,
                    candidate.ContentType,
                    candidate.FinalScore,
                    semanticScore,
                    candidate.PublishedAt));
            }

            var results = rankedResults
                .OrderByDescending(result => result.SemanticScore)
                .ThenByDescending(result => result.FinalScore)
                .Take(take)
                .ToList();

            return Result.Success<IReadOnlyList<SemanticSearchResultDto>>(results);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result.Failure<IReadOnlyList<SemanticSearchResultDto>>(
                new Error("ai.semantic_search_failed", $"Semantic search failed: {exception.Message}", ErrorType.AiProviderFailure));
        }
    }

    private static Result Validate(SemanticSearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return Result.Failure(new Error("ai.query_required", "Query is required.", ErrorType.Validation));
        }

        if (request.Take is < 1)
        {
            return Result.Failure(new Error("ai.take_invalid", "Take must be greater than zero.", ErrorType.Validation));
        }

        return Result.Success();
    }

    private int NormalizeTake(int? requestedTake)
    {
        var take = requestedTake ?? _options.DefaultTake;
        return Math.Min(take, _options.MaxTake);
    }

    private async Task<IReadOnlyList<SemanticSearchCandidate>> LoadCandidatesAsync(int take, CancellationToken cancellationToken)
    {
        var candidateCount = Math.Max(take, _options.MaxCandidateCount);

        // The MVP keeps vectors outside the database, so the candidate set is capped before
        // embedding generation to keep manual AI checks predictable and inexpensive.
        var rows = await (from content in _dbContext.Contents.AsNoTracking()
                          join provider in _dbContext.Providers.AsNoTracking()
                              on content.ProviderId equals provider.Id
                          orderby content.Score.FinalScore descending
                          select new
                          {
                              Content = content,
                              ProviderCode = provider.Code
                          })
            .Take(candidateCount)
            .ToListAsync(cancellationToken);

        return rows
            // Tags are intentionally read after materialization. Npgsql can map string[]
            // directly, while EF InMemory is stricter around projecting array properties.
            .Select(row => new SemanticSearchCandidate(
                row.Content.Id,
                row.ProviderCode,
                row.Content.ExternalId,
                row.Content.Title,
                row.Content.ContentType.ToString().ToLowerInvariant(),
                row.Content.Score.FinalScore,
                row.Content.PublishedAt,
                BuildEmbeddingInput(row.Content.Title, row.Content.Description, row.Content.Tags)))
            .ToList();
    }

    private static string BuildEmbeddingInput(string title, string description, IEnumerable<string> tags)
    {
        return title + Environment.NewLine + description + Environment.NewLine + string.Join(", ", tags);
    }

    private static double CalculateCosineSimilarity(ReadOnlyMemory<float> left, ReadOnlyMemory<float> right)
    {
        var leftSpan = left.Span;
        var rightSpan = right.Span;
        var length = Math.Min(leftSpan.Length, rightSpan.Length);

        if (length == 0)
        {
            return 0;
        }

        double dotProduct = 0;
        double leftMagnitude = 0;
        double rightMagnitude = 0;

        for (var index = 0; index < length; index++)
        {
            var leftValue = leftSpan[index];
            var rightValue = rightSpan[index];

            dotProduct += leftValue * rightValue;
            leftMagnitude += leftValue * leftValue;
            rightMagnitude += rightValue * rightValue;
        }

        if (leftMagnitude == 0 || rightMagnitude == 0)
        {
            return 0;
        }

        return dotProduct / (Math.Sqrt(leftMagnitude) * Math.Sqrt(rightMagnitude));
    }

    private sealed record SemanticSearchCandidate(
        Guid Id,
        string ProviderCode,
        string ExternalId,
        string Title,
        string ContentType,
        decimal FinalScore,
        DateTimeOffset PublishedAt,
        string EmbeddingInput);

}
