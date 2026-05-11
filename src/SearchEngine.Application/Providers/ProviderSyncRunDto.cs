namespace SearchEngine.Application.Providers;

/// <summary>
/// Represents a provider synchronization run in API responses.
/// </summary>
public sealed class ProviderSyncRunDto
{
    /// <summary>Creates a provider synchronization run DTO.</summary>
    public ProviderSyncRunDto(
        Guid id,
        string providerCode,
        string status,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        int totalItems,
        int succeededItems,
        int failedItems,
        string? errorMessage)
    {
        Id = id;
        ProviderCode = providerCode;
        Status = status;
        StartedAt = startedAt;
        CompletedAt = completedAt;
        TotalItems = totalItems;
        SucceededItems = succeededItems;
        FailedItems = failedItems;
        ErrorMessage = errorMessage;
    }

    /// <summary>Gets the synchronization run identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the provider code.</summary>
    public string ProviderCode { get; }

    /// <summary>Gets the synchronization status.</summary>
    public string Status { get; }

    /// <summary>Gets the start timestamp.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Gets the completion timestamp.</summary>
    public DateTimeOffset? CompletedAt { get; }

    /// <summary>Gets the total item count.</summary>
    public int TotalItems { get; }

    /// <summary>Gets the succeeded item count.</summary>
    public int SucceededItems { get; }

    /// <summary>Gets the failed item count.</summary>
    public int FailedItems { get; }

    /// <summary>Gets the error message for failed runs.</summary>
    public string? ErrorMessage { get; }
}
