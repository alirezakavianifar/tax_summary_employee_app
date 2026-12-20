using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class PayrollValidationRulesServiceTests
{
    private static TaxSummaryDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase(databaseName: $"PayrollRulesCfgTests_{Guid.NewGuid()}")
            .Options;
        return new TaxSummaryDbContext(options);
    }

    [Fact]
    public async Task GetRulesAsync_SeedsDefaultsWithMinThresholdsDisabled()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollValidationRulesService(ctx);

        var rules = await service.GetRulesAsync();

        Assert.Equal(175, rules.MaxOvertimeHoursStandard);
        Assert.Equal(120, rules.MaxOvertimeHoursLabor);
        Assert.Equal(100, rules.MaxWelfarePercentage);
        Assert.False(rules.EnableMinOvertimeThreshold);
        Assert.False(rules.EnableMinWelfareThreshold);
        Assert.False(rules.RequireIntegerOvertime);
    }

    [Fact]
    public async Task UpdateRules_EnableMinOvertimeThreshold_BlocksValuesBelowThreshold()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollValidationRulesService(ctx);

        await service.UpdateRulesAsync(new UpdatePayrollValidationRulesRequest
        {
            MaxOvertimeHoursStandard = 175,
            MaxOvertimeHoursLabor = 120,
            EnableMinOvertimeThreshold = true,
            MinOvertimeHoursThreshold = 25,
            RequireIntegerOvertime = false,
            MaxWelfarePercentage = 100,
            EnableMinWelfareThreshold = false,
            MinWelfarePercentageThreshold = 30
        }, Guid.NewGuid());

        var rules = await service.GetRulesEntityAsync();
        var item = PayrollEmployeeItem.Create(Guid.NewGuid(), "2001", "تست", baseOvertimeAmount: 1000000);

        Assert.Throws<ArgumentException>(() => item.UpdateAdjustments(15, 50, null, false, true, null, rules));

        item.UpdateAdjustments(0, 50, null, false, true, null, rules);
        Assert.Equal(0, item.AdjustedOvertimeRate);

        item.UpdateAdjustments(25, 50, null, false, true, null, rules);
        Assert.Equal(25, item.AdjustedOvertimeRate);
    }

    [Fact]
    public async Task UpdateRules_EnableMinWelfareThreshold_BlocksValuesBelowThreshold()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollValidationRulesService(ctx);

        await service.UpdateRulesAsync(new UpdatePayrollValidationRulesRequest
        {
            MaxOvertimeHoursStandard = 175,
            MaxOvertimeHoursLabor = 120,
            EnableMinOvertimeThreshold = false,
            MinOvertimeHoursThreshold = 30,
            RequireIntegerOvertime = true,
            MaxWelfarePercentage = 90,
            EnableMinWelfareThreshold = true,
            MinWelfarePercentageThreshold = 30
        }, Guid.NewGuid());

        var rules = await service.GetRulesEntityAsync();
        var item = PayrollEmployeeItem.Create(Guid.NewGuid(), "2002", "تست", baseWelfareAmount: 50000000);

        Assert.Throws<ArgumentException>(() => item.UpdateAdjustments(50, 20, null, false, true, null, rules));
        Assert.Throws<ArgumentException>(() => item.UpdateAdjustments(50, 95, null, false, true, null, rules));
        Assert.Throws<ArgumentException>(() => item.UpdateAdjustments(50.5, 40, null, false, true, null, rules));

        item.UpdateAdjustments(50, 30, null, false, true, null, rules);
        Assert.Equal(30, item.AdjustedWelfareRate);
    }

    [Fact]
    public async Task UpdateRules_InvalidMinGreaterThanMax_Throws()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollValidationRulesService(ctx);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateRulesAsync(
            new UpdatePayrollValidationRulesRequest
            {
                MaxOvertimeHoursStandard = 175,
                MaxOvertimeHoursLabor = 100,
                EnableMinOvertimeThreshold = true,
                MinOvertimeHoursThreshold = 150,
                MaxWelfarePercentage = 100,
                EnableMinWelfareThreshold = false,
                MinWelfarePercentageThreshold = 30
            }, Guid.NewGuid()));
    }
}
