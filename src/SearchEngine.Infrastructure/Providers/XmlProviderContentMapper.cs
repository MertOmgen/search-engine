using System.Globalization;
using System.Xml.Linq;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Maps XML provider payloads into normalized provider content items.
/// </summary>
public static class XmlProviderContentMapper
{
    /// <summary>Maps an XML payload into normalized content items.</summary>
    public static Result<IReadOnlyList<ProviderContentItem>> Map(string providerCode, string payload)
    {
        try
        {
            var document = XDocument.Parse(payload);
            var items = new List<ProviderContentItem>();

            foreach (var contentElement in document.Descendants("item"))
            {
                var item = MapItem(providerCode, contentElement);
                if (item.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<ProviderContentItem>>(item.Error);
                }

                items.Add(item.Value);
            }

            return Result.Success<IReadOnlyList<ProviderContentItem>>(items);
        }
        catch (Exception exception) when (exception is System.Xml.XmlException or InvalidOperationException)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.xml_parse_failure", $"XML provider payload could not be parsed: {exception.Message}", ErrorType.ParseFailure));
        }
    }

    private static Result<ProviderContentItem> MapItem(string providerCode, XElement contentElement)
    {
        var externalId = GetValue(contentElement, "id");
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return Result.Failure<ProviderContentItem>(
                new Error("provider.item_missing_id", "Provider item is missing an external id.", ErrorType.ParseFailure));
        }

        var contentTypeResult = ParseContentType(GetValue(contentElement, "type"));
        if (contentTypeResult.IsFailure)
        {
            return Result.Failure<ProviderContentItem>(contentTypeResult.Error);
        }

        if (!TryParseProviderDate(GetValue(contentElement, "publication_date"), out var publishedAt))
        {
            return Result.Failure<ProviderContentItem>(
                new Error("provider.invalid_published_at", "Provider item has an invalid publication_date value.", ErrorType.ParseFailure));
        }

        var statsElement = contentElement.Element("stats");
        string[] categories = contentElement
            .Element("categories")?
            .Elements("category")
            .Select(category => category.Value)
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .ToArray() ?? Array.Empty<string>();
        var metrics = contentTypeResult.Value == ContentType.Video
            ? new ContentMetrics(GetLong(statsElement, "views"), GetLong(statsElement, "likes"), 0, 0)
            : new ContentMetrics(0, 0, GetInt(statsElement, "reading_time"), GetLong(statsElement, "reactions"), GetLong(statsElement, "comments"));

        return Result.Success(new ProviderContentItem(
            providerCode,
            externalId,
            GetValue(contentElement, "headline") ?? string.Empty,
            BuildDescription(categories),
            contentTypeResult.Value,
            publishedAt,
            metrics,
            contentElement.ToString(SaveOptions.DisableFormatting),
            categories));
    }

    private static Result<ContentType> ParseContentType(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "video" => Result.Success(ContentType.Video),
            "article" or "text" => Result.Success(ContentType.Article),
            _ => Result.Failure<ContentType>(
                new Error("provider.invalid_content_type", "Provider item has an invalid content type.", ErrorType.ParseFailure))
        };
    }

    private static string? GetValue(XElement? element, string name) => element?.Element(name)?.Value;

    private static long GetLong(XElement? element, string name) => long.TryParse(GetValue(element, name), out var value) ? value : 0;

    private static int GetInt(XElement? element, string name) => int.TryParse(GetValue(element, name), out var value) ? value : 0;

    private static string BuildDescription(IReadOnlyList<string> categories)
    {
        return categories.Count > 0 ? string.Join(", ", categories) : string.Empty;
    }

    private static bool TryParseProviderDate(string? value, out DateTimeOffset publishedAt)
    {
        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out publishedAt);
    }
}
