using System.Text.Json;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Mapping;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Domain.ValueObjects.Reporting;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class ExecutiveReportingServiceTests
{
    private readonly IMapper _mapper;
    private readonly IMemoryCache _cache;
    private readonly Mock<IExecutiveAnalyticsRepository> _analyticsRepoMock;
    private readonly Mock<IReportingRepository> _reportingRepoMock;
    private readonly Mock<IReportExportService> _exportServiceMock;
    private readonly Mock<ICustomDatasetService> _customDatasetServiceMock;
    private readonly Mock<ISqlServerReportService> _sqlServerReportServiceMock;
    private readonly TaxSummaryDbContext _dbContext;

    public ExecutiveReportingServiceTests()
    {
        var mapperConfig = new MapperConfiguration(cfg => cfg.AddProfile<ReportingMappingProfile>());
        _mapper = mapperConfig.CreateMapper();

        _cache = new MemoryCache(new MemoryCacheOptions());
        _analyticsRepoMock = new Mock<IExecutiveAnalyticsRepository>();
        _reportingRepoMock = new Mock<IReportingRepository>();
        _exportServiceMock = new Mock<IReportExportService>();
        _customDatasetServiceMock = new Mock<ICustomDatasetService>();
        _sqlServerReportServiceMock = new Mock<ISqlServerReportService>();

        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _dbContext = new TaxSummaryDbContext(options);
    }

    [Fact]
    public async Task GetExecutiveDashboardOverviewAsync_UsesMemoryCache_OnSecondCall()
    {
        // Arrange
        var snapshot = new ExecutiveKpiSnapshot(
            TotalEmployeesActive: 450,
            TotalEvaluationsRecorded: 380,
            TotalEvasionIdentifiedAmount: 5000000000m,
            CurrentMonthApprovedBudget: 1200000000m,
            CurrentMonthActualSpent: 1150000000m,
            TotalOvertimeHoursRecorded: 8200,
            LaborCapViolationsCount: 3,
            ActiveRefundCasesCount: 42,
            TotalRefundClaimedAmount: 8500000000m,
            TotalRefundApprovedAmount: 7800000000m,
            TotalDelayInterestPaid: 150000000m,
            AverageProcessingDays: 18.5
        );

        _analyticsRepoMock
            .Setup(r => r.GetExecutiveKpiSnapshotAsync(null, null, It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);

        _analyticsRepoMock
            .Setup(r => r.GetDepartmentBudgetVariancesAsync(It.IsAny<Guid?>(), It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DepartmentBudgetVariance>());

        _analyticsRepoMock
            .Setup(r => r.GetTaxSourceDistributionsAsync(It.IsAny<int?>(), It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<TaxSourceDistribution>());

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var filter = new DashboardFilterDto { FiscalYear = 1404 };

        // Act: First Call (Cache Miss)
        var result1 = await service.GetExecutiveDashboardOverviewAsync(filter, null);

        // Act: Second Call (Cache Hit)
        var result2 = await service.GetExecutiveDashboardOverviewAsync(filter, null);

        // Assert
        Assert.True(result1.IsSuccess);
        Assert.True(result2.IsSuccess);
        Assert.NotNull(result1.Value);
        Assert.NotNull(result2.Value);
        Assert.Equal(450, result1.Value.KpiMetrics.TotalEmployeesActive);
        Assert.Equal(450, result2.Value.KpiMetrics.TotalEmployeesActive);

        // Analytics repo was called exactly ONCE due to memory cache!
        _analyticsRepoMock.Verify(
            r => r.GetExecutiveKpiSnapshotAsync(null, null, It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()), 
            Times.Once);
    }

    [Fact]
    public async Task GetExecutiveDashboardOverviewAsync_DisallowedOfficeId_ReturnsForbiddenError()
    {
        // Arrange
        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var allowedOfficeId = Guid.NewGuid();
        var forbiddenOfficeId = Guid.NewGuid();

        var filter = new DashboardFilterDto { OfficeId = forbiddenOfficeId };
        var managerAssignedOffices = new List<Guid> { allowedOfficeId };

        // Act
        var result = await service.GetExecutiveDashboardOverviewAsync(filter, managerAssignedOffices);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Contains("مجوز دسترسی", result.Error);
    }

    [Fact]
    public async Task SavedReportsService_SaveAndUpdate_EnforcesOwnership()
    {
        // Arrange
        var reportId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();
        var unauthorizedUserId = Guid.NewGuid();

        var report = ReportDefinition.Create(
            "TEST_REP_01",
            "گزارش آزمایشی",
            "شرح آزمایشی",
            ReportDomainSource.PayrollAndWelfare,
            ReportCategory.Financial,
            ReportType.Tabular,
            "{}");

        var preset = SavedReportPreset.Create(
            reportId,
            ownerUserId,
            "پیش‌تنظیم من",
            "{\"department\":\"امور مالی\"}");

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByIdAsync(reportId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        _reportingRepoMock
            .Setup(r => r.GetPresetByIdAsync(preset.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(preset);

        var service = new SavedReportsService(_reportingRepoMock.Object, _mapper);

        // Act: Save
        var saveRequest = new SaveReportPresetRequestDto
        {
            ReportDefinitionId = reportId,
            PresetName = "فیلتر ذخیره شده ۱",
            FilterCriteriaJson = "{}"
        };
        var saveResult = await service.SavePresetAsync(saveRequest, ownerUserId);
        Assert.True(saveResult.IsSuccess);

        // Act: Unauthorized update attempt
        var updateRequest = new UpdateReportPresetRequestDto
        {
            PresetName = "تلاش ویرایش غیرمجاز",
            FilterCriteriaJson = "{}"
        };
        var updateResult = await service.UpdatePresetAsync(preset.Id, updateRequest, unauthorizedUserId);

        // Assert: Access denied
        Assert.False(updateResult.IsSuccess);
        Assert.Contains("مجوز ویرایش", updateResult.Error);
    }

    [Fact]
    public async Task GetCatalogAsync_ReturnsDefinitionsWithParsedColumns()
    {
        // Arrange
        var reports = new List<ReportDefinition>
        {
            ReportDefinition.Create(
                "REP_SAMPLE_1",
                "گزارش نمونه",
                "توضیحات",
                ReportDomainSource.PayrollAndWelfare,
                ReportCategory.Financial,
                ReportType.Tabular,
                "{\"columns\":[{\"fieldName\":\"departmentName\",\"persianLabel\":\"اداره\",\"dataType\":\"string\",\"hasAggregateSum\":false}]}")
        };

        _reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("Manager", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(reports);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Act
        var result = await service.GetCatalogAsync("Manager");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Single(result.Value);
        Assert.Equal("REP_SAMPLE_1", result.Value[0].Code);
        Assert.Single(result.Value[0].Columns);
        Assert.Equal("departmentName", result.Value[0].Columns[0].FieldName);
        Assert.Equal("اداره", result.Value[0].Columns[0].PersianLabel);
    }

    [Fact]
    public async Task GetCatalogAsync_AutomaticallyTriggersArchiveExpiredReportsAsync()
    {
        // Arrange
        _reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("User", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReportDefinition>());

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Act
        var result = await service.GetCatalogAsync("User");

        // Assert
        Assert.True(result.IsSuccess);
        _reportingRepoMock.Verify(r => r.ArchiveExpiredReportsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteStandardReportAsync_BlocksExecution_WhenReportIsExpiredForNonAdmin()
    {
        // Arrange
        var expiredReport = ReportDefinition.Create(
            "REP_EXPIRED",
            "گزارش منقضی شده",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"columns\":[]}",
            expiresAt: DateTime.UtcNow.AddDays(-1));

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_EXPIRED", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expiredReport);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Act
        var result = await service.ExecuteStandardReportAsync(
            "REP_EXPIRED",
            new ReportFilterParametersDto(),
            null,
            userRole: "Employee");

        // Assert
        Assert.True(result.IsFailure);
        Assert.Contains("مهلت اعتبار", result.Error);
    }

    [Fact]
    public async Task ExportStandardReportAsync_PreservesColumnFiltersAndUserRole_AndIncludesPersianLabelsInSummary()
    {
        // Arrange
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            SqlSource = new SqlServerReportSourceConfigDto
            {
                ConnectionId = Guid.NewGuid(),
                ConnectionName = "TestSql",
                SchemaName = "dbo",
                ObjectName = "tblAnbare1404",
                ObjectType = "TABLE"
            },
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "InitialOffice", PersianLabel = "اداره-اولیه", DataType = "string", IsVisible = true }
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_TBLANBARE1404",
            "گزارش انباره ۱۴۰۴",
            "توضیح",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(cfg),
            requiredRole: "Admin");

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_SQL_TBLANBARE1404", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var filteredRows = new List<Dictionary<string, object?>>
        {
            new() { ["c_01"] = "اداره امور مالیاتی ۱۶۰۱ اهواز" }
        };
        var summary = new Dictionary<string, object?>();

        ReportFilterParametersDto? capturedParams = null;
        _sqlServerReportServiceMock
            .Setup(s => s.QuerySqlServerReportAsync(
                "REP_SQL_TBLANBARE1404",
                It.IsAny<ReportFilterParametersDto>(),
                It.IsAny<List<Guid>?>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, ReportFilterParametersDto, List<Guid>?, CancellationToken>((_, p, _, _) => capturedParams = p)
            .ReturnsAsync(Result.Success((filteredRows, summary, 1)));

        string? capturedFilterSummary = null;
        _exportServiceMock
            .Setup(e => e.ExportToExcelAsync(
                It.IsAny<string>(),
                "REP_SQL_TBLANBARE1404",
                It.IsAny<List<ReportColumnMetadataDto>>(),
                filteredRows,
                summary,
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string, List<ReportColumnMetadataDto>, List<Dictionary<string, object?>>, Dictionary<string, object?>?, string?, CancellationToken>(
                (_, _, _, _, _, fs, _) => capturedFilterSummary = fs)
            .ReturnsAsync(Result.Success(new byte[] { 1, 2, 3 }));

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var inputParams = new ReportFilterParametersDto
        {
            PageNumber = 2,
            PageSize = 15,
            ColumnFilters = new Dictionary<string, string>
            {
                ["c_01"] = "اداره امور مالیاتی ۱۶۰۱ اهواز"
            }
        };

        // Act
        var result = await service.ExportStandardReportAsync(
            "REP_SQL_TBLANBARE1404",
            inputParams,
            ExportFormat.Excel,
            userAssignedOfficeIds: null,
            userRole: "Admin");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(capturedParams);
        Assert.Equal(1, capturedParams!.PageNumber);
        Assert.Equal(100000, capturedParams.PageSize);
        Assert.NotNull(capturedParams.ColumnFilters);
        Assert.Equal("اداره امور مالیاتی ۱۶۰۱ اهواز", capturedParams.ColumnFilters!["c_01"]);
        Assert.Contains("اداره-اولیه: اداره امور مالیاتی ۱۶۰۱ اهواز", capturedFilterSummary);
    }

    [Fact]
    public async Task GetCatalogAsync_DoesNotEnablePerformanceTab_ForSqlServerOrWarehouseReportContainingAuditKeyword()
    {
        // Arrange
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            SqlSource = new SqlServerReportSourceConfigDto
            {
                ConnectionId = Guid.NewGuid(),
                ConnectionName = "TestSql",
                SchemaName = "dbo",
                ObjectName = "tblAnbare1404",
                ObjectType = "TABLE"
            },
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "FinalOffice", PersianLabel = "اداره نهایی", DataType = "string" },
                new() { FieldName = "c_02", OriginalHeader = "AuditId", PersianLabel = "شناسه حسابرسی", DataType = "id" }
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_ANBARE_1404",
            "گزارش انباره حسابرسی ۱۴۰۴",
            "توضیح",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(cfg));

        _reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("Manager", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReportDefinition> { report });

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Act
        var result = await service.GetCatalogAsync("Manager");

        // Assert
        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.True(dto.ResolvedCapabilities.ShowPivotTab);
        Assert.True(dto.ResolvedCapabilities.ShowSqlSummaryTab);
        Assert.False(dto.ResolvedCapabilities.ShowPerformanceTab);
        Assert.False(dto.ResolvedCapabilities.ShowExecutiveKpiTab);
        Assert.Null(dto.ResolvedCapabilities.ActorType);
    }

    [Fact]
    public async Task UpdateReportViewSettingsAsync_PersistsOfficeModeAndTabToggles_ForSystemAndCustomReports()
    {
        // Arrange
        var systemReport = ReportDefinition.Create(
            "REP_PAYROLL_BUDGET_UTIL",
            "گزارش مصرف بودجه",
            "توضیحات",
            ReportDomainSource.PayrollAndWelfare,
            ReportCategory.Financial,
            ReportType.Tabular,
            "{\"columns\":[{\"fieldName\":\"departmentName\",\"persianLabel\":\"اداره\",\"dataType\":\"string\"}]}",
            isSystemReport: true);

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_PAYROLL_BUDGET_UTIL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(systemReport);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var viewSettings = new ReportViewSettingsDto
        {
            ShowPivotTab = false,
            ShowPerformanceTab = true,
            ShowExecutiveKpiTab = true,
            ShowSqlSummaryTab = false,
            ActorMode = "office"
        };

        // Act
        var result = await service.UpdateReportViewSettingsAsync("REP_PAYROLL_BUDGET_UTIL", viewSettings, "Admin");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("System", result.Value.SourceKind);
        Assert.NotNull(result.Value.ViewSettings);
        Assert.Equal("office", result.Value.ViewSettings!.ActorMode);
        Assert.False(result.Value.ResolvedCapabilities.ShowPivotTab);
        Assert.True(result.Value.ResolvedCapabilities.ShowPerformanceTab);
        Assert.True(result.Value.ResolvedCapabilities.ShowExecutiveKpiTab);
        Assert.False(result.Value.ResolvedCapabilities.ShowSqlSummaryTab);
        Assert.Equal("office", result.Value.ResolvedCapabilities.ActorType);
        _reportingRepoMock.Verify(r => r.UpdateReportDefinitionAsync(systemReport, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateReportViewSettingsAsync_EnforcesCreatorVisualPolicy_ForNonAdmins()
    {
        // Arrange
        var setting = TaxSummary.Domain.Entities.SystemSetting.CreateDefault();
        // Default policy has AllowCreatorCustomization = false
        _dbContext.SystemSettings.Add(setting);
        await _dbContext.SaveChangesAsync();

        var customReport = ReportDefinition.Create(
            "REP_CUSTOM_TEST_VIS",
            "گزارش سفارشی",
            "توضیحات",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"columns\":[{\"fieldName\":\"col1\",\"persianLabel\":\"ستون\",\"dataType\":\"string\"}]}",
            isSystemReport: false);

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_CUSTOM_TEST_VIS", It.IsAny<CancellationToken>()))
            .ReturnsAsync(customReport);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var requestedSettings = new ReportViewSettingsDto
        {
            ActorMode = "auto",
            VisualSettings = new ReportVisualSettingsDto
            {
                ColorTheme = "rose",
                CardStyle = "top-banner",
                HoverEffect = "pulse-ring",
                TableDensity = "compact",
                ShowDataBars = true,
                SemanticBadges = true
            }
        };

        // Act 1: Non-admin blocked when AllowCreatorCustomization = false
        var blockedResult = await service.UpdateReportViewSettingsAsync("REP_CUSTOM_TEST_VIS", requestedSettings, "Expert");
        Assert.True(blockedResult.IsSuccess);
        Assert.Null(blockedResult.Value.ViewSettings!.VisualSettings);

        // Act 2: Admin grants permission with restricted theme/effect allowlist
        setting.UpdateReportVisualPolicy(
            "{\"motionMode\":\"full\",\"allowCreatorCustomization\":true,\"allowedThemes\":[\"blue\",\"emerald\"],\"allowedEffects\":[\"subtle-lift\"]}",
            "admin");
        await _dbContext.SaveChangesAsync();

        var allowedResult = await service.UpdateReportViewSettingsAsync("REP_CUSTOM_TEST_VIS", requestedSettings, "Expert");
        Assert.True(allowedResult.IsSuccess);
        Assert.NotNull(allowedResult.Value.ViewSettings!.VisualSettings);
        // Clamped to allowlist because "rose" and "pulse-ring" are not in allowedThemes/allowedEffects
        Assert.Equal("blue", allowedResult.Value.ViewSettings!.VisualSettings!.ColorTheme);
        Assert.Equal("subtle-lift", allowedResult.Value.ViewSettings!.VisualSettings!.HoverEffect);
        Assert.Equal("top-banner", allowedResult.Value.ViewSettings!.VisualSettings!.CardStyle);
    }

    [Fact]
    public async Task UpdateReportCategoryAsync_MovesReportToActiveCategory_AndRejectsInactiveTarget()
    {
        // Arrange
        await TaxSummary.Infrastructure.Data.ReportingDataSeeder.SeedReportingAsync(_dbContext);
        var inactiveCategory = TaxSummary.Domain.Entities.Reporting.ReportDomainCategory.Create(
            20, "INACTIVE_CAT", "حوزه غیرفعال", isSystem: false, isActive: false);
        _dbContext.ReportCategories.Add(inactiveCategory);
        await _dbContext.SaveChangesAsync();

        var report = ReportDefinition.Create(
            "REP_CAT_MOVE_TEST",
            "گزارش تست جابه‌جایی",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"domainSource\":6,\"columns\":[]}",
            isSystemReport: false);

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_CAT_MOVE_TEST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Act 1: Reject inactive target category
        var inactiveResult = await service.UpdateReportCategoryAsync("REP_CAT_MOVE_TEST", 20);
        Assert.True(inactiveResult.IsFailure);

        // Act 2: Move to active category 1
        var moveResult = await service.UpdateReportCategoryAsync("REP_CAT_MOVE_TEST", 1);

        // Assert
        Assert.True(moveResult.IsSuccess);
        Assert.Equal((ReportDomainSource)1, report.DomainSource);
        Assert.Contains("\"domainSource\":1", report.ConfigurationJson);
        _reportingRepoMock.Verify(
            r => r.UpdateReportDefinitionAsync(report, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetCatalogAsync_DoesNotMisclassifySystemOrSqlReportsPlacedInCategory6AsExcel()
    {
        var systemReportInCategory6 = ReportDefinition.Create(
            "REP_SYS_IN_6",
            "گزارش سیستمی در دسته ۶",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"columns\":[{\"fieldName\":\"a\",\"persianLabel\":\"الف\",\"dataType\":\"string\"}]}",
            isSystemReport: true);

        var sqlReportInCategory6 = ReportDefinition.Create(
            "REP_SQL_IN_6",
            "گزارش اس‌کیو‌ال در دسته ۶",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"sourceType\":\"SqlServer\",\"sqlSource\":{\"connectionId\":\"00000000-0000-0000-0000-000000000001\"},\"columns\":[]}",
            isSystemReport: false);

        var excelReportInCategory1 = ReportDefinition.Create(
            "REP_CUSTOM_EXCEL_1",
            "گزارش اکسل در دسته ۱",
            "توضیح",
            ReportDomainSource.HumanResources,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"sourceType\":\"Excel\",\"datasetTableName\":\"custom_dataset_rep_custom_excel_1\",\"columns\":[]}",
            isSystemReport: false);

        _reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("Admin", null, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReportDefinition> { systemReportInCategory6, sqlReportInCategory6, excelReportInCategory1 });

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var catalog = await service.GetCatalogAsync("Admin", null, true);

        Assert.True(catalog.IsSuccess);
        Assert.Equal("System", catalog.Value!.First(r => r.Code == "REP_SYS_IN_6").SourceKind);
        Assert.Equal("SqlServer", catalog.Value!.First(r => r.Code == "REP_SQL_IN_6").SourceKind);
        Assert.Equal("Excel", catalog.Value!.First(r => r.Code == "REP_CUSTOM_EXCEL_1").SourceKind);
    }

    [Fact]
    public void ReportFreshnessEvaluator_ClassifiesStaleDueSoonExpiringSnoozedAndExemptCorrectly()
    {
        var now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        var policy = new TaxSummary.Application.DTOs.Branding.ReportFreshnessPolicyDto
        {
            Enabled = true,
            ExcelDefaultIntervalDays = 14,
            SqlServerDefaultIntervalDays = 30,
            SystemDefaultIntervalDays = 30,
            WarningLeadDays = 3,
            TtlWarningLeadDays = 5
        };

        // 1. Healthy fresh report
        var fresh = ReportDefinition.Create("REP_FRESH", "گزارش تازه", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        fresh.MarkDataRefreshed(now.AddDays(-2));
        var freshStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(fresh, "Excel", policy, now);
        Assert.Equal("healthy", freshStatus.Level);
        Assert.False(freshStatus.NeedsAttention);

        // 2. Due soon (12 days old vs 14 day Excel default, lead 3 days)
        var dueSoon = ReportDefinition.Create("REP_DUE", "گزارش نزدیک موعد", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        dueSoon.MarkDataRefreshed(now.AddDays(-12));
        var dueStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(dueSoon, "Excel", policy, now);
        Assert.Equal("due_soon", dueStatus.Level);
        Assert.True(dueStatus.NeedsAttention);

        // 3. Stale (20 days old vs 14 day Excel default)
        var stale = ReportDefinition.Create("REP_STALE", "گزارش قدیمی", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        stale.MarkDataRefreshed(now.AddDays(-20));
        var staleStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(stale, "Excel", policy, now);
        Assert.Equal("stale", staleStatus.Level);
        Assert.True(staleStatus.NeedsAttention);
        Assert.Contains("replace_excel", staleStatus.RecommendedActions);

        // 4. Critical (2x overdue)
        var critical = ReportDefinition.Create("REP_CRIT", "گزارش بحرانی", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        critical.MarkDataRefreshed(now.AddDays(-35));
        var critStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(critical, "Excel", policy, now);
        Assert.Equal("critical", critStatus.Level);
        Assert.True(critStatus.NeedsAttention);

        // 5. Expiring soon (fresh data, TTL in 3 days)
        var expiring = ReportDefinition.Create("REP_EXP", "گزارش در آستانه انقضا", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false, expiresAt: now.AddDays(3));
        expiring.MarkDataRefreshed(now);
        var expStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(expiring, "SqlServer", policy, now);
        Assert.Equal("expiring_soon", expStatus.Level);
        Assert.True(expStatus.NeedsAttention);
        Assert.Contains("extend_ttl", expStatus.RecommendedActions);

        // 6. Snoozed
        var snoozed = ReportDefinition.Create("REP_SNOOZE", "گزارش در تعویق", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        snoozed.MarkDataRefreshed(now.AddDays(-40));
        snoozed.UpdateFreshnessSettings(null, now.AddDays(5));
        var snoozeStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(snoozed, "Excel", policy, now);
        Assert.Equal("snoozed", snoozeStatus.Level);
        Assert.True(snoozeStatus.IsSnoozed);
        Assert.False(snoozeStatus.NeedsAttention);

        // 7. Exempt historical report
        var exempt = ReportDefinition.Create("REP_HIST", "گزارش تاریخی ۱۴۰۳", "توضیح", ReportDomainSource.CustomUploadedDataset, ReportCategory.Operational, ReportType.Tabular, "{}", isSystemReport: false);
        exempt.MarkDataRefreshed(now.AddDays(-200));
        exempt.UpdateFreshnessSettings(0, null);
        var exemptStatus = TaxSummary.Application.Services.Reporting.ReportFreshnessEvaluator.Evaluate(exempt, "SqlServer", policy, now);
        Assert.Equal("exempt", exemptStatus.Level);
        Assert.False(exemptStatus.NeedsAttention);
    }

    [Fact]
    public async Task AdminFreshnessEndpoints_EnforceAdminRole_AndSupportAlertsMarkRefreshedAndExempt()
    {
        var now = DateTime.UtcNow;
        var staleReport = ReportDefinition.Create(
            "REP_OLD_ALERT",
            "گزارش قدیمی تست",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"sourceType\":\"Excel\",\"columns\":[]}",
            isSystemReport: false);
        staleReport.MarkDataRefreshed(now.AddDays(-25));

        var freshReport = ReportDefinition.Create(
            "REP_FRESH_OK",
            "گزارش بروز تست",
            "توضیح",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"sourceType\":\"Excel\",\"columns\":[]}",
            isSystemReport: false);
        freshReport.MarkDataRefreshed(now.AddDays(-1));

        _reportingRepoMock
            .Setup(r => r.GetAvailableReportsAsync("Admin", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReportDefinition> { staleReport, freshReport });

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_OLD_ALERT", It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleReport);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        // Non-admin rejected
        var denied = await service.GetAdminFreshnessAlertsAsync("Expert");
        Assert.True(denied.IsFailure);

        // Admin receives stale alert
        var alerts = await service.GetAdminFreshnessAlertsAsync("Admin");
        Assert.True(alerts.IsSuccess);
        Assert.Equal(2, alerts.Value!.TotalActiveReports);
        Assert.Equal(1, alerts.Value.ActionRequiredCount);
        Assert.Single(alerts.Value.Alerts);
        Assert.Equal("REP_OLD_ALERT", alerts.Value.Alerts[0].Code);

        // Admin marks refreshed
        var refreshed = await service.MarkReportRefreshedAsync("REP_OLD_ALERT", null, "Admin");
        Assert.True(refreshed.IsSuccess);
        Assert.Equal("healthy", refreshed.Value!.Freshness!.Level);
        Assert.False(refreshed.Value.Freshness.NeedsAttention);

        // Admin exempts report
        var exempted = await service.UpdateReportFreshnessSettingsAsync(
            "REP_OLD_ALERT",
            new UpdateReportFreshnessSettingsRequestDto { RefreshIntervalDays = 0 },
            "Admin");
        Assert.True(exempted.IsSuccess);
        Assert.Equal("exempt", exempted.Value!.Freshness!.Level);
    }

    [Fact]
    public async Task UpdateReportViewSettingsAsync_PersistsTaxpayerDrilldownConfig_AndResolvesCapability()
    {
        // Arrange
        var customReport = ReportDefinition.Create(
            "REP_SANIM_DRILLDOWN_TEST",
            "گزارش سنیم مودیان",
            "توضیحات",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            "{\"sourceType\":\"Excel\",\"columns\":[{\"fieldName\":\"c_tin\",\"originalHeader\":\"تین سنیم مودی\",\"persianLabel\":\"تین سنیم مودی\",\"dataType\":\"id\"},{\"fieldName\":\"c_status\",\"originalHeader\":\"وضعیت فعلی\",\"persianLabel\":\"وضعیت فعلی\",\"dataType\":\"badge\"}]}",
            isSystemReport: false);

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_SANIM_DRILLDOWN_TEST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(customReport);

        var service = new ExecutiveReportingService(
            _dbContext,
            _analyticsRepoMock.Object,
            _reportingRepoMock.Object,
            _exportServiceMock.Object,
            _cache,
            _mapper,
            _customDatasetServiceMock.Object,
            _sqlServerReportServiceMock.Object);

        var requestedSettings = new ReportViewSettingsDto
        {
            ActorMode = "auto",
            ShowTaxpayerDrilldownTab = true,
            TaxpayerDrilldownConfig = new TaxpayerDrilldownConfigDto
            {
                TinField = " c_tin ",
                StatusField = "c_status",
                GroupALabel = "قطعی شده",
                GroupBLabel = "دادرسی",
                GroupAStatusKeywords = new List<string> { "قطعی صادر شده", "قطعی ابلاغ شده" },
                SummaryColumns = new List<string> { "c_tin", "c_status" },
                GroupAColumns = new List<string> { "c_tin", "c_status" },
                GroupBColumns = new List<string> { "c_status" }
            }
        };

        // Act
        var result = await service.UpdateReportViewSettingsAsync("REP_SANIM_DRILLDOWN_TEST", requestedSettings, "Expert");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.ResolvedCapabilities.ShowTaxpayerDrilldownTab);
        Assert.NotNull(result.Value.ViewSettings?.TaxpayerDrilldownConfig);
        Assert.Equal("c_tin", result.Value.ViewSettings!.TaxpayerDrilldownConfig!.TinField);
        Assert.Equal("قطعی شده", result.Value.ViewSettings.TaxpayerDrilldownConfig.GroupALabel);
    }

    [Fact]
    public void SanitizeCustomLabels_KeepsValidKeys_Trims_ClampsLength_AndDropsInvalidOrEmpty()
    {
        var input = new Dictionary<string, string>
        {
            ["tab_pivot"] = "  ماتریس اکسل  ",
            ["TAB_KPI_BADGE"] = "ویژه مدیر",
            ["unknown_injected_key"] = "bad",
            ["tab_table"] = "   ",
            ["perf_kpi_banner"] = new string('آ', 220)
        };

        var sanitized = ExecutiveReportingService.SanitizeCustomLabels(input);

        Assert.NotNull(sanitized);
        Assert.Equal(3, sanitized!.Count);
        Assert.Equal("ماتریس اکسل", sanitized["tab_pivot"]);
        Assert.Equal("ویژه مدیر", sanitized["tab_kpi_badge"]);
        Assert.Equal(180, sanitized["perf_kpi_banner"].Length);
        Assert.False(sanitized.ContainsKey("unknown_injected_key"));
        Assert.False(sanitized.ContainsKey("tab_table"));
    }
}
