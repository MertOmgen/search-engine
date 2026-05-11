using FluentAssertions;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Infrastructure.Providers;

namespace SearchEngine.UnitTests.Infrastructure.Providers;

public sealed class ProviderMapperTests
{
    [Fact]
    public void JsonMapper_ShouldMapVideoItem()
    {
        const string payload = """
        {
          "items": [
            {
              "id": "video-1",
              "title": "Travel Video",
              "description": "A provider video item.",
              "type": "video",
              "publishedAt": "2026-05-01T00:00:00Z",
              "views": 12000,
              "likes": 450
            }
          ]
        }
        """;

        var result = JsonProviderContentMapper.Map("json-provider", payload);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Single();
        item.ProviderCode.Should().Be("json-provider");
        item.ExternalId.Should().Be("video-1");
        item.ContentType.Should().Be(ContentType.Video);
        item.Metrics.Views.Should().Be(12000);
        item.Metrics.Likes.Should().Be(450);
        item.RawPayload.Should().Contain("video-1");
    }

    [Fact]
    public void XmlMapper_ShouldMapTextItem()
    {
        const string payload = """
        <contents>
          <content>
            <id>text-1</id>
            <title>Travel Article</title>
            <description>A provider text item.</description>
            <type>text</type>
            <publishedAt>2026-04-20T00:00:00Z</publishedAt>
            <readingTime>7</readingTime>
            <reactions>35</reactions>
          </content>
        </contents>
        """;

        var result = XmlProviderContentMapper.Map("xml-provider", payload);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Single();
        item.ProviderCode.Should().Be("xml-provider");
        item.ExternalId.Should().Be("text-1");
        item.ContentType.Should().Be(ContentType.Text);
        item.Metrics.ReadingTime.Should().Be(7);
        item.Metrics.Reactions.Should().Be(35);
        item.RawPayload.Should().Contain("<id>text-1</id>");
    }

    [Fact]
    public void JsonMapper_ShouldReturnParseFailureWhenExternalIdIsMissing()
    {
        const string payload = """
        {
          "items": [
            {
              "title": "Missing id",
              "type": "video",
              "publishedAt": "2026-05-01T00:00:00Z",
              "views": 10,
              "likes": 1
            }
          ]
        }
        """;

        var result = JsonProviderContentMapper.Map("json-provider", payload);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ParseFailure);
    }
}
