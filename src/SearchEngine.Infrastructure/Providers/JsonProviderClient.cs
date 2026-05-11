using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using System.Net;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Fetches content from the JSON mock provider.
/// </summary>
public sealed class JsonProviderClient : IContentProviderClient
{
    private readonly HttpClient _httpClient;

    /// <summary>Creates a JSON provider client.</summary>
    public JsonProviderClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public string ProviderCode => "json-provider";

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken)
    {
        try
        {
            var payload = await _httpClient.GetStringAsync(string.Empty, cancellationToken);
            return JsonProviderContentMapper.Map(ProviderCode, payload);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.json_rate_limited", $"JSON provider request was rate limited: {exception.Message}", ErrorType.RateLimited));
        }
        catch (HttpRequestException exception)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.json_unavailable", $"JSON provider is unavailable: {exception.Message}", ErrorType.ProviderUnavailable));
        }
        catch (TaskCanceledException exception)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.json_timeout", $"JSON provider request timed out: {exception.Message}", ErrorType.ProviderUnavailable));
        }
    }
}
