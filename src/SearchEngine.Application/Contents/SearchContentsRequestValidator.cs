using FluentValidation;

namespace SearchEngine.Application.Contents;

/// <summary>
/// Validates content search parameters before query execution.
/// </summary>
public sealed class SearchContentsRequestValidator : AbstractValidator<SearchContentsRequest>
{
    private static readonly string[] AllowedTypes = ["video", "article", "text"];
    private static readonly string[] AllowedSortFields = ["finalScore", "popularity", "relevance", "publishedAt"];
    private static readonly string[] AllowedSortDirections = ["asc", "desc"];

    /// <summary>Creates the validator.</summary>
    public SearchContentsRequestValidator()
    {
        RuleFor(request => request.Page).GreaterThanOrEqualTo(1);
        RuleFor(request => request.PageSize).InclusiveBetween(1, 100);
        RuleFor(request => request.Type)
            .Must(value => string.IsNullOrWhiteSpace(value) || AllowedTypes.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Type must be video, article, or text.");
        RuleFor(request => request.SortBy)
            .Must(value => AllowedSortFields.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortBy is not supported.");
        RuleFor(request => request.SortDirection)
            .Must(value => AllowedSortDirections.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be asc or desc.");
    }
}
