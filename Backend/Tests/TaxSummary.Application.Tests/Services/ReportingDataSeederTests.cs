using System.Text.Json;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaxSummary.Domain.Entities;
using TaxSummary.Infrastructure.Data;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class ReportingDataSeederTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TaxSummaryDbContext _context;

    public ReportingDataSeederTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new TaxSummaryDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task SeedReportingAsync_SeedsAll10StandardReports()
    {
        // Act
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert
        var reports = await _context.ReportDefinitions.ToListAsync();
        reports.Should().HaveCount(11);

        reports.Should().OnlyContain(r => r.IsSystemReport);
        reports.Should().OnlyContain(r => r.IsActive);

        var expectedCodes = new[]
        {
            "REP_PAYROLL_BUDGET_UTIL",
            "REP_PAYROLL_LABOR_CAP",
            "REP_PAYROLL_MONTHLY_DEPT",
            "REP_REFUND_SOURCE_SUMMARY",
            "REP_REFUND_INTEREST_LIABILITY",
            "REP_REFUND_WORKFLOW_BOTTLENECK",
            "REP_EMPLOYEE_PERF_SUMMARY",
            "REP_EMPLOYEE_ATTENDANCE_LEAVE",
            "REP_EXECUTIVE_CROSS_DEPT_KPI",
            "REP_AUDIT_SECURITY_LOGS",
            "REP_SANIM_AUDIT_ASSESSMENT"
        };

        reports.Select(r => r.Code).Should().BeEquivalentTo(expectedCodes);
    }

    [Fact]
    public async Task SeedReportingAsync_IsIdempotent()
    {
        // Act - Call twice
        await ReportingDataSeeder.SeedReportingAsync(_context);
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert - Still exactly 11 reports
        var count = await _context.ReportDefinitions.CountAsync();
        count.Should().Be(11);
    }

    [Fact]
    public async Task SeedReportingAsync_HasValidConfigurationJsonForEveryReport()
    {
        // Act
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert
        var reports = await _context.ReportDefinitions.ToListAsync();
        foreach (var report in reports)
        {
            report.ConfigurationJson.Should().NotBeNullOrWhiteSpace();
            var doc = JsonDocument.Parse(report.ConfigurationJson);
            doc.RootElement.TryGetProperty("columns", out var cols).Should().BeTrue();
            cols.GetArrayLength().Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public async Task InitializeAsync_AutomaticallyMigratesMissingExecutiveColumnsOnExistingDatabase()
    {
        var tempDbPath = Path.Combine(Path.GetTempPath(), $"tax_mig_{Guid.NewGuid():N}.db");
        try
        {
            var sourceDb = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../TaxSummary.Api/taxsummary.db"));
            if (!File.Exists(sourceDb)) return;

            File.Copy(sourceDb, tempDbPath, true);

            // Drop executive columns and migration record to simulate the un-migrated remote server database
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDbPath}"))
            {
                await conn.OpenAsync();
                var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    ALTER TABLE Employees DROP COLUMN AppointmentDate;
                    ALTER TABLE Employees DROP COLUMN EmploymentDate;
                    ALTER TABLE Employees DROP COLUMN ServiceMonths;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN Collections1404_Amount;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN Collections1405_Amount;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN TotalObjections_Quantity;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN IssuedRulings_Quantity;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN IssuedRulings_Percentage;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN FinalizedObjections_Quantity;
                    ALTER TABLE PerformanceCapabilities DROP COLUMN FinalizedRulings_Percentage;
                    DELETE FROM __EFMigrationsHistory WHERE MigrationId = '20261102050338_AddExecutiveServiceDatesAndPerformanceMetrics';";
                await cmd.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
                .UseSqlite($"Data Source={tempDbPath}")
                .Options;

            using (var context = new TaxSummaryDbContext(options))
            {
                // Calling InitializeAsync should NOT crash and should auto-add the missing columns
                await DbInitializer.InitializeAsync(context);
            }

            // Verify columns now exist
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDbPath}"))
            {
                await conn.OpenAsync();
                var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA table_info(Employees);";
                var cols = new List<string>();
                using (var r = await cmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync()) cols.Add(r.GetString(1));
                }
                cols.Should().Contain("AppointmentDate");
                cols.Should().Contain("EmploymentDate");
                cols.Should().Contain("ServiceMonths");
            }
        }
        finally
        {
            if (File.Exists(tempDbPath))
            {
                try { File.Delete(tempDbPath); } catch { }
            }
        }
    }

    [Fact]
    public async Task SeedReportingAsync_PreservesExistingViewSettings_OnReseed()
    {
        // Arrange: Seed initial reports, then inject viewSettings on a system report
        await ReportingDataSeeder.SeedReportingAsync(_context);
        var report = await _context.ReportDefinitions.FirstAsync(r => r.Code == "REP_PAYROLL_BUDGET_UTIL");
        var updatedJson = System.Text.Json.Nodes.JsonNode.Parse(report.ConfigurationJson)!.AsObject();
        updatedJson["viewSettings"] = System.Text.Json.Nodes.JsonNode.Parse(
            "{\"showPivotTab\":false,\"showPerformanceTab\":true,\"actorMode\":\"office\",\"visualSettings\":{\"colorTheme\":\"purple\",\"cardStyle\":\"top-banner\",\"hoverEffect\":\"shimmer\"}}");
        report.Update(report.Title, report.Description, updatedJson.ToJsonString(), report.RequiredRole);
        await _context.SaveChangesAsync();

        // Act: Re-run seeder (simulating app restart)
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert: viewSettings is preserved
        var reloaded = await _context.ReportDefinitions.AsNoTracking().FirstAsync(r => r.Code == "REP_PAYROLL_BUDGET_UTIL");
        using var doc = JsonDocument.Parse(reloaded.ConfigurationJson);
        doc.RootElement.TryGetProperty("viewSettings", out var vs).Should().BeTrue();
        vs.GetProperty("showPivotTab").GetBoolean().Should().BeFalse();
        vs.GetProperty("showPerformanceTab").GetBoolean().Should().BeTrue();
        vs.GetProperty("actorMode").GetString().Should().Be("office");
        vs.TryGetProperty("visualSettings", out var vis).Should().BeTrue();
        vis.GetProperty("colorTheme").GetString().Should().Be("purple");
        vis.GetProperty("cardStyle").GetString().Should().Be("top-banner");
        vis.GetProperty("hoverEffect").GetString().Should().Be("shimmer");
    }

    [Fact]
    public async Task ReportingRepository_GetAvailableReportsAsync_OrdersPinnedFirst_ThenMostRecentlyUpdated()
    {
        // Arrange
        var rOld = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_OLD", "گزارش قدیمی", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        await Task.Delay(15);

        var rMid = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_MID", "گزارش میانی", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        await Task.Delay(15);

        var rNew = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_NEW", "گزارش جدید", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        await Task.Delay(15);

        // Update rOld so its UpdatedAt is newer than rNew's CreatedAt
        rOld.Update("گزارش قدیمی بروزشده", "شرح", "{}", null);
        await Task.Delay(15);

        // Pin rMid so it appears at the very top despite being older than rOld.UpdatedAt and rNew.CreatedAt
        rMid.SetPinned(true, byAdmin: true);

        await _context.ReportDefinitions.AddRangeAsync(rOld, rMid, rNew);
        await _context.SaveChangesAsync();

        var repo = new TaxSummary.Infrastructure.Repositories.ReportingRepository(_context);

        // Act
        var ordered = await repo.GetAvailableReportsAsync("Admin");

        // Assert: Pinned first (REP_MID), then most recently updated (REP_OLD), then newest created (REP_NEW)
        ordered.Select(r => r.Code).Should().ContainInOrder("REP_MID", "REP_OLD", "REP_NEW");
    }

    [Fact]
    public async Task SeedReportingAsync_OnReseed_PreservesPinStatusAndDoesNotBumpUpdatedAt()
    {
        // Arrange
        await ReportingDataSeeder.SeedReportingAsync(_context);
        var report = await _context.ReportDefinitions.FirstAsync(r => r.Code == "REP_PAYROLL_BUDGET_UTIL");
        report.SetPinned(true, byAdmin: true);
        await _context.SaveChangesAsync();

        // Act: Simulate app restart re-seed
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert
        var reloaded = await _context.ReportDefinitions.AsNoTracking().FirstAsync(r => r.Code == "REP_PAYROLL_BUDGET_UTIL");
        reloaded.IsPinned.Should().BeTrue();
        reloaded.PinnedAt.Should().NotBeNull();
        reloaded.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public async Task ReportingRepository_GetAvailableReportsAsync_OrdersCustomDisplayOrderAheadOfChronological_WhileKeepingNewReportsOnTop()
    {
        // Arrange
        var r1 = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_CUSTOM_1", "گزارش اول", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        await Task.Delay(15);

        var r2 = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_CUSTOM_2", "گزارش دوم", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        await Task.Delay(15);

        // Admin manually puts older r1 before newer r2 via DisplayOrder
        r1.SetDisplayOrder(1, byAdmin: true);
        r2.SetDisplayOrder(2, byAdmin: true);
        // Updating r2 does NOT override Admin's DisplayOrder
        r2.Update("گزارش دوم بروزشده", "شرح", "{}", null);

        // A brand-new report created later has DisplayOrder == null
        var rBrandNew = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_BRAND_NEW", "گزارش جدید", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");

        // A pinned report always stays at the very top regardless of unpinned DisplayOrder
        var rPinned = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_PINNED", "گزارش سنجاق‌شده", "شرح",
            TaxSummary.Domain.Enums.ReportDomainSource.CustomUploadedDataset,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular, "{}");
        rPinned.SetPinned(true, byAdmin: true);

        await _context.ReportDefinitions.AddRangeAsync(r1, r2, rBrandNew, rPinned);
        await _context.SaveChangesAsync();

        var repo = new TaxSummary.Infrastructure.Repositories.ReportingRepository(_context);

        // Act
        var ordered = await repo.GetAvailableReportsAsync("Admin");

        // Assert: Pinned -> Brand new unordered (DisplayOrder == null) -> Admin custom order (1 before 2)
        ordered.Select(r => r.Code).Should().ContainInOrder("REP_PINNED", "REP_BRAND_NEW", "REP_CUSTOM_1", "REP_CUSTOM_2");
    }

    [Fact]
    public async Task SeedReportingAsync_MigratesLegacyDefaultCategoryTitles_WhilePreservingAdminCustomizations()
    {
        // Arrange: Simulate an existing database with legacy untouched titles for Cat 6 and a custom title for Cat 5
        var legacyCat6 = TaxSummary.Domain.Entities.Reporting.ReportDomainCategory.Create(
            6, "CUSTOM_DATASET", "داده‌های بارگذاری شده از اکسل", "توضیح قدیمی", true, 1, true);
        var customizedCat5 = TaxSummary.Domain.Entities.Reporting.ReportDomainCategory.Create(
            5, "TAX_AUDIT", "عنوان سفارشی مدیر برای سنیم", "توضیح سفارشی", true, 2, true);

        await _context.ReportCategories.AddRangeAsync(legacyCat6, customizedCat5);
        await _context.SaveChangesAsync();

        // Act
        await ReportingDataSeeder.SeedReportingAsync(_context);

        // Assert
        var reloadedCat6 = await _context.ReportCategories.AsNoTracking().FirstAsync(c => c.Id == 6);
        var reloadedCat5 = await _context.ReportCategories.AsNoTracking().FirstAsync(c => c.Id == 5);
        reloadedCat6.Title.Should().Be("گزارش‌های سفارشی و پویا");
        reloadedCat5.Title.Should().Be("عنوان سفارشی مدیر برای سنیم");
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
