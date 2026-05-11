using System.Text.Json;
using System.Globalization;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Maps JSON provider payloads into normalized provider content items.
/// </summary>
public static class JsonProviderContentMapper
{
    /// <summary>Maps a JSON payload into normalized content items.</summary>
    public static Result<IReadOnlyList<ProviderContentItem>> Map(string providerCode, string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("contents", out var itemsElement) || itemsElement.ValueKind != JsonValueKind.Array)
            {
                return ParseFailure("JSON provider payload must contain a contents array.");
            }

            var items = new List<ProviderContentItem>();
            foreach (var itemElement in itemsElement.EnumerateArray())
            {
                var item = MapItem(providerCode, itemElement);
                if (item.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<ProviderContentItem>>(item.Error);
                }

                items.Add(item.Value);
            }

            return Result.Success<IReadOnlyList<ProviderContentItem>>(items);
        }
        catch (JsonException exception)
        {
            return ParseFailure($"JSON provider payload could not be parsed: {exception.Message}");
        }
    }

    private static Result<ProviderContentItem> MapItem(string providerCode, JsonElement itemElement)
    {
        var externalId = GetString(itemElement, "id");
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return Result.Failure<ProviderContentItem>(
                new Error("provider.item_missing_id", "Provider item is missing an external id.", ErrorType.ParseFailure));
        }

        var contentTypeResult = ParseContentType(GetString(itemElement, "type"));
        if (contentTypeResult.IsFailure)
        {
            return Result.Failure<ProviderContentItem>(contentTypeResult.Error);
        }

        var publishedAtText = GetString(itemElement, "published_at");
        if (!TryParseProviderDate(publishedAtText, out var publishedAt))
        {
            return Result.Failure<ProviderContentItem>(
                new Error("provider.invalid_published_at", "Provider item has an invalid published_at value.", ErrorType.ParseFailure));
        }

        var metricsElement = itemElement.TryGetProperty("metrics", out var currentMetrics) && currentMetrics.ValueKind == JsonValueKind.Object
            ? currentMetrics
            : default;
        var tags = ReadStringArray(itemElement, "tags");
        var metrics = contentTypeResult.Value == ContentType.Video
            ? new ContentMetrics(GetLong(metricsElement, "views"), GetLong(metricsElement, "likes"), 0, 0)
            : new ContentMetrics(0, 0, GetInt(metricsElement, "reading_time"), GetLong(metricsElement, "reactions"), GetLong(metricsElement, "comments"));

        return Result.Success(new ProviderContentItem(
            providerCode,
            externalId,
            GetString(itemElement, "title") ?? string.Empty,
            BuildDescription(tags),
            contentTypeResult.Value,
            publishedAt,
            metrics,
            itemElement.GetRawText(),
            tags));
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

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static bool TryParseProviderDate(string? value, out DateTimeOffset publishedAt)
    {
        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out publishedAt);
    }

    private static long GetLong(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt64(out var value) ? value : 0;
    }

    private static int GetInt(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value) ? value : 0;
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return property
            .EnumerateArray()
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .ToArray();
    }

    private static string BuildDescription(IReadOnlyList<string> tags)
    {
        return tags.Count > 0 ? string.Join(", ", tags) : string.Empty;
    }

    private static Result<IReadOnlyList<ProviderContentItem>> ParseFailure(string message)
    {
        return Result.Failure<IReadOnlyList<ProviderContentItem>>(
            new Error("provider.json_parse_failure", message, ErrorType.ParseFailure));
    }
}
