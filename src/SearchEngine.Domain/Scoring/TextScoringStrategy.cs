using SearchEngine.Domain.Contents;

namespace SearchEngine.Domain.Scoring;

/// <summary>
/// Applies the PDF scoring formula for text content.
/// </summary>
public sealed class TextScoringStrategy : IContentScoringStrategy
{
    /// <inheritdoc />
    public ContentType ContentType => ContentType.Text;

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
