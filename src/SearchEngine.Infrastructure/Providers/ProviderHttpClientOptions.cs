using Microsoft.Extensions.Configuration;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Defines endpoint and resilience settings for a provider HTTP client.
/// </summary>
public sealed class ProviderHttpClientOptions
{
    private const int DefaultRetryCount = 2;
    private const int DefaultRetryDelayMilliseconds = 200;
    private const int DefaultTimeoutSeconds = 10;
    private const int DefaultRequestsPerMinute = 60;

    /// <summary>Gets the provider endpoint URL.</summary>
    public required string EndpointUrl { get; init; }

    /// <summary>Gets the number of retry attempts for transient HTTP failures.</summary>
    public int RetryCount { get; init; } = DefaultRetryCount;

    /// <summary>Gets the base retry delay in milliseconds.</summary>
    public int RetryDelayMilliseconds { get; init; } = DefaultRetryDelayMilliseconds;

    /// <summary>Gets the per-attempt timeout in seconds.</summary>
    public int TimeoutSeconds { get; init; } = DefaultTimeoutSeconds;

    /// <summary>Gets the maximum number of outbound provider requests allowed per minute.</summary>
    public int RequestsPerMinute { get; init; } = DefaultRequestsPerMinute;

    /// <summary>Creates options from a provider configuration section.</summary>
    public static ProviderHttpClientOptions FromConfiguration(
        IConfiguration configuration,
        string sectionName,
        string defaultEndpointUrl)
    {
        var section = configuration.GetSection(sectionName);

        return new ProviderHttpClientOptions
        {
            EndpointUrl = GetString(section, "EndpointUrl", defaultEndpointUrl),
            RetryCount = GetInt(section, "RetryCount", DefaultRetryCount, minimum: 1),
            RetryDelayMilliseconds = GetInt(section, "RetryDelayMilliseconds", DefaultRetryDelayMilliseconds, minimum: 1),
            TimeoutSeconds = GetInt(section, "TimeoutSeconds", DefaultTimeoutSeconds, minimum: 1),
            RequestsPerMinute = GetInt(section, "RequestsPerMinute", DefaultRequestsPerMinute, minimum: 1)
        };
    }

    private static string GetString(IConfiguration section, string key, string fallback)
    {
        var value = section[key];
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static int GetInt(IConfiguration section, string key, int fallback, int minimum)
    {
        return int.TryParse(section[key], out var value) && value >= minimum ? value : fallback;
    }
}
