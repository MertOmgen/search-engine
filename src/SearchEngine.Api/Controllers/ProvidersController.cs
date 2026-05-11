using Microsoft.AspNetCore.Mvc;
using SearchEngine.Api.Common;
using SearchEngine.Application.Providers;

namespace SearchEngine.Api.Controllers;

/// <summary>
/// Exposes provider synchronization endpoints.
/// </summary>
[ApiController]
[Route("api/providers")]
public sealed class ProvidersController : ControllerBase
{
    private readonly IProviderSyncRunQueryService _syncRunQueryService;
    private readonly IProviderSyncService _syncService;

    /// <summary>Creates a providers controller.</summary>
    public ProvidersController(IProviderSyncService syncService, IProviderSyncRunQueryService syncRunQueryService)
    {
        _syncService = syncService;
        _syncRunQueryService = syncRunQueryService;
    }

    /// <summary>Synchronizes all active providers.</summary>
    [HttpPost("sync")]
    [ProducesResponseType(typeof(ProviderSyncSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ProviderSyncSummaryDto>> Sync(CancellationToken cancellationToken)
    {
        var result = await _syncService.SyncAsync(cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Lists recent provider synchronization runs.</summary>
    [HttpGet("sync-runs")]
    [ProducesResponseType(typeof(IReadOnlyList<ProviderSyncRunDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProviderSyncRunDto>>> GetSyncRuns(CancellationToken cancellationToken)
    {
        var runs = await _syncRunQueryService.ListAsync(cancellationToken);

        return Ok(runs);
    }
}
