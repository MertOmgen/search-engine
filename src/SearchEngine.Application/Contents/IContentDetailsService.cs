using SearchEngine.Domain.Common;

namespace SearchEngine.Application.Contents;

/// <summary>
/// Retrieves content details by identifier.
/// </summary>
public interface IContentDetailsService
{
    /// <summary>Gets content details by id.</summary>
    Task<Result<ContentDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
