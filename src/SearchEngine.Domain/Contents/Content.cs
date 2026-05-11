namespace SearchEngine.Domain.Contents;

/// <summary>
/// Represents a single normalized provider item listed independently in search results.
/// </summary>
public sealed class Content
{
    private Content()
    {
        ExternalId = string.Empty;
        Title = string.Empty;
        Description = string.Empty;
        RawPayload = string.Empty;
        Tags = [];
        TagsText = string.Empty;
        Metrics = new ContentMetrics(0, 0, 0, 0);
        Score = new ContentScore(0, 0, 0, 0, DateTimeOffset.UtcNow);
    }

    /// <summary>Creates a normalized provider content item.</summary>
    public Content(
        Guid providerId,
        string externalId,
        string title,
        string description,
        ContentType contentType,
        DateTimeOffset publishedAt,
        ContentMetrics metrics,
        ContentScore score,
        string rawPayload,
        IEnumerable<string>? tags = null)
    {
        Id = Guid.NewGuid();
        ProviderId = providerId;
        ExternalId = externalId;
        Title = title;
        Description = description;
        ContentType = contentType;
        PublishedAt = publishedAt;
        Metrics = metrics;
        Score = score;
        RawPayload = rawPayload;
        Tags = NormalizeTags(tags);
        TagsText = BuildTagsText(Tags);
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    /// <summary>Gets the content identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gets the owning provider identifier.</summary>
    public Guid ProviderId { get; private set; }

    /// <summary>Gets the provider-specific identifier.</summary>
    public string ExternalId { get; private set; }

    /// <summary>Gets the content title.</summary>
    public string Title { get; private set; }

    /// <summary>Gets the content description.</summary>
    public string Description { get; private set; }

    /// <summary>Gets the normalized content type.</summary>
    public ContentType ContentType { get; private set; }

    /// <summary>Gets the provider publication date.</summary>
    public DateTimeOffset PublishedAt { get; private set; }

    /// <summary>Gets the metrics used for scoring.</summary>
    public ContentMetrics Metrics { get; private set; }

    /// <summary>Gets the calculated score components.</summary>
    public ContentScore Score { get; private set; }

    /// <summary>Gets the raw provider payload for audit and troubleshooting.</summary>
    public string RawPayload { get; private set; }

    /// <summary>Gets normalized tags or categories supplied by the provider.</summary>
    public string[] Tags { get; private set; }

    /// <summary>Gets a lowercase searchable representation of provider tags.</summary>
    public string TagsText { get; private set; }

    /// <summary>Gets the creation timestamp.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets the update timestamp.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Refreshes mutable fields when a provider item is synchronized again.</summary>
    public void Refresh(
        string title,
        string description,
        DateTimeOffset publishedAt,
        ContentMetrics metrics,
        ContentScore score,
        string rawPayload,
        IEnumerable<string>? tags = null)
    {
        Title = title;
        Description = description;
        PublishedAt = publishedAt;
        Metrics = metrics;
        Score = score;
        RawPayload = rawPayload;
        Tags = NormalizeTags(tags);
        TagsText = BuildTagsText(Tags);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string[] NormalizeTags(IEnumerable<string>? tags)
    {
        return tags?
            .Select(tag => tag.Trim())
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
    }

    private static string BuildTagsText(IEnumerable<string> tags)
    {
        return string.Join(' ', tags).ToLowerInvariant();
    }
}
