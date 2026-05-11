using SearchEngine.Domain.Contents;

namespace SearchEngine.Domain.Scoring;

/// <summary>
/// Applies the PDF text-content scoring formula to normalized article content.
/// </summary>
public sealed class ArticleScoringStrategy : IContentScoringStrategy
{
    /// <inheritdoc />
    public ContentType ContentType => ContentType.Article;

    /// <inheritdoc />
    public decimal Coefficient => 1.0m;

    /// <inheritdoc />
    public decimal CalculateBaseScore(ContentMetrics metrics) => metrics.ReadingTime + metrics.Reactions / 50m;

    /// <inheritdoc />
    public decimal CalculateInteractionScore(ContentMetrics metrics)
    {
        // Reading time is provider-controlled; zero should not turn malformed data into a runtime exception.
        return metrics.ReadingTime > 0 ? metrics.Reactions / (decimal)metrics.ReadingTime * 5m : 0m;
    }
}
