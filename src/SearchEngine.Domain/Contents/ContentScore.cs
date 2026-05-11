namespace SearchEngine.Domain.Contents;

/// <summary>
/// Stores the calculated score components for a content item.
/// </summary>
public sealed class ContentScore
{
    private ContentScore()
    {
    }

    /// <summary>Creates score components calculated from the case-study formula.</summary>
    public ContentScore(decimal baseScore, decimal freshnessScore, decimal interactionScore, decimal finalScore, DateTimeOffset scoredAt)
    {
        BaseScore = baseScore;
        FreshnessScore = freshnessScore;
        InteractionScore = interactionScore;
        FinalScore = finalScore;
        ScoredAt = scoredAt;
    }

    /// <summary>Gets the base score component.</summary>
    public decimal BaseScore { get; private set; }

    /// <summary>Gets the freshness score component.</summary>
    public decimal FreshnessScore { get; private set; }

    /// <summary>Gets the interaction score component.</summary>
    public decimal InteractionScore { get; private set; }

    /// <summary>Gets the final score.</summary>
    public decimal FinalScore { get; private set; }

    /// <summary>Gets the score calculation timestamp.</summary>
    public DateTimeOffset ScoredAt { get; private set; }
}
