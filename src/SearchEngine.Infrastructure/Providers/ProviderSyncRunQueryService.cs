using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Providers;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Reads provider synchronization run history from persistence.
/// </summary>
public sealed class ProviderSyncRunQueryService : IProviderSyncRunQueryService
{
    private readonly SearchEngineDbContext _dbContext;

    /// <summary>Creates a provider synchronization run query service.</summary>
    public ProviderSyncRunQueryService(SearchEngineDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProviderSyncRunDto>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await (from syncRun in _dbContext.ProviderSyncRuns.AsNoTracking()
                          join provider in _dbContext.Providers.AsNoTracking()
                              on syncRun.ProviderId equals provider.Id
                          orderby syncRun.StartedAt descending
                          select new
                          {
                              SyncRun = syncRun,
                              ProviderCode = provider.Code
                          })
            .Take(50)
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new ProviderSyncRunDto(
                row.SyncRun.Id,
                row.ProviderCode,
                row.SyncRun.Status.ToString(),
                row.SyncRun.StartedAt,
                row.SyncRun.CompletedAt,
                row.SyncRun.TotalItems,
                row.SyncRun.SucceededItems,
                row.SyncRun.FailedItems,
                row.SyncRun.ErrorMessage))
            .ToList();
    }
}
