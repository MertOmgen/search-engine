using FluentAssertions;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Scoring;

namespace SearchEngine.UnitTests.Domain.Scoring;

public sealed class ContentScoringServiceTests
{
    [Fact]
    public void Calculate_ShouldScoreVideoUsingCaseFormula()
    {
        var now = new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);
        var service = CreateService(now);

        var result = service.Calculate(ContentType.Video, new ContentMetrics(10_000, 500, 0, 0), now.AddDays(-3));

        result.IsSuccess.Should().BeTrue();
        result.Value.BaseScore.Should().Be(15m);
        result.Value.FreshnessScore.Should().Be(5m);
        result.Value.InteractionScore.Should().Be(0.5m);
        result.Value.FinalScore.Should().Be(28.0m);
    }

    [Fact]
    public void Calculate_ShouldScoreArticleUsingCaseFormula()
    {
        var now = new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);
        var service = CreateService(now);

        var result = service.Calculate(ContentType.Article, new ContentMetrics(0, 0, 8, 100, 12), now.AddDays(-20));

        result.IsSuccess.Should().BeTrue();
        result.Value.BaseScore.Should().Be(10m);
        result.Value.FreshnessScore.Should().Be(3m);
        result.Value.InteractionScore.Should().Be(62.5m);
        result.Value.FinalScore.Should().Be(75.5m);
    }

    [Fact]
    public void Calculate_ShouldAvoidDivisionByZeroForVideoViews()
    {
        var now = new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);
        var service = CreateService(now);

        var result = service.Calculate(ContentType.Video, new ContentMetrics(0, 25, 0, 0), now.AddMonths(-5));

        result.IsSuccess.Should().BeTrue();
        result.Value.InteractionScore.Should().Be(0m);
        result.Value.FinalScore.Should().Be(0.375m);
    }

    [Fact]
    public void Calculate_ShouldAvoidDivisionByZeroForArticleReadingTime()
    {
        var now = new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);
        var service = CreateService(now);

        var result = service.Calculate(ContentType.Article, new ContentMetrics(0, 0, 0, 40, 5), now.AddDays(-91));

        result.IsSuccess.Should().BeTrue();
        result.Value.FreshnessScore.Should().Be(0m);
        result.Value.InteractionScore.Should().Be(0m);
        result.Value.FinalScore.Should().Be(0.8m);
    }

    private static ContentScoringService CreateService(DateTimeOffset now)
    {
        return new ContentScoringService(
            [new VideoScoringStrategy(), new ArticleScoringStrategy()],
            () => now);
    }
}
