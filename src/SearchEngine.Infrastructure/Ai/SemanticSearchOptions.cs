namespace SearchEngine.Infrastructure.Ai;

/// <summary>
/// Configures the optional semantic search integration.
/// </summary>
public sealed class SemanticSearchOptions
{
    /// <summary>Gets the configuration section name for semantic search.</summary>
    public const string SectionName = "Ai:SemanticSearch";

    /// <summary>Gets or sets a value indicating whether semantic search is enabled.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets the default number of semantic search results to return.</summary>
    public int DefaultTake { get; set; } = 5;

    /// <summary>Gets or sets the maximum number of semantic search results a caller can request.</summary>
    public int MaxTake { get; set; } = 20;

    /// <summary>Gets or sets the maximum number of high-scoring content rows embedded for one request.</summary>
    public int MaxCandidateCount { get; set; } = 100;
}
