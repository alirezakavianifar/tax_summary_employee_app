using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs;
using TaxSummary.Domain.Common;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class PayrollWorkflowSettingsServiceTests
{
    private static TaxSummaryDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase(databaseName: $"PayrollWorkflowTests_{Guid.NewGuid()}")
            .Options;
        return new TaxSummaryDbContext(options);
    }

    [Fact]
    public async Task GetAllStepsAsync_EmptyDb_SeedsBottomUpDefaults()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollWorkflowSettingsService(ctx);

        var steps = await service.GetAllStepsAsync();

        Assert.Equal(6, steps.Count);
        Assert.Equal(
            new[] { "Expert", "GroupHead", "OfficeHead", "Manager", "DirectorGeneral", "Treasury" },
            steps.Select(s => s.StepKey).ToArray());
        Assert.True(steps.First(s => s.StepKey == "OfficeHead").IsEnabled);
        Assert.True(steps.First(s => s.StepKey == "Manager").IsEnabled);
        Assert.True(steps.First(s => s.StepKey == "DirectorGeneral").IsEnabled);
        Assert.False(steps.First(s => s.StepKey == "Expert").IsEnabled);
        Assert.False(steps.First(s => s.StepKey == "GroupHead").IsEnabled);
        Assert.False(steps.First(s => s.StepKey == "Treasury").IsEnabled);
    }

    [Fact]
    public async Task GetNextEnabledStep_SkipManager_RoutesDirectlyToDirectorGeneral()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollWorkflowSettingsService(ctx);
        var initial = await service.GetAllStepsAsync();

        await service.UpdateStepsAsync(new UpdatePayrollWorkflowStepsRequest
        {
            Steps = initial.Select(s => new UpdatePayrollWorkflowStepDto
            {
                StepKey = s.StepKey,
                Title = s.Title,
                Description = s.Description,
                StepOrder = s.StepOrder,
                IsEnabled = s.StepKey == "Manager" ? false : s.IsEnabled,
                AllowedRoles = s.AllowedRoles
            }).ToList()
        }, Guid.NewGuid());

        var entities = await service.GetStepEntitiesAsync();
        var officeHead = entities.First(s => s.StepKey == "OfficeHead");

        var next = service.GetNextEnabledStep(entities, officeHead.StepOrder);
        var skipped = service.GetSkippedStepsBetween(entities, officeHead.StepOrder, next?.StepOrder);

        Assert.NotNull(next);
        Assert.Equal("DirectorGeneral", next!.StepKey);
        Assert.Single(skipped);
        Assert.Equal("Manager", skipped[0].StepKey);
    }

    [Fact]
    public async Task GetNextEnabledStep_SkipManagerAndDG_RoutesToTreasury()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollWorkflowSettingsService(ctx);
        var initial = await service.GetAllStepsAsync();

        await service.UpdateStepsAsync(new UpdatePayrollWorkflowStepsRequest
        {
            Steps = initial.Select(s => new UpdatePayrollWorkflowStepDto
            {
                StepKey = s.StepKey,
                Title = s.Title,
                Description = s.Description,
                StepOrder = s.StepOrder,
                IsEnabled = s.StepKey is "OfficeHead" or "Treasury",
                AllowedRoles = s.AllowedRoles
            }).ToList()
        }, Guid.NewGuid());

        var entities = await service.GetStepEntitiesAsync();
        var next = service.GetNextEnabledStep(entities, 30);
        var skipped = service.GetSkippedStepsBetween(entities, 30, next?.StepOrder);

        Assert.NotNull(next);
        Assert.Equal("Treasury", next!.StepKey);
        Assert.Equal(new[] { "Manager", "DirectorGeneral" }, skipped.Select(s => s.StepKey).ToArray());
    }

    [Fact]
    public async Task UpdateStepsAsync_AllDisabled_ThrowsInvalidOperationException()
    {
        await using var ctx = CreateInMemoryContext();
        var service = new PayrollWorkflowSettingsService(ctx);
        var initial = await service.GetAllStepsAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateStepsAsync(new UpdatePayrollWorkflowStepsRequest
            {
                Steps = initial.Select(s => new UpdatePayrollWorkflowStepDto
                {
                    StepKey = s.StepKey,
                    Title = s.Title,
                    Description = s.Description,
                    StepOrder = s.StepOrder,
                    IsEnabled = false,
                    AllowedRoles = s.AllowedRoles
                }).ToList()
            }, Guid.NewGuid()));
    }

    [Fact]
    public void IsRoleAllowed_EnforcesAllowedRolesAndAlwaysAllowsAdmin()
    {
        var managerStep = DefaultPayrollWorkflowSteps.GetDefaults().First(s => s.StepKey == "Manager");

        Assert.True(managerStep.IsRoleAllowed("Manager"));
        Assert.True(managerStep.IsRoleAllowed("Admin"));
        Assert.False(managerStep.IsRoleAllowed("OfficeHead"));
        Assert.False(managerStep.IsRoleAllowed("Expert"));
    }
}
