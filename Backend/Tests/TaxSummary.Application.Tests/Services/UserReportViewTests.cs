using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaxSummary.Api.Controllers.Reporting;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities.Reporting;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class UserReportViewTests
{
    private static (StandardReportsController Controller, TaxSummaryDbContext Db) CreateController(
        Guid userId,
        List<ReportDefinitionDto> catalog)
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase($"UserReportView_{Guid.NewGuid()}")
            .Options;
        var db = new TaxSummaryDbContext(options);

        var reportingService = new Mock<IExecutiveReportingService>();
        reportingService
            .Setup(s => s.GetCatalogAsync(It.IsAny<string?>(), It.IsAny<ReportDomainSource?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(catalog));

        var controller = new StandardReportsController(
            reportingService.Object,
            new Mock<IReportingRepository>().Object,
            NullLogger<StandardReportsController>.Instance,
            db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(ClaimTypes.Role, "Admin")
                    }, "TestAuth"))
                }
            }
        };

        return (controller, db);
    }

    [Fact]
    public async Task GetCatalog_ClassifiesNewUpdatedAndSeen_IndependentlyPerUser()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var oldTime = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var midTime = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var newTime = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);

        List<ReportDefinitionDto> BuildCatalog() => new()
        {
            new() { Code = "REP_NEW", Title = "New", CreatedAt = oldTime },
            new() { Code = "REP_UPDATED", Title = "Updated", CreatedAt = oldTime, UpdatedAt = newTime },
            new() { Code = "REP_SEEN", Title = "Seen", CreatedAt = oldTime, UpdatedAt = oldTime }
        };

        var (ctrlA, db) = CreateController(userA, BuildCatalog());
        db.UserReportViews.Add(UserReportView.Create(userA, "REP_UPDATED", midTime));
        db.UserReportViews.Add(UserReportView.Create(userA, "REP_SEEN", newTime));
        await db.SaveChangesAsync();

        var resA = await ctrlA.GetCatalog(null, false, CancellationToken.None);
        var itemsA = resA.Result.Should().BeOfType<OkObjectResult>().Subject
            .Value.Should().BeOfType<List<ReportDefinitionDto>>().Subject;

        itemsA.Single(x => x.Code == "REP_NEW").UnseenStatus.Should().Be("new");
        itemsA.Single(x => x.Code == "REP_UPDATED").UnseenStatus.Should().Be("updated");
        itemsA.Single(x => x.Code == "REP_SEEN").IsUnseen.Should().BeFalse();

        // Mark REP_NEW viewed for userA -> becomes seen for userA, still new for userB
        await ctrlA.MarkReportViewed("REP_NEW", CancellationToken.None);
        var viewA = await db.UserReportViews.SingleAsync(v => v.UserId == userA && v.ReportCode == "REP_NEW");
        viewA.Should().NotBeNull();

        (await db.UserReportViews.AnyAsync(v => v.UserId == userB && v.ReportCode == "REP_NEW")).Should().BeFalse();
    }
}
