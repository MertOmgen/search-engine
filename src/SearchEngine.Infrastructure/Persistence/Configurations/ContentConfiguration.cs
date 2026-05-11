using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SearchEngine.Domain.Contents;
using SearchEngine.Domain.Providers;

namespace SearchEngine.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures normalized content persistence mapping.
/// </summary>
public sealed class ContentConfiguration : IEntityTypeConfiguration<Content>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Content> builder)
    {
        builder.ToTable("Contents");
        builder.HasKey(content => content.Id);

        builder.HasOne<Provider>()
            .WithMany()
            .HasForeignKey(content => content.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(content => new { content.ProviderId, content.ExternalId })
            .IsUnique();

        builder.Property(content => content.ExternalId)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(content => content.Title)
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(content => content.Description)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(content => content.ContentType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(content => content.RawPayload)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(content => content.Tags)
            .HasColumnType("text[]")
            .IsRequired();

        builder.Property(content => content.TagsText)
            .HasColumnType("text")
            .IsRequired();

        builder.OwnsOne(content => content.Metrics, metrics =>
        {
            metrics.Property(metric => metric.Views).HasColumnName("Views");
            metrics.Property(metric => metric.Likes).HasColumnName("Likes");
            metrics.Property(metric => metric.ReadingTime).HasColumnName("ReadingTime");
            metrics.Property(metric => metric.Reactions).HasColumnName("Reactions");
            metrics.Property(metric => metric.Comments).HasColumnName("Comments");
        });

        builder.OwnsOne(content => content.Score, score =>
        {
            score.Property(value => value.BaseScore).HasColumnName("BaseScore").HasPrecision(18, 4);
            score.Property(value => value.FreshnessScore).HasColumnName("FreshnessScore").HasPrecision(18, 4);
            score.Property(value => value.InteractionScore).HasColumnName("InteractionScore").HasPrecision(18, 4);
            score.Property(value => value.FinalScore).HasColumnName("FinalScore").HasPrecision(18, 4);
            score.Property(value => value.ScoredAt).HasColumnName("ScoredAt");
        });
    }
}
