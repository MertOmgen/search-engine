namespace SearchEngine.Application.Providers;

/// <summary>
/// Reads provider synchronization run history.
/// </summary>
public interface IProviderSyncRunQueryService
{
    /// <summary>Lists recent provider synchronization runs.</summary>
    Task<IReadOnlyList<ProviderSyncRunDto>> ListAsync(CancellationToken cancellationToken);
}
