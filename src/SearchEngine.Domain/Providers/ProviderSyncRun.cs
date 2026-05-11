namespace SearchEngine.Domain.Providers;

/// <summary>
/// Records one provider synchronization attempt and its outcome.
/// </summary>
public sealed class ProviderSyncRun
{
    private ProviderSyncRun()
    {
    }

    /// <summary>Creates a synchronization run for a provider.</summary>
    public ProviderSyncRun(Guid providerId)
    {
        Id = Guid.NewGuid();
        ProviderId = providerId;
        StartedAt = DateTimeOffset.UtcNow;
        Status = ProviderSyncStatus.Running;
    }

    /// <summary>Gets the synchronization run identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gets the synchronized provider identifier.</summary>
    public Guid ProviderId { get; private set; }

    /// <summary>Gets the synchronization start timestamp.</summary>
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Gets the synchronization completion timestamp.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Gets the synchronization status.</summary>
    public ProviderSyncStatus Status { get; private set; }

    /// <summary>Gets the total number of provider items processed.</summary>
    public int TotalItems { get; private set; }

    /// <summary>Gets the number of provider items persisted successfully.</summary>
    public int SucceededItems { get; private set; }

    /// <summary>Gets the number of provider items that failed processing.</summary>
    public int FailedItems { get; private set; }

    /// <summary>Gets the error message for failed synchronization runs.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Marks the synchronization run as completed.</summary>
    public void Complete(int totalItems, int succeededItems, int failedItems)
    {
        TotalItems = totalItems;
        SucceededItems = succeededItems;
        FailedItems = failedItems;
        Status = ProviderSyncStatus.Completed;
        ErrorMessage = null;
        CompletedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Marks the synchronization run as failed.</summary>
    public void Fail(string errorMessage, int totalItems, int succeededItems, int failedItems)
    {
        TotalItems = totalItems;
        SucceededItems = succeededItems;
        FailedItems = failedItems;
        Status = ProviderSyncStatus.Failed;
        ErrorMessage = errorMessage;
        CompletedAt = DateTimeOffset.UtcNow;
    }
}
