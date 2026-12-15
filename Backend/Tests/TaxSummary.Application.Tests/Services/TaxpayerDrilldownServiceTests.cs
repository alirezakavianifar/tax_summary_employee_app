using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class TaxpayerDrilldownServiceTests : IDisposable
{
    private readonly SqliteConnection _sqliteConn;
    private readonly TaxSummaryDbContext _dbContext;
    private readonly Mock<IReportingRepository> _reportingRepoMock;
    private readonly Mock<IExecutiveReportingService> _executiveServiceMock;
    private readonly Mock<ISqlServerReportService> _sqlServerServiceMock;
    private readonly TaxpayerDrilldownService _service;

    public TaxpayerDrilldownServiceTests()
    {
        _sqliteConn = new SqliteConnection("DataSource=:memory:");
        _sqliteConn.Open();

        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseSqlite(_sqliteConn)
            .Options;

        _dbContext = new TaxSummaryDbContext(options);
        _dbContext.Database.EnsureCreated();

        _reportingRepoMock = new Mock<IReportingRepository>();
        _executiveServiceMock = new Mock<IExecutiveReportingService>();
        _sqlServerServiceMock = new Mock<ISqlServerReportService>();

        _service = new TaxpayerDrilldownService(
            _dbContext,
            _reportingRepoMock.Object,
            _executiveServiceMock.Object,
            _sqlServerServiceMock.Object,
            Mock.Of<ILogger<TaxpayerDrilldownService>>());
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _sqliteConn.Dispose();
    }

    private ReportDefinition SeedSanimSqliteReport(bool drilldownEnabled = true, TaxpayerDrilldownConfigDto? overrideCfg = null)
    {
        const string tableName = "custom_dataset_rep_sanim_test";
        using (var cmd = _sqliteConn.CreateCommand())
        {
            cmd.CommandText = $@"
                CREATE TABLE [{tableName}] (
                    _row_id INTEGER PRIMARY KEY AUTOINCREMENT,
                    c_office TEXT,
                    c_tin TEXT,
                    c_name TEXT,
                    c_year TEXT,
                    c_source TEXT,
                    c_period TEXT,
                    c_status TEXT,
                    c_asl REAL,
                    c_kol REAL,
                    c_declared REAL,
                    c_next_status TEXT
                );
                INSERT INTO [{tableName}] (c_office, c_tin, c_name, c_year, c_source, c_period, c_status, c_asl, c_kol, c_declared, c_next_status) VALUES
                ('اداره 1201', '10100111222', 'شرکت الف', '1403', 'عملکرد', 'سالانه', 'قطعی صادر شده', 1000000, 1200000, 500000, ''),
                ('اداره 1201', '10100111222', 'شرکت الف', '1403', 'عملکرد', 'دوره ۲', 'قطعی ابلاغ شده', 2000000, 2500000, 800000, ''),
                ('اداره 1201', '10100111222', 'شرکت الف', '1403', 'عملکرد', 'دوره ۳', 'در حال رسیدگی هیئت بدوی', 3000000, 3100000, 900000, 'دعوت به هیئت'),
                ('اداره 1202', '10200333444', 'شرکت ب', '1404', 'ارزش افزوده', 'بهار', 'قطعی ابلاغ شده', 500000, 600000, 100000, '');
            ";
            cmd.ExecuteNonQuery();
        }

        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_office", OriginalHeader = "نام اداره سنیم", PersianLabel = "نام اداره سنیم", DataType = "string", DisplayOrder = 1 },
            new() { FieldName = "c_tin", OriginalHeader = "تین سنیم مودی", PersianLabel = "تین سنیم مودی", DataType = "id", DisplayOrder = 2 },
            new() { FieldName = "c_name", OriginalHeader = "نام مودی", PersianLabel = "نام مودی", DataType = "string", DisplayOrder = 3 },
            new() { FieldName = "c_year", OriginalHeader = "سال عملکرد", PersianLabel = "سال عملکرد", DataType = "year", DisplayOrder = 4 },
            new() { FieldName = "c_source", OriginalHeader = "منبع", PersianLabel = "منبع", DataType = "string", DisplayOrder = 5 },
            new() { FieldName = "c_period", OriginalHeader = "دوره", PersianLabel = "دوره", DataType = "string", DisplayOrder = 6 },
            new() { FieldName = "c_status", OriginalHeader = "وضعیت فعلی", PersianLabel = "وضعیت فعلی", DataType = "badge", DisplayOrder = 7 },
            new() { FieldName = "c_asl", OriginalHeader = "مانده از اصل", PersianLabel = "مانده از اصل", DataType = "currency", HasAggregateSum = true, DisplayOrder = 8 },
            new() { FieldName = "c_kol", OriginalHeader = "کل مانده با ترتیب پرداخت", PersianLabel = "کل مانده با ترتیب پرداخت", DataType = "currency", HasAggregateSum = true, DisplayOrder = 9 },
            new() { FieldName = "c_declared", OriginalHeader = "مالیات ابرازی", PersianLabel = "مالیات ابرازی", DataType = "currency", DisplayOrder = 10 },
            new() { FieldName = "c_next_status", OriginalHeader = "وضعیت بعدی", PersianLabel = "وضعیت بعدی", DataType = "string", DisplayOrder = 11 }
        };

        var configObj = new CustomDatasetConfigJsonDto
        {
            SourceType = "Excel",
            DatasetTableName = tableName,
            TotalRowCount = 4,
            Columns = columns,
            ViewSettings = new ReportViewSettingsDto
            {
                ActorMode = "auto",
                ShowTaxpayerDrilldownTab = drilldownEnabled,
                TaxpayerDrilldownConfig = overrideCfg
            }
        };

        var report = ReportDefinition.Create(
            "REP_SANIM_TEST",
            "گزارش تست سنیم",
            "گزارش آزمایشی",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            JsonSerializer.Serialize(configObj, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            isSystemReport: false);

        _reportingRepoMock
            .Setup(r => r.GetReportDefinitionByCodeAsync("REP_SANIM_TEST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        return report;
    }

    [Fact]
    public async Task GetDirectoryAsync_WhenDisabled_ReturnsFailure()
    {
        SeedSanimSqliteReport(drilldownEnabled: false);

        var res = await _service.GetDirectoryAsync("REP_SANIM_TEST", new TaxpayerDirectoryQueryRequestDto(), null, "Admin");

        Assert.True(res.IsFailure);
    }

    [Fact]
    public async Task FullThreeStageFlow_AutoDetectsSanimColumns_AndSplitsQatiVsOther()
    {
        SeedSanimSqliteReport(drilldownEnabled: true);

        // Stage 1: Directory
        var dirRes = await _service.GetDirectoryAsync(
            "REP_SANIM_TEST",
            new TaxpayerDirectoryQueryRequestDto { PageNumber = 1, PageSize = 50 },
            null,
            "Expert");

        Assert.True(dirRes.IsSuccess);
        var dir = dirRes.Value!;
        Assert.Equal(4, dir.Stats.TotalCases);
        Assert.Equal(2, dir.Stats.UniqueTaxpayers);
        Assert.Equal(3, dir.Stats.GroupACount);
        Assert.Equal(1, dir.Stats.GroupBCount);
        Assert.Equal(6500000m, dir.Stats.TotalPrincipalBalance);
        Assert.Equal(7400000m, dir.Stats.TotalBalanceWithOrder);
        Assert.Equal(2, dir.Items.Count);
        Assert.Equal("10100111222", dir.Items[0].Tin);
        Assert.Equal(2, dir.Items[0].GroupACount);
        Assert.Equal(1, dir.Items[0].GroupBCount);

        // Stage 2: Summary scoped to TIN + Status Group Filter
        var sumRes = await _service.GetSummaryAsync(
            "REP_SANIM_TEST",
            new TaxpayerSummaryQueryRequestDto
            {
                SelectedTin = "10100111222",
                StatusFilter = "__GROUP_A__",
                PageNumber = 1,
                PageSize = 50
            },
            null,
            "Expert");

        Assert.True(sumRes.IsSuccess);
        var sum = sumRes.Value!;
        Assert.NotNull(sum.TaxpayerBanner);
        Assert.Equal("شرکت الف", sum.TaxpayerBanner!.TaxpayerName);
        Assert.Equal(3, sum.TaxpayerBanner.TotalCount);
        Assert.Equal(2, sum.Rows.Count);
        Assert.Equal(3000000m, sum.Stats.TotalPrincipalBalance);

        // Stage 3: Detail Drill-Down by TIN + TaxSource + FiscalYear
        var detRes = await _service.GetDetailsAsync(
            "REP_SANIM_TEST",
            new TaxpayerDetailQueryRequestDto
            {
                Tin = "10100111222",
                TaxSource = "عملکرد",
                FiscalYear = "1403"
            },
            null,
            "Expert");

        Assert.True(detRes.IsSuccess);
        var det = detRes.Value!;
        Assert.Equal(3, det.Criteria.TotalMatched);
        Assert.Equal(2, det.GroupARows.Count);
        Assert.Single(det.GroupBRows);
        Assert.Contains(det.GroupAColumns, c => c.FieldName == "c_declared");
        Assert.Contains(det.GroupBColumns, c => c.FieldName == "c_next_status");
    }

    [Fact]
    public async Task ExportCsvAsync_ProducesUtf8BomCsvForDirectoryAndGroups()
    {
        SeedSanimSqliteReport(drilldownEnabled: true);

        var csvRes = await _service.ExportCsvAsync(
            "REP_SANIM_TEST",
            new TaxpayerDrilldownExportRequestDto
            {
                ViewType = "directory",
                DirectoryQuery = new TaxpayerDirectoryQueryRequestDto()
            },
            null,
            "Expert");

        Assert.True(csvRes.IsSuccess);
        var bytes = csvRes.Value.Content;
        Assert.True(bytes.Length > 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("10100111222", text);
        Assert.Contains("شرکت الف", text);
    }
}
