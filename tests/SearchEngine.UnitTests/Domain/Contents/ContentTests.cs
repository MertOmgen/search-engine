using FluentAssertions;
using SearchEngine.Domain.Contents;

namespace SearchEngine.UnitTests.Domain.Contents;

public sealed class ContentTests
{
    [Fact]
    public void Constructor_ShouldStoreProviderItemAsIndependentContent()
    {
        var providerId = Guid.NewGuid();
        var metrics = new ContentMetrics(1_000, 50, 0, 0);
        var score = new ContentScore(1.5m, 5m, 0.5m, 7.75m, DateTimeOffset.UtcNow);

        var content = new Content(
            providerId,
            "video-1",
            "Travel Video",
            "A video about travel.",
            ContentType.Video,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
            metrics,
            score,
            "{\"id\":\"video-1\"}");

        content.ProviderId.Should().Be(providerId);
        content.ExternalId.Should().Be("video-1");
        content.ContentType.Should().Be(ContentType.Video);
        content.Metrics.Should().Be(metrics);
        content.Score.Should().Be(score);
    }

    [Fact]
    public void Refresh_ShouldUpdateMutableProviderFields()
    {
        var content = new Content(
            Guid.NewGuid(),
            "text-1",
            "Old title",
            "Old description",
            ContentType.Text,
            new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero),
            new ContentMetrics(0, 0, 4, 10),
            new ContentScore(4.2m, 3m, 12.5m, 19.7m, DateTimeOffset.UtcNow),
            "{\"id\":\"text-1\",\"title\":\"Old title\"}");

        var newPublishedAt = new DateTimeOffset(2026, 5, 3, 0, 0, 0, TimeSpan.Zero);
        var newMetrics = new ContentMetrics(0, 0, 6, 20);
        var newScore = new ContentScore(6.4m, 5m, 16.66m, 28.06m, DateTimeOffset.UtcNow);

        content.Refresh(
            "New title",
            "New description",
            newPublishedAt,
            newMetrics,
            newScore,
            "{\"id\":\"text-1\",\"title\":\"New title\"}");

        content.Title.Should().Be("New title");
        content.Description.Should().Be("New description");
        content.PublishedAt.Should().Be(newPublishedAt);
        content.Metrics.Should().Be(newMetrics);
        content.Score.Should().Be(newScore);
        content.RawPayload.Should().Contain("New title");
        content.UpdatedAt.Should().BeOnOrAfter(content.CreatedAt);
    }
}
