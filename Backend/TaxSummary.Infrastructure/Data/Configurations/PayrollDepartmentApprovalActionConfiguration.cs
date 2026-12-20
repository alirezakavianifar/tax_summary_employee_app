using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Infrastructure.Data.Configurations;

public class PayrollDepartmentApprovalActionConfiguration : IEntityTypeConfiguration<PayrollDepartmentApprovalAction>
{
    public void Configure(EntityTypeBuilder<PayrollDepartmentApprovalAction> builder)
    {
        builder.ToTable("PayrollDepartmentApprovalActions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ActionType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.FromStepKey)
            .HasMaxLength(64);

        builder.Property(x => x.ToStepKey)
            .HasMaxLength(64);

        builder.Property(x => x.PerformedByRole)
            .HasMaxLength(100);

        builder.Property(x => x.Notes)
            .HasMaxLength(1000);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasIndex(x => x.PayrollDepartmentEntryId)
            .HasDatabaseName("IX_PayrollDepartmentApprovalActions_EntryId");

        builder.HasOne(x => x.PayrollDepartmentEntry)
            .WithMany(d => d.ApprovalActions)
            .HasForeignKey(x => x.PayrollDepartmentEntryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
