using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Infrastructure.Data.Configurations;

public class PayrollValidationRulesConfiguration : IEntityTypeConfiguration<PayrollValidationRules>
{
    public void Configure(EntityTypeBuilder<PayrollValidationRules> builder)
    {
        builder.ToTable("PayrollValidationRules");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MaxOvertimeHoursStandard).IsRequired();
        builder.Property(x => x.MaxOvertimeHoursLabor).IsRequired();
        builder.Property(x => x.EnableMinOvertimeThreshold).IsRequired();
        builder.Property(x => x.MinOvertimeHoursThreshold).IsRequired();
        builder.Property(x => x.RequireIntegerOvertime).IsRequired();

        builder.Property(x => x.MaxWelfarePercentage).IsRequired();
        builder.Property(x => x.EnableMinWelfareThreshold).IsRequired();
        builder.Property(x => x.MinWelfarePercentageThreshold).IsRequired();

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}
