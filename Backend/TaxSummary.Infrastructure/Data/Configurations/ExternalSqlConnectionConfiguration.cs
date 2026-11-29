using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities.Reporting;

namespace TaxSummary.Infrastructure.Data.Configurations;

public class ExternalSqlConnectionConfiguration : IEntityTypeConfiguration<ExternalSqlConnection>
{
    public void Configure(EntityTypeBuilder<ExternalSqlConnection> builder)
    {
        builder.ToTable("ExternalSqlConnections");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.HasIndex(c => c.Name)
            .IsUnique()
            .HasDatabaseName("IX_ExternalSqlConnections_Name");

        builder.Property(c => c.ServerAddress)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(c => c.Port)
            .IsRequired(false);

        builder.Property(c => c.DatabaseName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(c => c.AuthType)
            .IsRequired()
            .HasMaxLength(30)
            .HasDefaultValue("SqlAuth");

        builder.Property(c => c.Username)
            .HasMaxLength(150);

        builder.Property(c => c.EncryptedPassword)
            .HasColumnType("TEXT");

        builder.Property(c => c.EncryptConnection)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(c => c.TrustServerCertificate)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(c => c.ConnectionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(15);

        builder.Property(c => c.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(c => c.CreatedAt)
            .IsRequired();

        builder.HasOne(c => c.CreatedByUser)
            .WithMany()
            .HasForeignKey(c => c.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
