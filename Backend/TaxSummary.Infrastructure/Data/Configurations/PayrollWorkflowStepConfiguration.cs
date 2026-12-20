using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Infrastructure.Data.Configurations;

public class PayrollWorkflowStepConfiguration : IEntityTypeConfiguration<PayrollWorkflowStep>
{
    public void Configure(EntityTypeBuilder<PayrollWorkflowStep> builder)
    {
        builder.ToTable("PayrollWorkflowSteps");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.StepKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.Property(x => x.StepOrder)
            .IsRequired();

        builder.Property(x => x.IsEnabled)
            .IsRequired();

        builder.Property(x => x.IsMandatory)
            .IsRequired();

        builder.Property(x => x.AllowedRoles)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.HasIndex(x => x.StepKey)
            .IsUnique()
            .HasDatabaseName("IX_PayrollWorkflowSteps_StepKey");

        builder.HasIndex(x => x.StepOrder)
            .HasDatabaseName("IX_PayrollWorkflowSteps_StepOrder");
    }
}
