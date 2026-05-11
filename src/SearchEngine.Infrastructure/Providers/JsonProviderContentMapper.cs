using System.Text.Json;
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
            if (!document.RootElement.TryGetProperty("items", out var itemsElement) || itemsElement.ValueKind != JsonValueKind.Array)
            {
                return ParseFailure("JSON provider payload must contain an items array.");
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

        var publishedAtText = GetString(itemElement, "publishedAt");
        if (!DateTimeOffset.TryParse(publishedAtText, out var publishedAt))
        {
            return Result.Failure<ProviderContentItem>(
                new Error("provider.invalid_published_at", "Provider item has an invalid publishedAt value.", ErrorType.ParseFailure));
        }

        var metrics = contentTypeResult.Value == ContentType.Video
            ? new ContentMetrics(GetLong(itemElement, "views"), GetLong(itemElement, "likes"), 0, 0)
            : new ContentMetrics(0, 0, GetInt(itemElement, "readingTime"), GetLong(itemElement, "reactions"));

        return Result.Success(new ProviderContentItem(
            providerCode,
            externalId,
            GetString(itemElement, "title") ?? string.Empty,
            GetString(itemElement, "description") ?? string.Empty,
            contentTypeResult.Value,
            publishedAt,
            metrics,
            itemElement.GetRawText()));
    }

    private static Result<ContentType> ParseContentType(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "video" => Result.Success(ContentType.Video),
            "text" => Result.Success(ContentType.Text),
            _ => Result.Failure<ContentType>(
                new Error("provider.invalid_content_type", "Provider item has an invalid content type.", ErrorType.ParseFailure))
        };
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static long GetLong(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt64(out var value) ? value : 0;
    }

    private static int GetInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value) ? value : 0;
    }

    private static Result<IReadOnlyList<ProviderContentItem>> ParseFailure(string message)
    {
        return Result.Failure<IReadOnlyList<ProviderContentItem>>(
            new Error("provider.json_parse_failure", message, ErrorType.ParseFailure));
    }
}
