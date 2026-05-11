using Microsoft.Extensions.Diagnostics.HealthChecks;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Api.Health;

/// <summary>
/// Verifies that the configured search engine database can accept connections.
/// </summary>
public sealed class SearchEngineDbContextHealthCheck : IHealthCheck
{
    private readonly SearchEngineDbContext _dbContext;

    /// <summary>Creates the database health check.</summary>
    public SearchEngineDbContextHealthCheck(SearchEngineDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? HealthCheckResult.Healthy("PostgreSQL connection is healthy.")
            : HealthCheckResult.Unhealthy("PostgreSQL connection could not be established.");
    }
}
