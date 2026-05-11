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
          "contents": [
            {
              "id": "v1",
              "title": "Go Programming Tutorial",
              "type": "video",
              "metrics": {
                "views": 15000,
                "likes": 1200,
                "duration": "15:30"
              },
              "published_at": "2024-03-15T10:00:00Z",
              "tags": ["programming", "tutorial"]
            }
          ]
        }
        """;

        var result = JsonProviderContentMapper.Map("json-provider", payload);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Single();
        item.ProviderCode.Should().Be("json-provider");
        item.ExternalId.Should().Be("v1");
        item.ContentType.Should().Be(ContentType.Video);
        item.Description.Should().Be("programming, tutorial");
        item.PublishedAt.Offset.Should().Be(TimeSpan.Zero);
        item.Metrics.Views.Should().Be(15000);
        item.Metrics.Likes.Should().Be(1200);
        item.Tags.Should().Equal("programming", "tutorial");
        item.RawPayload.Should().Contain("v1");
    }

    [Fact]
    public void XmlMapper_ShouldMapArticleItem()
    {
        const string payload = """
        <?xml version="1.0" encoding="UTF-8"?>
        <feed>
          <items>
            <item>
              <id>a1</id>
              <headline>Clean Architecture in Go</headline>
              <type>article</type>
              <stats>
                <reading_time>8</reading_time>
                <reactions>450</reactions>
                <comments>25</comments>
              </stats>
              <publication_date>2024-03-14</publication_date>
              <categories>
                <category>programming</category>
                <category>architecture</category>
              </categories>
            </item>
          </items>
        </feed>
        """;

        var result = XmlProviderContentMapper.Map("xml-provider", payload);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Single();
        item.ProviderCode.Should().Be("xml-provider");
        item.ExternalId.Should().Be("a1");
        item.Title.Should().Be("Clean Architecture in Go");
        item.Description.Should().Be("programming, architecture");
        item.ContentType.Should().Be(ContentType.Article);
        item.PublishedAt.Offset.Should().Be(TimeSpan.Zero);
        item.Metrics.ReadingTime.Should().Be(8);
        item.Metrics.Reactions.Should().Be(450);
        item.Metrics.Comments.Should().Be(25);
        item.Tags.Should().Equal("programming", "architecture");
        item.RawPayload.Should().Contain("<id>a1</id>");
    }

    [Fact]
    public void JsonMapper_ShouldReturnParseFailureWhenExternalIdIsMissing()
    {
        const string payload = """
        {
          "contents": [
            {
              "title": "Missing id",
              "type": "video",
              "published_at": "2026-05-01T00:00:00Z",
              "metrics": {
                "views": 10,
                "likes": 1
              }
            }
          ]
        }
        """;

        var result = JsonProviderContentMapper.Map("json-provider", payload);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ParseFailure);
    }
}
