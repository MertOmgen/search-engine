using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SearchEngine.Domain.Providers;

namespace SearchEngine.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures provider synchronization run persistence mapping.
/// </summary>
public sealed class ProviderSyncRunConfiguration : IEntityTypeConfiguration<ProviderSyncRun>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ProviderSyncRun> builder)
    {
        builder.ToTable("ProviderSyncRuns");
        builder.HasKey(syncRun => syncRun.Id);

        builder.HasOne<Provider>()
            .WithMany()
            .HasForeignKey(syncRun => syncRun.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(syncRun => syncRun.Status)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(syncRun => syncRun.ErrorMessage)
            .HasMaxLength(2000);
    }
}
