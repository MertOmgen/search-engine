namespace SearchEngine.Application.Providers;

/// <summary>
/// Summarizes a provider synchronization operation.
/// </summary>
public sealed class ProviderSyncSummaryDto
{
    /// <summary>Creates a provider synchronization summary.</summary>
    public ProviderSyncSummaryDto(int totalProviders, int succeededProviders, int failedProviders, int totalItems, int succeededItems, int failedItems)
    {
        TotalProviders = totalProviders;
        SucceededProviders = succeededProviders;
        FailedProviders = failedProviders;
        TotalItems = totalItems;
        SucceededItems = succeededItems;
        FailedItems = failedItems;
    }

    /// <summary>Gets the number of active providers processed.</summary>
    public int TotalProviders { get; }

    /// <summary>Gets the number of providers synchronized successfully.</summary>
    public int SucceededProviders { get; }

    /// <summary>Gets the number of providers that failed synchronization.</summary>
    public int FailedProviders { get; }

    /// <summary>Gets the number of provider items seen.</summary>
    public int TotalItems { get; }

    /// <summary>Gets the number of provider items persisted successfully.</summary>
    public int SucceededItems { get; }

    /// <summary>Gets the number of provider items that failed processing.</summary>
    public int FailedItems { get; }
}
