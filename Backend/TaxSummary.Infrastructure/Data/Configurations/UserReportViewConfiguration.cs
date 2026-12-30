using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities.Reporting;

namespace TaxSummary.Infrastructure.Data.Configurations;

public sealed class UserReportViewConfiguration : IEntityTypeConfiguration<UserReportView>
{
    public void Configure(EntityTypeBuilder<UserReportView> builder)
    {
        builder.ToTable("UserReportViews");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId)
            .IsRequired();

        builder.Property(x => x.ReportCode)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.LastViewedAtUtc)
            .IsRequired();

        builder.HasIndex(x => new { x.UserId, x.ReportCode })
            .IsUnique();
    }
}
