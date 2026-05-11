using FluentAssertions;
using SearchEngine.Application.Contents;

namespace SearchEngine.UnitTests.Application.Contents;

public sealed class SearchContentsRequestValidatorTests
{
    [Fact]
    public void Validate_ShouldPassForDefaultSearchRequest()
    {
        var validator = new SearchContentsRequestValidator();
        var request = new SearchContentsRequest(null, null, "finalScore", "desc", 1, 20);

        var result = validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldPassForArticleType()
    {
        var validator = new SearchContentsRequestValidator();
        var request = new SearchContentsRequest(null, "article", "finalScore", "desc", 1, 20);

        var result = validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldPassForTextTypeAlias()
    {
        var validator = new SearchContentsRequestValidator();
        var request = new SearchContentsRequest(null, "text", "finalScore", "desc", 1, 20);

        var result = validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20, null, "finalScore", "desc")]
    [InlineData(1, 0, null, "finalScore", "desc")]
    [InlineData(1, 101, null, "finalScore", "desc")]
    [InlineData(1, 20, "audio", "finalScore", "desc")]
    [InlineData(1, 20, null, "unsupported", "desc")]
    [InlineData(1, 20, null, "finalScore", "sideways")]
    public void Validate_ShouldRejectUnsupportedSearchParameters(int page, int pageSize, string? type, string sortBy, string sortDirection)
    {
        var validator = new SearchContentsRequestValidator();
        var request = new SearchContentsRequest(null, type, sortBy, sortDirection, page, pageSize);

        var result = validator.Validate(request);

        result.IsValid.Should().BeFalse();
    }
}
