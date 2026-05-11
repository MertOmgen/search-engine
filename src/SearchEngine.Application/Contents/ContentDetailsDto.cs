namespace SearchEngine.Application.Contents;

/// <summary>
/// Represents detailed content information returned by id.
/// </summary>
public sealed class ContentDetailsDto
{
    /// <summary>Creates a content details response.</summary>
    public ContentDetailsDto(
        Guid id,
        string providerCode,
        string externalId,
        string title,
        string description,
        string contentType,
        decimal finalScore,
        DateTimeOffset publishedAt,
        IReadOnlyList<string>? tags = null)
    {
        Id = id;
        ProviderCode = providerCode;
        ExternalId = externalId;
        Title = title;
        Description = description;
        ContentType = contentType;
        FinalScore = finalScore;
        PublishedAt = publishedAt;
        Tags = tags ?? [];
    }

    /// <summary>Gets the content identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the provider code.</summary>
    public string ProviderCode { get; }

    /// <summary>Gets the provider-specific identifier.</summary>
    public string ExternalId { get; }

    /// <summary>Gets the title.</summary>
    public string Title { get; }

    /// <summary>Gets the description.</summary>
    public string Description { get; }

    /// <summary>Gets the normalized content type.</summary>
    public string ContentType { get; }

    /// <summary>Gets the final score.</summary>
    public decimal FinalScore { get; }

    /// <summary>Gets the publication timestamp.</summary>
    public DateTimeOffset PublishedAt { get; }

    /// <summary>Gets normalized provider tags or categories.</summary>
    public IReadOnlyList<string> Tags { get; }
}
