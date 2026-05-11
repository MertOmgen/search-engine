using Microsoft.Extensions.Options;
using SearchEngine.Application.Ai;
using SearchEngine.Domain.Common;

namespace SearchEngine.Infrastructure.Ai;

/// <summary>
/// Returns a controlled failure when semantic search is disabled or not fully configured.
/// </summary>
public sealed class NoOpSemanticSearchService : ISemanticSearchService
{
    private readonly SemanticSearchOptions _options;

    /// <summary>Creates the fallback semantic search service.</summary>
    public NoOpSemanticSearchService(IOptions<SemanticSearchOptions> options)
    {
        _options = options.Value;
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SemanticSearchResultDto>>> SearchAsync(SemanticSearchRequest request, CancellationToken cancellationToken)
    {
        var errorMessage = _options.Enabled
            ? "Semantic search is enabled, but no embedding generator is registered."
            : "Semantic search is disabled.";

        var result = Result.Failure<IReadOnlyList<SemanticSearchResultDto>>(
            new Error("ai.semantic_search_unavailable", errorMessage, ErrorType.AiProviderFailure));

        return Task.FromResult(result);
    }
}
