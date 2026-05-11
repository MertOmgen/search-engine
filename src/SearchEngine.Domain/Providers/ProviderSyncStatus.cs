namespace SearchEngine.Domain.Providers;

/// <summary>
/// Describes the lifecycle state of a provider synchronization run.
/// </summary>
public enum ProviderSyncStatus
{
    /// <summary>The synchronization run is still executing.</summary>
    Running,

    /// <summary>The synchronization run completed.</summary>
    Completed,

    /// <summary>The synchronization run failed.</summary>
    Failed
}
