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

        builder.HasData(
            new
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "JSON Provider",
                Code = "json-provider",
                BaseUrl = "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1",
                IsActive = true
            },
            new
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "XML Provider",
                Code = "xml-provider",
                BaseUrl = "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2",
                IsActive = true
            });
    }
}
