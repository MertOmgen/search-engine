using SearchEngine.Domain.Common;

namespace SearchEngine.Application.Providers;

/// <summary>
/// Fetches and normalizes content items from one configured provider.
/// </summary>
public interface IContentProviderClient
{
    /// <summary>Gets the provider code handled by the client.</summary>
    string ProviderCode { get; }

    /// <summary>Fetches provider content items.</summary>
    Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken);
}
