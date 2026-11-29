using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Claims;
using AutoMapper;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using TaxSummary.Api.Controllers.Reporting;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Mapping;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Application.Validators.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Repositories;
using TaxSummary.Infrastructure.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class SqlServerReportServiceTests
{
    private static TaxSummaryDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new TaxSummaryDbContext(options);
    }

    private static SqlConnectionCredentialProtector CreateProtector()
    {
        var provider = new EphemeralDataProtectionProvider();
        return new SqlConnectionCredentialProtector(provider);
    }

    [Fact]
    public void CredentialProtector_ProtectAndUnprotect_RoundTripsPassword()
    {
        var protector = CreateProtector();
        var secret = "P@ssw0rd!_1405";

        var cipher = protector.Protect(secret);
        cipher.Should().NotBeNullOrWhiteSpace();
        cipher.Should().NotBe(secret);

        var plain = protector.Unprotect(cipher);
        plain.Should().Be(secret);
        protector.Protect(null).Should().BeNull();
        protector.Unprotect("").Should().BeNull();
    }

    [Fact]
    public void Validators_RejectInvalidConnectionAndReportInputs()
    {
        var connValidator = new SaveSqlConnectionRequestValidator();
        var invalidConn = new SaveSqlConnectionRequestDto
        {
            Name = "",
            ServerAddress = "10.0.0.1",
            Port = 70000,
            DatabaseName = "Db",
            AuthType = "SqlAuth",
            Username = "",
            ConnectionTimeoutSeconds = 2
        };

        var connResult = connValidator.Validate(invalidConn);
        connResult.IsValid.Should().BeFalse();
        connResult.Errors.Should().Contain(e => e.PropertyName == "Name");
        connResult.Errors.Should().Contain(e => e.PropertyName == "Port");
        connResult.Errors.Should().Contain(e => e.PropertyName == "Username");
        connResult.Errors.Should().Contain(e => e.PropertyName == "ConnectionTimeoutSeconds");

        var repValidator = new CreateSqlServerReportRequestValidator();
        var invalidRep = new CreateSqlServerReportRequestDto
        {
            ConnectionId = Guid.Empty,
            SchemaName = "dbo",
            ObjectName = "Users",
            ReportCode = "bad code!",
            Title = "Test",
            DomainSource = 0,
            Columns = new List<CustomDatasetColumnDto>()
        };

        var repResult = repValidator.Validate(invalidRep);
        repResult.IsValid.Should().BeFalse();
        repResult.Errors.Should().Contain(e => e.PropertyName == "ConnectionId");
        repResult.Errors.Should().Contain(e => e.PropertyName == "ReportCode");
        repResult.Errors.Should().Contain(e => e.PropertyName == "DomainSource");
        repResult.Errors.Should().Contain(e => e.PropertyName == "Columns");
    }

    [Fact]
    public void SqlServerHelpers_QuoteIdentifierAndBuildConnectionString_AreSafe()
    {
        SqlServerReportService.QuoteIdentifier("dbo").Should().Be("[dbo]");
        SqlServerReportService.QuoteIdentifier("bad]name").Should().Be("[bad]]name]");

        var connStr = SqlServerReportService.BuildConnectionString(
            "10.52.0.10",
            1433,
            "TaxDb",
            "SqlAuth",
            "reader",
            "secret",
            encryptConnection: true,
            trustServerCertificate: true,
            timeoutSeconds: 20);

        connStr.Should().Contain("10.52.0.10,1433");
        connStr.Should().Contain("TaxDb");
        connStr.Should().Contain("ReadOnly");
        connStr.Should().Contain("Trust Server Certificate=True");
    }

    [Fact]
    public async Task CreateUpdateDeleteConnection_PersistsEncryptedPassword_AndGuardsDependentReports()
    {
        await using var db = CreateInMemoryDb();
        var repo = new ReportingRepository(db);
        var protector = CreateProtector();
        var logger = new Mock<ILogger<SqlServerReportService>>();
        var service = new SqlServerReportService(db, repo, protector, logger.Object);

        // 1. Create
        var createRes = await service.CreateConnectionAsync(new SaveSqlConnectionRequestDto
        {
            Name = "سرور سنیم",
            ServerAddress = "10.52.0.20",
            Port = 1433,
            DatabaseName = "SanimDb",
            AuthType = "SqlAuth",
            Username = "report_ro",
            Password = "MySecretPassword",
            EncryptConnection = true,
            TrustServerCertificate = true,
            ConnectionTimeoutSeconds = 15
        }, Guid.NewGuid());

        createRes.IsSuccess.Should().BeTrue();
        createRes.Value.HasPassword.Should().BeTrue();
        var connId = createRes.Value.Id;

        // 2. Duplicate name fails
        var dupRes = await service.CreateConnectionAsync(new SaveSqlConnectionRequestDto
        {
            Name = "سرور سنیم",
            ServerAddress = "10.52.0.21",
            DatabaseName = "OtherDb",
            AuthType = "WindowsAuth",
            ConnectionTimeoutSeconds = 15
        }, null);
        dupRes.IsFailure.Should().BeTrue();

        // 3. Update without password preserves existing encrypted password
        var updateRes = await service.UpdateConnectionAsync(connId, new SaveSqlConnectionRequestDto
        {
            Name = "سرور سنیم اصلی",
            ServerAddress = "10.52.0.20",
            Port = 1433,
            DatabaseName = "SanimDb",
            AuthType = "SqlAuth",
            Username = "report_ro",
            Password = "",
            EncryptConnection = true,
            TrustServerCertificate = true,
            ConnectionTimeoutSeconds = 25
        });
        updateRes.IsSuccess.Should().BeTrue();
        updateRes.Value.HasPassword.Should().BeTrue();
        var storedEntity = await db.ExternalSqlConnections.FirstAsync(c => c.Id == connId);
        protector.Unprotect(storedEntity.EncryptedPassword).Should().Be("MySecretPassword");

        // 4. Add dependent ReportDefinition -> DeleteConnection should be blocked
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            SqlSource = new SqlServerReportSourceConfigDto
            {
                ConnectionId = connId,
                ConnectionName = "سرور سنیم اصلی",
                SchemaName = "dbo",
                ObjectName = "AuditCases",
                ObjectType = "TABLE"
            },
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "Id", PersianLabel = "شناسه", DataType = "id" }
            }
        };
        var report = ReportDefinition.Create(
            "REP_SQL_AUDIT",
            "گزارش پرونده‌ها",
            "توضیح",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(cfg));
        await db.ReportDefinitions.AddAsync(report);
        await db.SaveChangesAsync();

        var blockedDel = await service.DeleteConnectionAsync(connId);
        blockedDel.IsFailure.Should().BeTrue();
        blockedDel.Error.Should().Contain("REP_SQL_AUDIT");

        // 5. Remove dependent report -> DeleteConnection succeeds
        db.ReportDefinitions.Remove(report);
        await db.SaveChangesAsync();
        var okDel = await service.DeleteConnectionAsync(connId);
        okDel.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ExecutiveReportingService_DispatchesSqlServerReport_AndDeletesNonDestructively()
    {
        await using var db = CreateInMemoryDb();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<ReportingMappingProfile>()).CreateMapper();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var analyticsMock = new Mock<IExecutiveAnalyticsRepository>();
        var reportingRepoMock = new Mock<IReportingRepository>();
        var exportMock = new Mock<IReportExportService>();
        var customDatasetMock = new Mock<ICustomDatasetService>();
        var sqlServerMock = new Mock<ISqlServerReportService>();

        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            SqlSource = new SqlServerReportSourceConfigDto
            {
                ConnectionId = Guid.NewGuid(),
                ConnectionName = "TestSql",
                SchemaName = "dbo",
                ObjectName = "TaxRecords",
                ObjectType = "TABLE"
            },
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "Amount", PersianLabel = "مبلغ", DataType = "currency", HasAggregateSum = true }
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_TAX",
            "گزارش زنده SQL",
            "توضیح",
            ReportDomainSource.TaxAudit, // non-6 category!
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(cfg));

        reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_SQL_TAX", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);
        reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("Admin", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReportDefinition> { report });

        var expectedRows = new List<Dictionary<string, object?>>
        {
            new() { ["c_01"] = 500000m }
        };
        var expectedSummary = new Dictionary<string, object?> { ["c_01"] = 500000m };

        sqlServerMock
            .Setup(s => s.QuerySqlServerReportAsync("REP_SQL_TAX", It.IsAny<ReportFilterParametersDto>(), It.IsAny<List<Guid>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success((expectedRows, expectedSummary, 1)));

        var service = new ExecutiveReportingService(
            db,
            analyticsMock.Object,
            reportingRepoMock.Object,
            exportMock.Object,
            cache,
            mapper,
            customDatasetMock.Object,
            sqlServerMock.Object);

        // Catalog sets SourceKind = "SqlServer"
        var catalog = await service.GetCatalogAsync("Admin");
        catalog.IsSuccess.Should().BeTrue();
        catalog.Value[0].SourceKind.Should().Be("SqlServer");

        // Execution routes to SqlServerReportService even with DomainSource = TaxAudit (5)
        var exec = await service.ExecuteStandardReportAsync("REP_SQL_TAX", new ReportFilterParametersDto(), null, "Admin");
        exec.IsSuccess.Should().BeTrue();
        exec.Value.TotalRowCount.Should().Be(1);
        exec.Value.Rows.Should().HaveCount(1);
        sqlServerMock.Verify(s => s.QuerySqlServerReportAsync("REP_SQL_TAX", It.IsAny<ReportFilterParametersDto>(), It.IsAny<List<Guid>?>(), It.IsAny<CancellationToken>()), Times.Once);

        // Delete removes ReportDefinition without calling CustomDatasetService.DeleteCustomDatasetAsync
        var del = await service.DeleteReportAsync("REP_SQL_TAX", "Admin");
        del.IsSuccess.Should().BeTrue();
        reportingRepoMock.Verify(r => r.DeleteReportDefinitionAsync(report.Id, It.IsAny<CancellationToken>()), Times.Once);
        customDatasetMock.Verify(c => c.DeleteCustomDatasetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ValidateReadOnlySelectQuery_AllowsSafeSelectAndCte_AndBlocksUnsafeStatements()
    {
        SqlServerReportService.ValidateReadOnlySelectQuery("SELECT Id, Name FROM dbo.Employees WHERE Status <> 'DELETE' -- ignore INSERT").IsSuccess.Should().BeTrue();
        SqlServerReportService.ValidateReadOnlySelectQuery("WITH cte AS (SELECT TOP 10 Id FROM dbo.Employees) SELECT * FROM cte;").IsSuccess.Should().BeTrue();

        SqlServerReportService.ValidateReadOnlySelectQuery("DELETE FROM dbo.Employees").IsFailure.Should().BeTrue();
        SqlServerReportService.ValidateReadOnlySelectQuery("SELECT * FROM dbo.Employees; DROP TABLE dbo.Users").IsFailure.Should().BeTrue();
        SqlServerReportService.ValidateReadOnlySelectQuery("SELECT * FROM dbo.Employees; EXEC xp_cmdshell 'dir'").IsFailure.Should().BeTrue();
        SqlServerReportService.ValidateReadOnlySelectQuery("SELECT * FROM dbo.Employees ORDER BY Id").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void TryParseShamsiToGregorian_ConvertsValidShamsiDates_AndRejectsInvalid()
    {
        SqlServerReportService.TryParseShamsiToGregorian("1404/01/01", out var dt1).Should().BeTrue();
        dt1.Year.Should().Be(2025);
        dt1.Month.Should().Be(3);
        dt1.Day.Should().Be(21);

        SqlServerReportService.TryParseShamsiToGregorian("۱۴۰۴/۰۱/۰۱", out var dt2).Should().BeTrue();
        dt2.Should().Be(dt1);

        SqlServerReportService.TryParseShamsiToGregorian("1404/13/40", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExecutiveReportingService_PassesAssignedOfficeIds_ToSqlServerReportQuery()
    {
        await using var db = CreateInMemoryDb();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<ReportingMappingProfile>()).CreateMapper();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var analyticsMock = new Mock<IExecutiveAnalyticsRepository>();
        var reportingRepoMock = new Mock<IReportingRepository>();
        var exportMock = new Mock<IReportExportService>();
        var customDatasetMock = new Mock<ICustomDatasetService>();
        var sqlServerMock = new Mock<ISqlServerReportService>();

        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            SqlSource = new SqlServerReportSourceConfigDto
            {
                ConnectionId = Guid.NewGuid(),
                ConnectionName = "TestSql",
                SchemaName = "dbo",
                ObjectName = "Employees",
                ObjectType = "TABLE",
                OfficeScopeColumnName = "c_01"
            },
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "ServiceUnit", PersianLabel = "واحد", DataType = "string" }
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_OFFICE_SCOPE",
            "گزارش با محدودیت اداره",
            "توضیح",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(cfg));

        reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_SQL_OFFICE_SCOPE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var officeId = Guid.NewGuid();
        var assignedOffices = new List<Guid> { officeId };

        sqlServerMock
            .Setup(s => s.QuerySqlServerReportAsync(
                "REP_SQL_OFFICE_SCOPE",
                It.IsAny<ReportFilterParametersDto>(),
                It.Is<List<Guid>?>(l => l != null && l.Contains(officeId)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success((new List<Dictionary<string, object?>>(), new Dictionary<string, object?>(), 0)));

        var service = new ExecutiveReportingService(
            db,
            analyticsMock.Object,
            reportingRepoMock.Object,
            exportMock.Object,
            cache,
            mapper,
            customDatasetMock.Object,
            sqlServerMock.Object);

        var res = await service.ExecuteStandardReportAsync("REP_SQL_OFFICE_SCOPE", new ReportFilterParametersDto(), assignedOffices, "Manager");
        res.IsSuccess.Should().BeTrue();
        sqlServerMock.Verify(s => s.QuerySqlServerReportAsync(
            "REP_SQL_OFFICE_SCOPE",
            It.IsAny<ReportFilterParametersDto>(),
            It.Is<List<Guid>?>(l => l != null && l.Contains(officeId)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SqlServerReportsController_RejectsCustomSelectForNonAdmin()
    {
        var sqlMock = new Mock<ISqlServerReportService>();
        var connValidator = new SaveSqlConnectionRequestValidator();
        var repValidator = new CreateSqlServerReportRequestValidator();
        var logger = new Mock<ILogger<SqlServerReportsController>>();

        var controller = new SqlServerReportsController(sqlMock.Object, connValidator, repValidator, logger.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(ClaimTypes.Role, "Manager")
                    }, "Test"))
                }
            }
        };

        var res = await controller.InspectObject(new SqlTableInspectionRequestDto
        {
            ConnectionId = Guid.NewGuid(),
            QueryMode = "CustomSelect",
            CustomSqlQuery = "SELECT 1 AS A"
        }, CancellationToken.None);

        var status = res.Result as ObjectResult;
        status.Should().NotBeNull();
        status!.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }
}
