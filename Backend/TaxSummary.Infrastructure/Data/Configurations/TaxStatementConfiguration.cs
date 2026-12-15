using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities.TaxDebt;

namespace TaxSummary.Infrastructure.Data.Configurations;

public class TaxStatementDossierConfiguration : IEntityTypeConfiguration<TaxStatementDossier>
{
    public void Configure(EntityTypeBuilder<TaxStatementDossier> builder)
    {
        builder.ToTable("TaxStatementDossiers");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Title).IsRequired().HasMaxLength(300);
        builder.Property(d => d.TaxpayerName).IsRequired().HasMaxLength(300);
        builder.Property(d => d.NationalId).HasMaxLength(40);
        builder.Property(d => d.EconomicCode).HasMaxLength(40);
        builder.Property(d => d.TaxSource).HasMaxLength(250);
        builder.Property(d => d.TaxOffice).HasMaxLength(250);
        builder.Property(d => d.YearsSpan).HasMaxLength(80);
        builder.Property(d => d.SourceType).IsRequired();
        builder.Property(d => d.SourceFileName).HasMaxLength(300);

        builder.Property(d => d.TotalDebit).HasPrecision(18, 2);
        builder.Property(d => d.TotalCredit).HasPrecision(18, 2);
        builder.Property(d => d.NetBalance).HasPrecision(18, 2);
        builder.Property(d => d.CalculatedPenaltyTotal).HasPrecision(18, 2);

        builder.HasOne(d => d.CreatedByUser)
            .WithMany()
            .HasForeignKey(d => d.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(d => d.Entries)
            .WithOne(e => e.Dossier)
            .HasForeignKey(e => e.DossierId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => d.NationalId);
        builder.HasIndex(d => d.CreatedAt);
    }
}

public class TaxStatementEntryConfiguration : IEntityTypeConfiguration<TaxStatementEntry>
{
    public void Configure(EntityTypeBuilder<TaxStatementEntry> builder)
    {
        builder.ToTable("TaxStatementEntries");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.DebtType).IsRequired().HasMaxLength(400);
        builder.Property(e => e.TxnType).IsRequired().HasMaxLength(250);
        builder.Property(e => e.TaxYear).IsRequired().HasMaxLength(30);
        builder.Property(e => e.Period).IsRequired().HasMaxLength(30);
        builder.Property(e => e.Description).IsRequired().HasMaxLength(2000);
        builder.Property(e => e.Entity).IsRequired().HasMaxLength(300);
        builder.Property(e => e.TxnId).IsRequired().HasMaxLength(120);
        builder.Property(e => e.ValueDate).IsRequired().HasMaxLength(30);
        builder.Property(e => e.ApplyDate).IsRequired().HasMaxLength(30);
        builder.Property(e => e.SettleMark).IsRequired().HasMaxLength(40);
        builder.Property(e => e.SettleDate).IsRequired().HasMaxLength(30);
        builder.Property(e => e.Direction).IsRequired().HasMaxLength(16);

        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Debit).HasPrecision(18, 2);
        builder.Property(e => e.Credit).HasPrecision(18, 2);

        builder.HasIndex(e => new { e.DossierId, e.RowOrder });
    }
}

public class TaxSqlStatementSourceConfiguration : IEntityTypeConfiguration<TaxSqlStatementSource>
{
    public void Configure(EntityTypeBuilder<TaxSqlStatementSource> builder)
    {
        builder.ToTable("TaxSqlStatementSources");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Title).IsRequired().HasMaxLength(250);
        builder.Property(s => s.QueryMode).IsRequired().HasMaxLength(30);
        builder.Property(s => s.SchemaName).IsRequired().HasMaxLength(128);
        builder.Property(s => s.ObjectName).IsRequired().HasMaxLength(256);
        builder.Property(s => s.ColumnMappingJson).IsRequired();

        builder.HasOne(s => s.CreatedByUser)
            .WithMany()
            .HasForeignKey(s => s.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(s => s.ConnectionId);
        builder.HasIndex(s => s.CreatedAt);
    }
}
