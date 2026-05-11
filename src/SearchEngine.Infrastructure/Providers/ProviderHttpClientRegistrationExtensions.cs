using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Registers provider HTTP clients with endpoint, rate-limit, retry, timeout, and circuit-breaker policies.
/// </summary>
public static class ProviderHttpClientRegistrationExtensions
{
    /// <summary>Registers a typed provider HTTP client with configured resilience behavior.</summary>
    public static IHttpClientBuilder AddProviderHttpClient<TClient>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName,
        string defaultEndpointUrl)
        where TClient : class
    {
        var options = ProviderHttpClientOptions.FromConfiguration(configuration, sectionName, defaultEndpointUrl);

        var httpClientBuilder = services
            .AddHttpClient<TClient>(client =>
            {
                client.BaseAddress = new Uri(options.EndpointUrl);
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler(() => new ProviderRateLimitHandler(options.RequestsPerMinute));

        httpClientBuilder.AddStandardResilienceHandler(resilience =>
        {
            resilience.Retry.MaxRetryAttempts = options.RetryCount;
            resilience.Retry.Delay = TimeSpan.FromMilliseconds(options.RetryDelayMilliseconds);
            resilience.Retry.BackoffType = DelayBackoffType.Exponential;
            resilience.Retry.UseJitter = true;

            resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            resilience.TotalRequestTimeout.Timeout = CalculateTotalTimeout(options);
        });

        return httpClientBuilder;
    }

    private static TimeSpan CalculateTotalTimeout(ProviderHttpClientOptions options)
    {
        var attempts = options.RetryCount + 1;
        var retryDelayBudgetSeconds = Math.Ceiling(options.RetryDelayMilliseconds / 1000d) * options.RetryCount;
        var totalSeconds = (options.TimeoutSeconds * attempts) + retryDelayBudgetSeconds + 1;

        return TimeSpan.FromSeconds(totalSeconds);
    }
}
