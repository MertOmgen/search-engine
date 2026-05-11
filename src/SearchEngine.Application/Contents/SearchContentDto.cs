namespace SearchEngine.Application.Contents;

/// <summary>
/// Represents one content row returned by search.
/// </summary>
public sealed class SearchContentDto
{
    /// <summary>Creates a search content result row.</summary>
    public SearchContentDto(Guid id, string providerCode, string externalId, string title, string contentType, decimal finalScore, DateTimeOffset publishedAt)
    {
        Id = id;
        ProviderCode = providerCode;
        ExternalId = externalId;
        Title = title;
        ContentType = contentType;
        FinalScore = finalScore;
        PublishedAt = publishedAt;
    }

    /// <summary>Gets the content identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the provider code.</summary>
    public string ProviderCode { get; }

    /// <summary>Gets the provider-specific content identifier.</summary>
    public string ExternalId { get; }

    /// <summary>Gets the content title.</summary>
    public string Title { get; }

    /// <summary>Gets the normalized content type.</summary>
    public string ContentType { get; }

    /// <summary>Gets the final score.</summary>
    public decimal FinalScore { get; }

    /// <summary>Gets the publication timestamp.</summary>
    public DateTimeOffset PublishedAt { get; }
}
