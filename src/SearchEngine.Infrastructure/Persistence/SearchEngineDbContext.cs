using Microsoft.EntityFrameworkCore;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;

namespace SearchEngine.Infrastructure.Persistence;

/// <summary>
/// EF Core database context for content, provider, and synchronization state.
/// </summary>
public sealed class SearchEngineDbContext : DbContext
{
    /// <summary>Creates the database context.</summary>
    public SearchEngineDbContext(DbContextOptions<SearchEngineDbContext> options)
        : base(options)
    {
    }

    /// <summary>Gets provider records.</summary>
    public DbSet<Provider> Providers => Set<Provider>();

    /// <summary>Gets normalized provider content records.</summary>
    public DbSet<Content> Contents => Set<Content>();

    /// <summary>Gets provider synchronization run records.</summary>
    public DbSet<ProviderSyncRun> ProviderSyncRuns => Set<ProviderSyncRun>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SearchEngineDbContext).Assembly);
    }
}
