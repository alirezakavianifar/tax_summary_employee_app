using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Infrastructure.Data.Configurations;

public sealed class LlmEmbeddingEntryConfiguration : IEntityTypeConfiguration<LlmEmbeddingEntry>
{
    public void Configure(EntityTypeBuilder<LlmEmbeddingEntry> builder)
    {
        builder.ToTable("LlmEmbeddingEntries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceType)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.SourceKey)
            .IsRequired()
            .HasMaxLength(160);

        builder.Property(x => x.ContentHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.VectorBlob)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(200);

        builder.Property(x => x.ClauseLabel)
            .HasMaxLength(120);

        builder.Property(x => x.TextExcerpt)
            .HasMaxLength(2000);

        builder.HasIndex(x => new { x.SourceType, x.SourceKey, x.Model })
            .IsUnique();
    }
}
