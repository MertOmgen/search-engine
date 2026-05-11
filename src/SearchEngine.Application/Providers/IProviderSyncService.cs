using SearchEngine.Domain.Common;

namespace SearchEngine.Application.Providers;

/// <summary>
/// Synchronizes content from configured providers.
/// </summary>
public interface IProviderSyncService
{
    /// <summary>Synchronizes all active providers and returns a summary.</summary>
    Task<Result<ProviderSyncSummaryDto>> SyncAsync(CancellationToken cancellationToken);
}
