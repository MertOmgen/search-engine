using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using System.Net;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Fetches content from the XML mock provider.
/// </summary>
public sealed class XmlProviderClient : IContentProviderClient
{
    private readonly HttpClient _httpClient;

    /// <summary>Creates an XML provider client.</summary>
    public XmlProviderClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public string ProviderCode => "xml-provider";

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProviderContentItem>>> FetchAsync(CancellationToken cancellationToken)
    {
        try
        {
            var payload = await _httpClient.GetStringAsync(string.Empty, cancellationToken);
            return XmlProviderContentMapper.Map(ProviderCode, payload);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.xml_rate_limited", $"XML provider request was rate limited: {exception.Message}", ErrorType.RateLimited));
        }
        catch (HttpRequestException exception)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.xml_unavailable", $"XML provider is unavailable: {exception.Message}", ErrorType.ProviderUnavailable));
        }
        catch (TaskCanceledException exception)
        {
            return Result.Failure<IReadOnlyList<ProviderContentItem>>(
                new Error("provider.xml_timeout", $"XML provider request timed out: {exception.Message}", ErrorType.ProviderUnavailable));
        }
    }
}
