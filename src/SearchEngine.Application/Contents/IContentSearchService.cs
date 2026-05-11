using SearchEngine.Domain.Common;

namespace SearchEngine.Application.Contents;

/// <summary>
/// Searches normalized provider content.
/// </summary>
public interface IContentSearchService
{
    /// <summary>Searches content with filtering, sorting, and pagination.</summary>
    Task<Result<PagedResult<SearchContentDto>>> SearchAsync(SearchContentsRequest request, CancellationToken cancellationToken);
}
