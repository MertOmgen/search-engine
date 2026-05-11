using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;

namespace SearchEngine.Domain.Scoring;

/// <summary>
/// Selects the correct scoring strategy and calculates final score components.
/// </summary>
public sealed class ContentScoringService
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly IReadOnlyDictionary<ContentType, IContentScoringStrategy> _strategies;

    /// <summary>Creates a scoring service with available strategies and a clock.</summary>
    public ContentScoringService(IEnumerable<IContentScoringStrategy> strategies, Func<DateTimeOffset> clock)
    {
        _strategies = strategies.ToDictionary(strategy => strategy.ContentType);
        _clock = clock;
    }

    /// <summary>Calculates score components for content metrics and publication date.</summary>
    public Result<ContentScore> Calculate(ContentType contentType, ContentMetrics metrics, DateTimeOffset publishedAt)
    {
        if (!_strategies.TryGetValue(contentType, out var strategy))
        {
            return Result.Failure<ContentScore>(
                new Error("score.unsupported_content_type", $"Unsupported content type: {contentType}.", ErrorType.Validation));
        }

        var baseScore = strategy.CalculateBaseScore(metrics);
        var freshnessScore = CalculateFreshnessScore(publishedAt, _clock());
        var interactionScore = strategy.CalculateInteractionScore(metrics);
        var finalScore = baseScore * strategy.Coefficient + freshnessScore + interactionScore;

        return Result.Success(new ContentScore(baseScore, freshnessScore, interactionScore, finalScore, _clock()));
    }

    private static decimal CalculateFreshnessScore(DateTimeOffset publishedAt, DateTimeOffset now)
    {
        var age = now - publishedAt;

        if (age <= TimeSpan.FromDays(7))
        {
            return 5m;
        }

        if (age <= TimeSpan.FromDays(30))
        {
            return 3m;
        }

        return age <= TimeSpan.FromDays(90) ? 1m : 0m;
    }
}
