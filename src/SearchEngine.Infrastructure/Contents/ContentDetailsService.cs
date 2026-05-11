using Microsoft.EntityFrameworkCore;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Common;
using SearchEngine.Infrastructure.Persistence;

namespace SearchEngine.Infrastructure.Contents;

/// <summary>
/// Retrieves content details from persistence.
/// </summary>
public sealed class ContentDetailsService : IContentDetailsService
{
    private readonly SearchEngineDbContext _dbContext;

    /// <summary>Creates a content details service.</summary>
    public ContentDetailsService(SearchEngineDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<Result<ContentDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await (from content in _dbContext.Contents.AsNoTracking()
                         join provider in _dbContext.Providers.AsNoTracking()
                             on content.ProviderId equals provider.Id
                         where content.Id == id
                         select new
                         {
                             Content = content,
                             ProviderCode = provider.Code
                         })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return Result.Failure<ContentDetailsDto>(
                new Error("content.not_found", "Content was not found.", ErrorType.NotFound));
        }

        return Result.Success(new ContentDetailsDto(
            row.Content.Id,
            row.ProviderCode,
            row.Content.ExternalId,
            row.Content.Title,
            row.Content.Description,
            row.Content.ContentType.ToString().ToLowerInvariant(),
            row.Content.Score.FinalScore,
            row.Content.PublishedAt,
            row.Content.Tags));
    }
}
