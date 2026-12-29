using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TaxSummary.Application.DTOs.Office;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class OfficeServiceTests
{
    private static TaxSummaryDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"OfficeServiceTests_{Guid.NewGuid()}")
            .Options;
        return new TaxSummaryDbContext(options);
    }

    [Fact]
    public async Task GetAllOfficesAsync_ReturnsCountsAndCanonicalMetadata()
    {
        await using var ctx = CreateContext();
        var mainOffice = Office.Create("160100", "اداره امور مالیاتی ۱ اهواز");
        var auditGroup = Office.Create("160110", "گروه ۱ رسیدگی");
        var user = User.Create("u1", "hash", "Admin");
        ctx.Offices.AddRange(mainOffice, auditGroup);
        ctx.Users.Add(user);
        ctx.UserOffices.Add(UserOffice.Create(user.Id, mainOffice.Id));
        await ctx.SaveChangesAsync();

        var service = new OfficeService(ctx);
        var result = (await service.GetAllOfficesAsync()).ToList();

        var o1 = result.Single(o => o.Code == "160100");
        o1.UserCount.Should().Be(1);
        o1.CanonicalKey.Should().Be("code:160100");
        o1.IsAuditGroup.Should().BeFalse();

        var g1 = result.Single(o => o.Code == "160110");
        g1.UserCount.Should().Be(0);
        g1.CanonicalKey.Should().BeNull();
        g1.IsAuditGroup.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteOfficeAsync_DeletesUnused_AndBlocksReferenced()
    {
        await using var ctx = CreateContext();
        var unused = Office.Create("9999", "اداره آزمایشی");
        var used = Office.Create("160200", "اداره ۲ اهواز");
        var user = User.Create("u2", "hash", "Admin");
        ctx.Offices.AddRange(unused, used);
        ctx.Users.Add(user);
        ctx.UserOffices.Add(UserOffice.Create(user.Id, used.Id));
        await ctx.SaveChangesAsync();

        var service = new OfficeService(ctx);

        (await service.DeleteOfficeAsync(unused.Id)).Should().BeTrue();
        (await ctx.Offices.AnyAsync(o => o.Id == unused.Id)).Should().BeFalse();

        var act = () => service.DeleteOfficeAsync(used.Id);
        await act.Should().ThrowAsync<InvalidOperationException>();
        (await ctx.Offices.AnyAsync(o => o.Id == used.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task MergeOfficesAsync_MovesAndDeduplicatesUserOffices_AndDeletesSource()
    {
        await using var ctx = CreateContext();
        var target = Office.Create("160100", "اداره ۱ اهواز");
        var source = Office.Create("1601", "اداره 1601");
        var sharedUser = User.Create("shared", "hash", "Admin");
        var sourceOnlyUser = User.Create("onlysrc", "hash", "Admin");

        ctx.Offices.AddRange(target, source);
        ctx.Users.AddRange(sharedUser, sourceOnlyUser);
        ctx.UserOffices.AddRange(
            UserOffice.Create(sharedUser.Id, target.Id),
            UserOffice.Create(sharedUser.Id, source.Id),
            UserOffice.Create(sourceOnlyUser.Id, source.Id));
        await ctx.SaveChangesAsync();

        var service = new OfficeService(ctx);
        var result = await service.MergeOfficesAsync(new MergeOfficesRequestDto
        {
            TargetOfficeId = target.Id,
            SourceOfficeIds = new List<Guid> { source.Id }
        });

        result.MergedCount.Should().Be(1);
        result.UserOfficesMoved.Should().Be(1);
        (await ctx.Offices.AnyAsync(o => o.Id == source.Id)).Should().BeFalse();
        (await ctx.UserOffices.CountAsync(uo => uo.OfficeId == target.Id)).Should().Be(2);
    }
}
