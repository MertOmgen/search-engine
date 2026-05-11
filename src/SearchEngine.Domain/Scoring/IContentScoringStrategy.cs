using SearchEngine.Domain.Contents;

namespace SearchEngine.Domain.Scoring;

/// <summary>
/// Calculates score components for one supported content type.
/// </summary>
public interface IContentScoringStrategy
{
    /// <summary>Gets the content type handled by this strategy.</summary>
    ContentType ContentType { get; }

    /// <summary>Gets the weighting coefficient for the strategy content type.</summary>
    decimal Coefficient { get; }

    /// <summary>Calculates the base score for the supplied metrics.</summary>
    decimal CalculateBaseScore(ContentMetrics metrics);

    /// <summary>Calculates the interaction score for the supplied metrics.</summary>
    decimal CalculateInteractionScore(ContentMetrics metrics);
}
