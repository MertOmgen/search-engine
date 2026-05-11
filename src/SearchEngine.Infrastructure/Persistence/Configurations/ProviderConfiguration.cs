using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SearchEngine.Domain.Providers;

namespace SearchEngine.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures provider persistence mapping.
/// </summary>
public sealed class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        builder.ToTable("Providers");
        builder.HasKey(provider => provider.Id);

        builder.Property(provider => provider.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(provider => provider.Code)
            .HasMaxLength(80)
            .IsRequired();

        builder.HasIndex(provider => provider.Code)
            .IsUnique();

        builder.Property(provider => provider.BaseUrl)
            .HasMaxLength(1000)
            .IsRequired();
    }
}
