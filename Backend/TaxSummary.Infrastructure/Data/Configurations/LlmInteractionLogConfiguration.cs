using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Infrastructure.Data.Configurations;

public sealed class LlmInteractionLogConfiguration : IEntityTypeConfiguration<LlmInteractionLog>
{
    public void Configure(EntityTypeBuilder<LlmInteractionLog> builder)
    {
        builder.ToTable("LlmInteractionLogs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FeatureKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Username)
            .HasMaxLength(100);

        builder.Property(x => x.Role)
            .HasMaxLength(100);

        builder.Property(x => x.Model)
            .HasMaxLength(100);

        builder.Property(x => x.InputHash)
            .HasMaxLength(64);

        builder.Property(x => x.PromptSummary)
            .HasMaxLength(500);

        builder.Property(x => x.ErrorCode)
            .HasMaxLength(100);

        builder.HasIndex(x => new { x.FeatureKey, x.InputHash });
        builder.HasIndex(x => x.CreatedAt);
    }
}
