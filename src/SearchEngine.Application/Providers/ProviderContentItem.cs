using SearchEngine.Domain.Contents;

namespace SearchEngine.Application.Providers;

/// <summary>
/// Represents a provider item after JSON/XML payloads are normalized.
/// </summary>
public sealed class ProviderContentItem
{
    /// <summary>Creates a normalized provider content item.</summary>
    public ProviderContentItem(
        string providerCode,
        string externalId,
        string title,
        string description,
        ContentType contentType,
        DateTimeOffset publishedAt,
        ContentMetrics metrics,
        string rawPayload,
        IEnumerable<string>? tags = null)
    {
        ProviderCode = providerCode;
        ExternalId = externalId;
        Title = title;
        Description = description;
        ContentType = contentType;
        PublishedAt = publishedAt;
        Metrics = metrics;
        RawPayload = rawPayload;
        Tags = NormalizeTags(tags);
    }

    /// <summary>Gets the provider code.</summary>
    public string ProviderCode { get; }

    /// <summary>Gets the provider-specific content identifier.</summary>
    public string ExternalId { get; }

    /// <summary>Gets the content title.</summary>
    public string Title { get; }

    /// <summary>Gets the content description.</summary>
    public string Description { get; }

    /// <summary>Gets the normalized content type.</summary>
    public ContentType ContentType { get; }

    /// <summary>Gets the provider publication timestamp.</summary>
    public DateTimeOffset PublishedAt { get; }

    /// <summary>Gets the normalized metrics used for scoring.</summary>
    public ContentMetrics Metrics { get; }

    /// <summary>Gets the raw source payload for this provider item.</summary>
    public string RawPayload { get; }

    /// <summary>Gets normalized tags or categories supplied by the provider.</summary>
    public IReadOnlyList<string> Tags { get; }

    private static IReadOnlyList<string> NormalizeTags(IEnumerable<string>? tags)
    {
        return tags?
            .Select(tag => tag.Trim())
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
    }
}
