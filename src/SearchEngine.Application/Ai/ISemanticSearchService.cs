using SearchEngine.Domain.Common;

namespace SearchEngine.Application.Ai;

/// <summary>
/// Performs optional semantic search over normalized content.
/// </summary>
public interface ISemanticSearchService
{
    /// <summary>
    /// Ranks content semantically for the supplied natural-language query.
    /// </summary>
    Task<Result<IReadOnlyList<SemanticSearchResultDto>>> SearchAsync(SemanticSearchRequest request, CancellationToken cancellationToken);
}
