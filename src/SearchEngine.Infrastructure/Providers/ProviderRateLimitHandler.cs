using System.Net;
using System.Threading.RateLimiting;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Applies a local token-bucket budget before outbound provider HTTP calls are sent.
/// </summary>
public sealed class ProviderRateLimitHandler : DelegatingHandler
{
    private readonly TokenBucketRateLimiter _limiter;

    /// <summary>Creates a rate limit handler with a fixed per-minute request budget.</summary>
    public ProviderRateLimitHandler(int requestsPerMinute)
    {
        _limiter = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = requestsPerMinute,
            TokensPerPeriod = requestsPerMinute,
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var lease = _limiter.AttemptAcquire(1);
        if (!lease.IsAcquired)
        {
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                RequestMessage = request,
                ReasonPhrase = "Provider request limit exceeded"
            };
        }

        return await base.SendAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _limiter.Dispose();
        }

        base.Dispose(disposing);
    }
}
