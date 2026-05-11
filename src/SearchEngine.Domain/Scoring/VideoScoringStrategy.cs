using SearchEngine.Domain.Contents;

namespace SearchEngine.Domain.Scoring;

/// <summary>
/// Applies the PDF scoring formula for video content.
/// </summary>
public sealed class VideoScoringStrategy : IContentScoringStrategy
{
    /// <inheritdoc />
    public ContentType ContentType => ContentType.Video;

    /// <inheritdoc />
    public decimal Coefficient => 1.5m;

    /// <inheritdoc />
    public decimal CalculateBaseScore(ContentMetrics metrics) => metrics.Views / 1000m + metrics.Likes / 100m;

    /// <inheritdoc />
    public decimal CalculateInteractionScore(ContentMetrics metrics)
    {
        // Provider feeds can legally contain zero views; clamp interaction to keep scoring deterministic.
        return metrics.Views > 0 ? metrics.Likes / (decimal)metrics.Views * 10m : 0m;
    }
}
