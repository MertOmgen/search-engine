using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Providers;
using SearchEngine.Domain.Common;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;
using SearchEngine.Domain.Scoring;
using SearchEngine.Infrastructure.Caching;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Coordinates fetching, scoring, upserting, and auditing content from active providers.
/// </summary>
public sealed class ProviderSyncService : IProviderSyncService
{
    private readonly IReadOnlyDictionary<string, IContentProviderClient> _clients;
    private readonly SearchEngineDbContext _dbContext;
    private readonly ISearchResultCache _searchResultCache;
    private readonly ContentScoringService _scoringService;

    /// <summary>Creates a provider synchronization service.</summary>
    public ProviderSyncService(
        SearchEngineDbContext dbContext,
        IEnumerable<IContentProviderClient> clients,
        ContentScoringService scoringService,
        ISearchResultCache searchResultCache)
    {
        _dbContext = dbContext;
        _clients = clients.ToDictionary(client => client.ProviderCode, StringComparer.OrdinalIgnoreCase);
        _scoringService = scoringService;
        _searchResultCache = searchResultCache;
    }

    /// <inheritdoc />
    public async Task<Result<ProviderSyncSummaryDto>> SyncAsync(CancellationToken cancellationToken)
    {
        await EnsureDefaultProvidersAsync(cancellationToken);

        var providers = await _dbContext.Providers
            .AsNoTracking()
            .Where(provider => provider.IsActive)
            .ToListAsync(cancellationToken);

        var succeededProviders = 0;
        var failedProviders = 0;
        var totalItems = 0;
        var succeededItems = 0;
        var failedItems = 0;

        foreach (var provider in providers)
        {
            var syncRun = new ProviderSyncRun(provider.Id);
            _dbContext.ProviderSyncRuns.Add(syncRun);

            if (!_clients.TryGetValue(provider.Code, out var client))
            {
                failedProviders++;
                syncRun.Fail($"No provider client is registered for provider code '{provider.Code}'.", 0, 0, 0);
                continue;
            }

            var fetchResult = await client.FetchAsync(cancellationToken);
            if (fetchResult.IsFailure)
            {
                failedProviders++;
                syncRun.Fail(fetchResult.Error.Message, 0, 0, 0);
                continue;
            }

            var providerSucceededItems = 0;
            var providerFailedItems = 0;

            foreach (var item in fetchResult.Value)
            {
                totalItems++;
                var scoreResult = _scoringService.Calculate(item.ContentType, item.Metrics, item.PublishedAt);
                if (scoreResult.IsFailure)
                {
                    providerFailedItems++;
                    failedItems++;
                    continue;
                }

                await UpsertContentAsync(provider, item, scoreResult.Value, cancellationToken);
                providerSucceededItems++;
                succeededItems++;
            }

            succeededProviders++;
            syncRun.Complete(fetchResult.Value.Count, providerSucceededItems, providerFailedItems);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _searchResultCache.Invalidate();
        }
        catch (DbUpdateException exception)
        {
            return Result.Failure<ProviderSyncSummaryDto>(
                new Error("provider_sync.persistence_failure", $"Provider synchronization could not be persisted: {exception.Message}", ErrorType.PersistenceFailure));
        }

        return Result.Success(new ProviderSyncSummaryDto(
            providers.Count,
            succeededProviders,
            failedProviders,
            totalItems,
            succeededItems,
            failedItems));
    }

    private async Task EnsureDefaultProvidersAsync(CancellationToken cancellationToken)
    {
        var existingCodes = await _dbContext.Providers
            .AsNoTracking()
            .Select(provider => provider.Code)
            .ToListAsync(cancellationToken);
        var existingCodeSet = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var addedDefaultProvider = false;

        foreach (var defaultProvider in DefaultProviderDefinition.All)
        {
            if (existingCodeSet.Contains(defaultProvider.Code) || !_clients.ContainsKey(defaultProvider.Code))
            {
                continue;
            }

            _dbContext.Providers.Add(new Provider(defaultProvider.Name, defaultProvider.Code, defaultProvider.BaseUrl));
            addedDefaultProvider = true;
        }

        if (addedDefaultProvider)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task UpsertContentAsync(Provider provider, ProviderContentItem item, ContentScore score, CancellationToken cancellationToken)
    {
        var content = await _dbContext.Contents.SingleOrDefaultAsync(
            candidate => candidate.ProviderId == provider.Id && candidate.ExternalId == item.ExternalId,
            cancellationToken);

        if (content is null)
        {
            _dbContext.Contents.Add(new Content(
                provider.Id,
                item.ExternalId,
                item.Title,
                item.Description,
                item.ContentType,
                item.PublishedAt,
                item.Metrics,
                score,
                item.RawPayload,
                item.Tags));
            return;
        }

        content.Refresh(item.Title, item.Description, item.PublishedAt, item.Metrics, score, item.RawPayload, item.Tags);
    }
}
