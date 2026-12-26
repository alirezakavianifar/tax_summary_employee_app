using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using OfficeOpenXml;
using TaxSummary.Api.Controllers.Reporting;
using TaxSummary.Application.DTOs.Reporting;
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

public class PivotReportingTests
{
    private static List<ReportColumnMetadataDto> CreateSampleColumns() => new()
    {
        new() { FieldName = "c_01", PersianLabel = "تاریخ بروزرسانی", DataType = "date", IsVisible = true },
        new() { FieldName = "c_02", PersianLabel = "وضعیت رسیدگی", DataType = "badge", IsVisible = true },
        new() { FieldName = "c_03", PersianLabel = "اداره نهایی", DataType = "string", IsVisible = true },
        new() { FieldName = "c_04", PersianLabel = "تین سنیم", DataType = "id", IsVisible = true },
        new() { FieldName = "c_05", PersianLabel = "منبع", DataType = "badge", IsVisible = true },
        new() { FieldName = "c_06", PersianLabel = "درجه ریسک اظهارنامه در سنیم", DataType = "string", IsVisible = true },
        new() { FieldName = "c_07", PersianLabel = "مبلغ تشخیص", DataType = "currency", HasAggregateSum = true, IsVisible = true },
    };

    private static List<Dictionary<string, object?>> CreateSampleRows() => new()
    {
        new() { ["c_01"] = "1405-09-07", ["c_02"] = "رسیدگی نشده", ["c_03"] = "1608اهواز", ["c_04"] = "14009336015", ["c_05"] = "مالیات بر ارزش افزوده", ["c_06"] = "ریسک بالا", ["c_07"] = 1000m },
        new() { ["c_01"] = "1405-09-08", ["c_02"] = "رسیدگی نشده", ["c_03"] = "1608اهواز", ["c_04"] = "14009336015", ["c_05"] = "مالیات بر ارزش افزوده", ["c_06"] = "ریسک بالا", ["c_07"] = 3000m },
        new() { ["c_01"] = "1405/09/15", ["c_02"] = "رسیدگی شده", ["c_03"] = "1608اهواز", ["c_04"] = "14011879406", ["c_05"] = "عملکرد شرکت‌ها", ["c_06"] = "بدون ریسک", ["c_07"] = 2000m },
        new() { ["c_01"] = "1405-10-02", ["c_02"] = "رسیدگی نشده", ["c_03"] = "1601آبادان", ["c_04"] = "14005551112", ["c_05"] = "مالیات بر ارزش افزوده", ["c_06"] = "ریسک بالا", ["c_07"] = 4000m },
    };

    [Fact]
    public void PivotMatrixBuilder_ShouldBuildHierarchySubtotalsWeightedAveragesAndCountDistinct()
    {
        var cols = CreateSampleColumns();
        var rows = CreateSampleRows();

        var request = new PivotQueryRequestDto
        {
            RowFields = new()
            {
                new() { FieldName = "c_03", SortDirection = "metric_desc" },
                new() { FieldName = "c_06", SortDirection = "asc" }
            },
            ColumnFields = new()
            {
                new() { FieldName = "c_02", SortDirection = "asc" }
            },
            ValueFields = new()
            {
                new() { FieldName = "_row_count", Aggregation = "Count", ShowAs = "Value" },
                new() { FieldName = "c_04", Aggregation = "CountDistinct", ShowAs = "Value" },
                new() { FieldName = "c_07", Aggregation = "Average", ShowAs = "Value" }
            }
        };

        var payload = PivotMatrixBuilder.AggregateRawRows(rows, request, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(payload, request, cols, "REP_SANIM", "گزارش سنیم", "Excel", 5);

        matrix.TotalSourceRowCount.Should().Be(4);
        matrix.ColumnBuckets.Should().HaveCount(2);
        matrix.Rows.Should().HaveCount(5); // 2 level-0 subtotals + 3 level-1 leaves

        // Grand totals: 4 records, 3 distinct TINs (14009336015 repeated twice), weighted avg = (1000+3000+2000+4000)/4 = 2500
        matrix.GrandTotals["m_0"].Should().Be(4m);
        matrix.GrandTotals["m_1"].Should().Be(3m);
        matrix.GrandTotals["m_2"].Should().Be(2500m);

        var ahvazSubtotal = matrix.Rows.First(r => r.IsSubtotal && r.Value == "1608اهواز");
        ahvazSubtotal.RowTotals["m_0"].Should().Be(3m);
        ahvazSubtotal.RowTotals["m_1"].Should().Be(2m); // 2 distinct TINs in Ahvaz
        ahvazSubtotal.RowTotals["m_2"].Should().Be(2000m); // (1000+3000+2000)/3 = 2000
    }

    [Fact]
    public void PivotMatrixBuilder_ShouldGroupShamsiDatesAndOverflowColumnsAsOther()
    {
        var cols = CreateSampleColumns();
        var rows = CreateSampleRows();

        var request = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "c_01", DateGranularity = "yearMonth", SortDirection = "asc" } },
            ColumnFields = new() { new() { FieldName = "c_03", SortDirection = "metric_desc" } },
            ValueFields = new() { new() { FieldName = "_row_count", Aggregation = "Count", ShowAs = "PercentOfGrandTotal" } },
            MaxColumnBuckets = 1,
            GroupOverflowColumnsAsOther = true
        };

        var payload = PivotMatrixBuilder.AggregateRawRows(rows, request, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(payload, request, cols, "REP_SANIM", "گزارش سنیم", "Excel", 2);

        // Date normalization merges 1405-09-07, 1405-09-08, 1405/09/15 into 1405/09 (3 rows = 75%) and 1405/10 (1 row = 25%)
        matrix.Rows.Should().HaveCount(2);
        matrix.Rows[0].Value.Should().Be("1405/09");
        matrix.Rows[0].RowTotals["m_0"].Should().Be(75m);
        matrix.Rows[1].Value.Should().Be("1405/10");
        matrix.Rows[1].RowTotals["m_0"].Should().Be(25m);

        // 2 offices capped at 1 -> second office grouped into Other bucket
        matrix.ColumnBuckets.Should().HaveCount(2);
        matrix.ColumnBuckets[1].IsOtherBucket.Should().BeTrue();
        matrix.Warnings.Should().NotBeEmpty();
        matrix.GrandTotals["m_0"].Should().Be(100m);
    }

    [Fact]
    public void PivotQueryRequestValidator_ShouldRejectOverlappingAndExcessDimensions()
    {
        var validator = new PivotQueryRequestValidator();

        var bad = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "c_03" } },
            ColumnFields = new() { new() { FieldName = "c_03" } },
            ValueFields = new() { new() { FieldName = "_row_count", Aggregation = "Count" } }
        };

        var res = validator.Validate(bad);
        res.IsValid.Should().BeFalse();
        res.Errors.Should().Contain(e => e.ErrorMessage.Contains("هم‌زمان"));
    }

    [Fact]
    public async Task CustomDatasetService_PivotAndDistinctValues_ShouldQueryRealSqliteTable()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>().UseSqlite(conn).Options;
        await using var db = new TaxSummaryDbContext(options);
        await db.Database.EnsureCreatedAsync();

        // Create physical custom dataset table matching Excel dataset schema
        await using (var createCmd = conn.CreateCommand())
        {
            createCmd.CommandText = @"
                CREATE TABLE [custom_dataset_rep_test] (
                    _row_id INTEGER PRIMARY KEY AUTOINCREMENT,
                    [c_01] TEXT,
                    [c_02] TEXT,
                    [c_03] TEXT,
                    [c_04] TEXT,
                    [c_07] NUMERIC
                );
                INSERT INTO [custom_dataset_rep_test] (c_01, c_02, c_03, c_04, c_07) VALUES
                ('1405-09-07', 'رسیدگی نشده', '1608اهواز', '14009336015', 1000),
                ('1405-09-08', 'رسیدگی نشده', '1608اهواز', '14009336015', 3000),
                ('1405/09/15', 'رسیدگی شده', '1608اهواز', '14011879406', 2000),
                ('1405-10-02', 'رسیدگی نشده', '1601آبادان', '14005551112', 4000);";
            await createCmd.ExecuteNonQueryAsync();
        }

        var cols = CreateSampleColumns().Where(c => c.FieldName is "c_01" or "c_02" or "c_03" or "c_04" or "c_07").ToList();
        var configJson = JsonSerializer.Serialize(new CustomDatasetConfigJsonDto
        {
            SourceType = "Excel",
            DatasetTableName = "custom_dataset_rep_test",
            TotalRowCount = 4,
            Columns = cols.Select(c => new CustomDatasetColumnDto
            {
                FieldName = c.FieldName,
                OriginalHeader = c.PersianLabel,
                PersianLabel = c.PersianLabel,
                DataType = c.DataType,
                IsVisible = true,
                HasAggregateSum = c.HasAggregateSum
            }).ToList()
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        var report = ReportDefinition.Create(
            "REP_TEST",
            "گزارش آزمایشی",
            "تست پایوت",
            ReportDomainSource.CustomUploadedDataset,
            ReportCategory.Operational,
            ReportType.Tabular,
            configJson);

        await db.ReportDefinitions.AddAsync(report);
        await db.SaveChangesAsync();

        var repo = new ReportingRepository(db);
        var customSvc = new CustomDatasetService(db, repo, Mock.Of<ILogger<CustomDatasetService>>());
        var pivotSvc = new PivotReportingService(
            repo,
            Mock.Of<IExecutiveReportingService>(),
            customSvc,
            Mock.Of<ISqlServerReportService>(),
            new ReportExportService(),
            Mock.Of<ILogger<PivotReportingService>>());

        // 1. Distinct slicer lookup
        var distinctRes = await pivotSvc.GetFieldDistinctValuesAsync(
            "REP_TEST",
            new PivotFieldValuesRequestDto { FieldName = "c_03", Limit = 50 },
            null,
            "Admin");
        distinctRes.IsSuccess.Should().BeTrue();
        distinctRes.Value.Should().BeEquivalentTo(new[] { "1601آبادان", "1608اهواز" });

        // 2. Pivot execution with CountDistinct + Sum + Slicer filter
        var pivotRes = await pivotSvc.ExecutePivotAsync(
            "REP_TEST",
            new PivotQueryRequestDto
            {
                RowFields = new() { new() { FieldName = "c_03", SortDirection = "metric_desc" } },
                ColumnFields = new() { new() { FieldName = "c_02", SortDirection = "asc" } },
                ValueFields = new()
                {
                    new() { FieldName = "c_07", Aggregation = "Sum" },
                    new() { FieldName = "c_04", Aggregation = "CountDistinct" }
                },
                PivotFilters = new()
                {
                    new() { FieldName = "c_01", SelectedValues = new() { "1405/09" }, DateGranularity = "yearMonth" }
                }
            },
            null,
            "Admin");

        pivotRes.IsSuccess.Should().BeTrue();
        pivotRes.Value!.TotalSourceRowCount.Should().Be(3);
        pivotRes.Value.GrandTotals["m_0"].Should().Be(6000m); // 1000+3000+2000
        pivotRes.Value.GrandTotals["m_1"].Should().Be(2m); // 2 distinct TINs in 1405/09

        // 3. Reject unknown column (SQL injection guard)
        var injectRes = await pivotSvc.ExecutePivotAsync(
            "REP_TEST",
            new PivotQueryRequestDto
            {
                RowFields = new() { new() { FieldName = "c_03]; DROP TABLE ReportDefinitions;--" } },
                ValueFields = new() { new() { FieldName = "_row_count", Aggregation = "Count" } }
            },
            null,
            "Admin");
        injectRes.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task ExportPivotToExcelAsync_ShouldSupportOptionAFormattedAndNativePivotWorkbook()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        var cols = CreateSampleColumns();
        var rows = CreateSampleRows();

        var request = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "c_03", SortDirection = "metric_desc" } },
            ColumnFields = new() { new() { FieldName = "c_02", SortDirection = "asc" } },
            ValueFields = new()
            {
                new() { FieldName = "_row_count", Aggregation = "Count" },
                new() { FieldName = "c_07", Aggregation = "Sum" }
            }
        };

        var payload = PivotMatrixBuilder.AggregateRawRows(rows, request, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(payload, request, cols, "REP_SANIM", "گزارش سنیم", "Excel", 4);
        var exportSvc = new ReportExportService();

        // Mode 1: Fast Formatted Matrix Only
        var matrixOnlyRes = await exportSvc.ExportPivotToExcelAsync(matrix, "بدون فیلتر");
        matrixOnlyRes.IsSuccess.Should().BeTrue();
        using (var ms = new MemoryStream(matrixOnlyRes.Value!))
        using (var pkg = new ExcelPackage(ms))
        {
            pkg.Workbook.Worksheets.Should().HaveCount(1);
            var ws = pkg.Workbook.Worksheets[0];
            ws.View.RightToLeft.Should().BeTrue();
            ws.Cells[2, 1].Text.Should().Contain("گزارش سنیم");
        }

        // Mode 2: Interactive Native Excel PivotTable + Raw Data
        var interactiveRes = await exportSvc.ExportPivotToExcelAsync(matrix, "بدون فیلتر", cols, rows);
        interactiveRes.IsSuccess.Should().BeTrue();
        using (var ms2 = new MemoryStream(interactiveRes.Value!))
        using (var pkg2 = new ExcelPackage(ms2))
        {
            pkg2.Workbook.Worksheets.Should().HaveCount(3);
            pkg2.Workbook.Worksheets["PivotTable_اکسل"]!.PivotTables.Should().HaveCount(1);
            pkg2.Workbook.Worksheets["داده‌های_مبنا"]!.Dimension.Rows.Should().Be(5); // header + 4 rows
        }
    }

    [Fact]
    public async Task StandardReportPivotController_ShouldValidateAndForwardOfficeScope()
    {
        var officeId = Guid.NewGuid();
        var pivotSvcMock = new Mock<IPivotReportingService>();
        pivotSvcMock
            .Setup(s => s.ExecutePivotAsync(
                "REP_SANIM",
                It.IsAny<PivotQueryRequestDto>(),
                It.Is<List<Guid>?>(l => l != null && l.Contains(officeId)),
                "Manager",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new PivotExecutionResultDto { ReportCode = "REP_SANIM" }));

        var controller = new StandardReportPivotController(
            pivotSvcMock.Object,
            new PivotQueryRequestValidator(),
            new PivotFieldValuesRequestValidator(),
            Mock.Of<ILogger<StandardReportPivotController>>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(ClaimTypes.Role, "Manager"),
                        new Claim("office_id", officeId.ToString())
                    }, "TestAuth"))
                }
            }
        };

        var actionRes = await controller.ExecutePivot("REP_SANIM", new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "c_03" } },
            ValueFields = new() { new() { FieldName = "_row_count", Aggregation = "Count" } }
        }, CancellationToken.None);

        actionRes.Result.Should().BeOfType<OkObjectResult>();

        // Validation failure case
        var badRes = await controller.ExecutePivot("REP_SANIM", new PivotQueryRequestDto
        {
            RowFields = new(),
            ColumnFields = new(),
            ValueFields = new()
        }, CancellationToken.None);

        badRes.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    private static List<ReportColumnMetadataDto> BuildSortTestColumns() => new()
    {
        new() { FieldName = "Office", PersianLabel = "اداره", DataType = "string" },
        new() { FieldName = "TaxSource", PersianLabel = "منبع", DataType = "string" },
        new() { FieldName = "Status", PersianLabel = "وضعیت", DataType = "string" },
        new() { FieldName = "TaxAmount", PersianLabel = "مالیات", DataType = "currency", HasAggregateSum = true }
    };

    [Fact]
    public void PivotMatrixBuilder_ShouldSortBySpecificCell_DescendingAndAscending_WithNullsLast()
    {
        var cols = BuildSortTestColumns();
        var rawRows = new List<Dictionary<string, object?>>
        {
            new() { ["Office"] = "اداره الف", ["Status"] = "تایید شده", ["TaxAmount"] = -500m },
            new() { ["Office"] = "اداره الف", ["Status"] = "در انتظار", ["TaxAmount"] = 100m },
            new() { ["Office"] = "اداره ب", ["Status"] = "تایید شده", ["TaxAmount"] = 2000m },
            new() { ["Office"] = "اداره ب", ["Status"] = "در انتظار", ["TaxAmount"] = 200m },
            new() { ["Office"] = "اداره ج", ["Status"] = "در انتظار", ["TaxAmount"] = 9000m },
            new() { ["Office"] = "اداره د", ["Status"] = "تایید شده", ["TaxAmount"] = 500m },
            new() { ["Office"] = "اداره د", ["Status"] = "در انتظار", ["TaxAmount"] = 50m }
        };

        var baseRequest = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "Office" } },
            ColumnFields = new() { new() { FieldName = "Status" } },
            ValueFields = new()
            {
                new() { FieldName = "TaxAmount", Aggregation = "Sum" },
                new() { FieldName = PivotMatrixBuilder.RowCountFieldName, Aggregation = "Count" }
            },
            MaxRowGroups = 50,
            MaxColumnBuckets = 20
        };

        var grouped = PivotMatrixBuilder.AggregateRawRows(rawRows, baseRequest, cols);
        var baseline = PivotMatrixBuilder.BuildMatrix(grouped, baseRequest, cols, "REP_TEST", "تست", "Excel", 5);
        var targetBucketKey = baseline.ColumnBuckets.First(b => b.DisplayLabel == "تایید شده").BucketKey;

        // Descending on Cell: nulls ('اداره ج') must stay last
        var descReq = new PivotQueryRequestDto
        {
            RowFields = baseRequest.RowFields,
            ColumnFields = baseRequest.ColumnFields,
            ValueFields = baseRequest.ValueFields,
            MaxRowGroups = 50,
            MaxColumnBuckets = 20,
            SortBy = new PivotSortSpecDto
            {
                TargetType = "Cell",
                BucketKey = targetBucketKey,
                MeasureKey = "m_0",
                Direction = "desc"
            }
        };

        var descMatrix = PivotMatrixBuilder.BuildMatrix(grouped, descReq, cols, "REP_TEST", "تست", "Excel", 5);
        descMatrix.ActiveSort.Should().NotBeNull();
        descMatrix.ActiveSort!.Direction.Should().Be("desc");
        descMatrix.Rows.Select(r => r.Value).Should().Equal("اداره ب", "اداره د", "اداره الف", "اداره ج");

        // Ascending on Cell: negative (-500) first, positive last, nulls ('اداره ج') STILL last
        var ascReq = new PivotQueryRequestDto
        {
            RowFields = baseRequest.RowFields,
            ColumnFields = baseRequest.ColumnFields,
            ValueFields = baseRequest.ValueFields,
            MaxRowGroups = 50,
            MaxColumnBuckets = 20,
            SortBy = new PivotSortSpecDto
            {
                TargetType = "Cell",
                BucketKey = targetBucketKey,
                MeasureKey = "m_0",
                Direction = "asc"
            }
        };

        var ascMatrix = PivotMatrixBuilder.BuildMatrix(grouped, ascReq, cols, "REP_TEST", "تست", "Excel", 5);
        ascMatrix.Rows.Select(r => r.Value).Should().Equal("اداره الف", "اداره د", "اداره ب", "اداره ج");
    }

    [Fact]
    public void PivotMatrixBuilder_ShouldSortByRowTotal_SecondaryMeasure_AndRowDimension()
    {
        var cols = BuildSortTestColumns();
        var rawRows = new List<Dictionary<string, object?>>
        {
            new() { ["Office"] = "ب - دوم", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 5000m },
            new() { ["Office"] = "الف - اول", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 100m },
            new() { ["Office"] = "الف - اول", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 200m },
            new() { ["Office"] = "الف - اول", ["Status"] = "رسیدگی نشده", ["TaxAmount"] = 300m },
            new() { ["Office"] = "ج - سوم", ["Status"] = "رسیدگی نشده", ["TaxAmount"] = 900m },
            new() { ["Office"] = "ج - سوم", ["Status"] = "رسیدگی نشده", ["TaxAmount"] = 100m }
        };

        // Counts: الف=3, ج=2, ب=1 (secondary measure m_1)
        var byCountReq = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "Office" } },
            ColumnFields = new() { new() { FieldName = "Status" } },
            ValueFields = new()
            {
                new() { FieldName = "TaxAmount", Aggregation = "Sum" },
                new() { FieldName = PivotMatrixBuilder.RowCountFieldName, Aggregation = "Count" }
            },
            SortBy = new PivotSortSpecDto { TargetType = "RowTotal", MeasureKey = "m_1", Direction = "desc" }
        };

        var grouped = PivotMatrixBuilder.AggregateRawRows(rawRows, byCountReq, cols);
        var byCountMatrix = PivotMatrixBuilder.BuildMatrix(grouped, byCountReq, cols, "REP_TEST", "تست", "Excel", 3);
        byCountMatrix.Rows.Select(r => r.Value).Should().Equal("الف - اول", "ج - سوم", "ب - دوم");

        // Sort by RowDimension ascending
        var byDimReq = new PivotQueryRequestDto
        {
            RowFields = byCountReq.RowFields,
            ColumnFields = byCountReq.ColumnFields,
            ValueFields = byCountReq.ValueFields,
            SortBy = new PivotSortSpecDto { TargetType = "RowDimension", Direction = "asc" }
        };

        var byDimMatrix = PivotMatrixBuilder.BuildMatrix(grouped, byDimReq, cols, "REP_TEST", "تست", "Excel", 3);
        byDimMatrix.Rows.Select(r => r.Value).Should().Equal("الف - اول", "ب - دوم", "ج - سوم");
    }

    [Fact]
    public void PivotMatrixBuilder_ShouldSortMultiLevelHierarchy_KeepingSubtotalsAnchored()
    {
        var cols = BuildSortTestColumns();
        var rawRows = new List<Dictionary<string, object?>>
        {
            // اداره ب subtotal = 500 (عملکرد=400, ارزش افزوده=100)
            new() { ["Office"] = "اداره ب", ["TaxSource"] = "ارزش افزوده", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 100m },
            new() { ["Office"] = "اداره ب", ["TaxSource"] = "عملکرد", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 400m },
            // اداره الف subtotal = 1000 (ارزش افزوده=800, عملکرد=200)
            new() { ["Office"] = "اداره الف", ["TaxSource"] = "عملکرد", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 200m },
            new() { ["Office"] = "اداره الف", ["TaxSource"] = "ارزش افزوده", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 800m }
        };

        var req = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "Office" }, new() { FieldName = "TaxSource" } },
            ColumnFields = new() { new() { FieldName = "Status" } },
            ValueFields = new() { new() { FieldName = "TaxAmount", Aggregation = "Sum" } },
            SortBy = new PivotSortSpecDto { TargetType = "RowTotal", MeasureKey = "m_0", Direction = "desc" }
        };

        var grouped = PivotMatrixBuilder.AggregateRawRows(rawRows, req, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(grouped, req, cols, "REP_TEST", "تست", "Excel", 4);

        matrix.Rows.Select(r => (r.Level, r.Value, r.IsSubtotal)).Should().Equal(
            (0, "اداره الف", true),
            (1, "ارزش افزوده", false),
            (1, "عملکرد", false),
            (0, "اداره ب", true),
            (1, "عملکرد", false),
            (1, "ارزش افزوده", false));
    }

    [Fact]
    public void PivotMatrixBuilder_ShouldApplySortBeforeMaxRowGroupsTruncation_AndKeepGlobalTotals()
    {
        var cols = BuildSortTestColumns();
        var rawRows = new List<Dictionary<string, object?>>
        {
            new() { ["Office"] = "اداره ۱", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 100m },
            new() { ["Office"] = "اداره ۲", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 200m },
            new() { ["Office"] = "اداره ۳", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 5000m },
            new() { ["Office"] = "اداره ۴", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 9000m }
        };

        var req = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "Office" } },
            ColumnFields = new() { new() { FieldName = "Status" } },
            ValueFields = new() { new() { FieldName = "TaxAmount", Aggregation = "Sum" } },
            MaxRowGroups = 2,
            SortBy = new PivotSortSpecDto { TargetType = "RowTotal", MeasureKey = "m_0", Direction = "desc" }
        };

        var grouped = PivotMatrixBuilder.AggregateRawRows(rawRows, req, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(grouped, req, cols, "REP_TEST", "تست", "Excel", 2);

        matrix.IsRowTruncated.Should().BeTrue();
        matrix.Rows.Should().HaveCount(2);
        matrix.Rows.Select(r => r.Value).Should().Equal("اداره ۴", "اداره ۳");
        matrix.GrandTotals["m_0"].Should().Be(14300m);
    }

    [Fact]
    public void PivotQueryRequestValidator_ShouldValidatePostPivotSortSpec()
    {
        var validator = new PivotQueryRequestValidator();
        PivotQueryRequestDto MakeReq(PivotSortSpecDto? sort) => new()
        {
            RowFields = new() { new() { FieldName = "Office" } },
            ValueFields = new() { new() { FieldName = "_row_count", Aggregation = "Count" } },
            SortBy = sort
        };

        validator.Validate(MakeReq(new() { TargetType = "RowDimension", Direction = "asc" })).IsValid.Should().BeTrue();
        validator.Validate(MakeReq(new() { TargetType = "RowTotal", MeasureKey = "m_0", Direction = "desc" })).IsValid.Should().BeTrue();
        validator.Validate(MakeReq(new() { TargetType = "Cell", BucketKey = "B1", MeasureKey = "m_0", Direction = "asc" })).IsValid.Should().BeTrue();

        validator.Validate(MakeReq(new() { TargetType = "BadTarget", Direction = "asc" })).IsValid.Should().BeFalse();
        validator.Validate(MakeReq(new() { TargetType = "RowDimension", Direction = "sideways" })).IsValid.Should().BeFalse();
        validator.Validate(MakeReq(new() { TargetType = "RowTotal", MeasureKey = "", Direction = "desc" })).IsValid.Should().BeFalse();
        validator.Validate(MakeReq(new() { TargetType = "Cell", BucketKey = "", MeasureKey = "m_0", Direction = "desc" })).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task ExportPivotToExcelAsync_ShouldPreserveSortOrder_AndIncludeSortInBanner()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        var cols = BuildSortTestColumns();
        var rawRows = new List<Dictionary<string, object?>>
        {
            new() { ["Office"] = "کمترین", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 10m },
            new() { ["Office"] = "بیشترین", ["Status"] = "رسیدگی شده", ["TaxAmount"] = 999m }
        };

        var req = new PivotQueryRequestDto
        {
            RowFields = new() { new() { FieldName = "Office" } },
            ColumnFields = new() { new() { FieldName = "Status" } },
            ValueFields = new() { new() { FieldName = "TaxAmount", Aggregation = "Sum" } },
            SortBy = new PivotSortSpecDto { TargetType = "RowTotal", MeasureKey = "m_0", Direction = "desc" }
        };

        var grouped = PivotMatrixBuilder.AggregateRawRows(rawRows, req, cols);
        var matrix = PivotMatrixBuilder.BuildMatrix(grouped, req, cols, "REP_TEST", "تست مرتب‌سازی", "Excel", 2);
        var exportSvc = new ReportExportService();

        var exportRes = await exportSvc.ExportPivotToExcelAsync(matrix, "فیلتر تست");
        exportRes.IsSuccess.Should().BeTrue();

        using var ms = new MemoryStream(exportRes.Value!);
        using var pkg = new ExcelPackage(ms);
        var ws = pkg.Workbook.Worksheets["جدول محوری"];
        ws.Should().NotBeNull();

        var bannerText = ws!.Cells[3, 1].GetValue<string>();
        bannerText.Should().Contain("مرتب‌سازی");

        // Header occupies rows 5-6 (single bucket depth with column fields), first data row is row 7 column 1
        ws.Cells[7, 1].GetValue<string>().Should().Be("بیشترین");
    }

    [Fact]
    public async Task ExecutePivotAsync_WithSrsTotalPoints_OnSqlServerPerformanceReport_AggregatesInMemory()
    {
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "office", OriginalHeader = "اداره نهایی", PersianLabel = "اداره نهایی", DataType = "string" },
                new() { FieldName = "status", OriginalHeader = "وضعیت رسیدگی", PersianLabel = "وضعیت رسیدگی", DataType = "badge" },
                new() { FieldName = "auditor", OriginalHeader = "نام حسابرس", PersianLabel = "نام حسابرس", DataType = "string" }
            },
            ViewSettings = new ReportViewSettingsDto
            {
                ShowPerformanceTab = true
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_SRS_TEST",
            "گزارش تست SRS",
            "desc",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            System.Text.Json.JsonSerializer.Serialize(cfg));

        var repoMock = new Mock<IReportingRepository>();
        repoMock.Setup(r => r.GetReportDefinitionByCodeAsync("REP_SQL_SRS_TEST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var sqlMock = new Mock<ISqlServerReportService>(MockBehavior.Strict);
        var execMock = new Mock<IExecutiveReportingService>();
        execMock.Setup(e => e.ExecuteStandardReportAsync(
                "REP_SQL_SRS_TEST",
                It.Is<ReportFilterParametersDto>(p => p.PageSize == 100000 && p.PivotFilters == null),
                It.IsAny<List<Guid>?>(),
                "Admin",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ReportExecutionResultDto
            {
                Columns = new List<ReportColumnMetadataDto>
                {
                    new() { FieldName = "office", PersianLabel = "اداره نهایی", DataType = "string" },
                    ExecutiveReportingService.CreateSrsTotalPointsColumn(),
                    new() { FieldName = "status", PersianLabel = "وضعیت رسیدگی", DataType = "badge" },
                    new() { FieldName = "auditor", PersianLabel = "نام حسابرس", DataType = "string" }
                },
                Rows = new List<Dictionary<string, object?>>
                {
                    new() { ["office"] = "اهواز", ["status"] = "قطعی", ["auditor"] = "الف", ["_srsTotalPoints"] = 10.75m },
                    new() { ["office"] = "اهواز", ["status"] = "قطعی", ["auditor"] = "ب", ["_srsTotalPoints"] = 20.25m },
                    new() { ["office"] = "آبادان", ["status"] = "تشخیص", ["auditor"] = "ج", ["_srsTotalPoints"] = 5.0m }
                },
                TotalRowCount = 3
            }));

        var pivotSvc = new PivotReportingService(
            repoMock.Object,
            execMock.Object,
            Mock.Of<ICustomDatasetService>(),
            sqlMock.Object,
            new ReportExportService(),
            Mock.Of<ILogger<PivotReportingService>>());

        var res = await pivotSvc.ExecutePivotAsync(
            "REP_SQL_SRS_TEST",
            new PivotQueryRequestDto
            {
                RowFields = new() { new() { FieldName = "office" } },
                ColumnFields = new() { new() { FieldName = "status" } },
                ValueFields = new()
                {
                    new() { FieldName = PivotMatrixBuilder.RowCountFieldName, Aggregation = "Count" },
                    new() { FieldName = "_srsTotalPoints", Aggregation = "Sum" }
                }
            },
            null,
            "Admin");

        res.IsSuccess.Should().BeTrue();
        res.Value!.GrandTotals["m_0"].Should().Be(3m);
        res.Value.GrandTotals["m_1"].Should().Be(36m);

        var distinctRes = await pivotSvc.GetFieldDistinctValuesAsync(
            "REP_SQL_SRS_TEST",
            new PivotFieldValuesRequestDto { FieldName = "_srsTotalPoints", Limit = 50 },
            null,
            "Admin");
        distinctRes.IsSuccess.Should().BeTrue();
        distinctRes.Value.Should().Equal("5.0", "10.75", "20.25");

        sqlMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecutePivotAsync_WithSrsTotalPoints_WhenPerformanceTabDisabled_RejectsUnknownColumn()
    {
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "office", OriginalHeader = "اداره نهایی", PersianLabel = "اداره نهایی", DataType = "string" }
            },
            ViewSettings = new ReportViewSettingsDto
            {
                ShowPerformanceTab = false
            }
        };

        var report = ReportDefinition.Create(
            "REP_SQL_NO_SRS",
            "گزارش بدون SRS",
            "desc",
            ReportDomainSource.TaxAudit,
            ReportCategory.Operational,
            ReportType.Tabular,
            System.Text.Json.JsonSerializer.Serialize(cfg));

        var repoMock = new Mock<IReportingRepository>();
        repoMock.Setup(r => r.GetReportDefinitionByCodeAsync("REP_SQL_NO_SRS", It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var pivotSvc = new PivotReportingService(
            repoMock.Object,
            Mock.Of<IExecutiveReportingService>(),
            Mock.Of<ICustomDatasetService>(),
            Mock.Of<ISqlServerReportService>(),
            new ReportExportService(),
            Mock.Of<ILogger<PivotReportingService>>());

        var res = await pivotSvc.ExecutePivotAsync(
            "REP_SQL_NO_SRS",
            new PivotQueryRequestDto
            {
                RowFields = new() { new() { FieldName = "office" } },
                ValueFields = new() { new() { FieldName = "_srsTotalPoints", Aggregation = "Sum" } }
            },
            null,
            "Admin");

        res.IsFailure.Should().BeTrue();
    }
}
