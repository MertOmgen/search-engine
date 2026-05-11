namespace SearchEngine.Application.Ai;

/// <summary>
/// Represents one content row ranked by semantic similarity.
/// </summary>
public sealed record SemanticSearchResultDto(
    Guid Id,
    string ProviderCode,
    string ExternalId,
    string Title,
    string ContentType,
    decimal FinalScore,
    double SemanticScore,
    DateTimeOffset PublishedAt);
