using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using OfficeOpenXml;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Application.Services.TaxDebt;
using TaxSummary.Domain.Common;
using TaxSummary.Infrastructure.Data;
using TaxSummary.Infrastructure.Repositories;
using TaxSummary.Infrastructure.Services.TaxDebt;
using Xunit;
using Xunit.Abstractions;

namespace TaxSummary.Application.Tests.Services;

public class TaxDebtModuleTests
{
    private readonly ITestOutputHelper _output;

    public TaxDebtModuleTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string FindSamplePath(string fileName, string? subDir = "new_module")
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = string.IsNullOrEmpty(subDir)
                ? Path.Combine(dir.FullName, "sample_data", fileName)
                : Path.Combine(dir.FullName, "sample_data", subDir, fileName);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Sample file not found: {fileName}");
    }

    [Fact]
    public void Engine_ShouldNormalizeDebtTypesAndClassifyCreditsCorrectly()
    {
        TaxDebtCalculationEngine.DisplayDebtType("جریمه / خوش حسابی")
            .Should().Be("جریمه دیر کرد پرداخت");
        TaxDebtCalculationEngine.DisplayDebtType("هزینه رسیدگی موضوع تبصره ۶ ماده ۲۴۷ در ارتباط با عوارض")
            .Should().Be("هزینه رسیدگی موضوع تبصره 6 ماده 247");
        TaxDebtCalculationEngine.DisplayDebtType("جریمه دیرکرد تسلیم اظهارنامه - عوارض")
            .Should().Be("جریمه دیرکرد تسلیم اظهارنامه");

        TaxDebtCalculationEngine.ClassifyCredit(new TaxStatementEntryDto
        {
            TxnType = "تخصیص مجدد",
            Desc = "تخصیص مجدد دستی"
        }).Should().Be("offset");

        TaxDebtCalculationEngine.ClassifyCredit(new TaxStatementEntryDto
        {
            TxnType = "انتقال بانکی",
            Desc = "-"
        }).Should().Be("payment");

        TaxDebtCalculationEngine.ClassifyCredit(new TaxStatementEntryDto
        {
            TxnType = "پرداخت با چک",
            SettleMark = "خیر",
            SettleDate = "-"
        }).Should().Be("offset");

        TaxDebtCalculationEngine.ClassifyCredit(new TaxStatementEntryDto
        {
            TxnType = "پرداخت با چک",
            SettleMark = "بلی",
            SettleDate = "1403/05/10"
        }).Should().Be("payment");
    }

    [Fact]
    public void Engine_ShouldComputeArticle190AndVatPenaltiesAccurately()
    {
        var engine = new TaxDebtCalculationEngine();
        var entries = new List<TaxStatementEntryDto>
        {
            new()
            {
                Year = "1400",
                Period = "1",
                DebtType = "مالیات",
                TxnType = "ارزیابی",
                Dir = "debit",
                Amount = 100_000_000m,
                Debit = 100_000_000m,
                Credit = 0m,
                ValueDate = "1401/01/01"
            },
            new()
            {
                Year = "1400",
                Period = "1",
                DebtType = "مالیات",
                TxnType = "انتقال بانکی",
                Dir = "credit",
                Amount = 100_000_000m,
                Debit = 0m,
                Credit = 100_000_000m,
                ValueDate = "1401/03/01" // 62 days (31 + 31)
            }
        };

        var penalties = engine.ComputePenalties(entries);
        penalties.Should().ContainSingle();
        var p = penalties[0];
        p.DelayDays.Should().Be(62);
        p.DelayMonths.Should().Be(2);
        p.RemainingDays.Should().Be(2);
        p.Rate.Should().Be(0.025m);
        p.MonthlyRows.Should().HaveCount(3); // 30, 30, 2 days
        p.Penalty.Should().Be(Math.Ceiling(100_000_000m * (0.025m / 30m) * 62m));
    }

    [Fact]
    public async Task ExcelParser_AndExporter_ShouldParseRealBook3AndGenerateValidWorkbook()
    {
        var path = FindSamplePath("Book3.xlsx");
        var parser = new TaxStatementExcelParser();

        await using var fs = File.OpenRead(path);
        var parsed = await parser.ParseAsync(fs, "Book3.xlsx");

        parsed.Entries.Should().HaveCount(85);
        parsed.NationalId.Should().Be("10100430706");
        parsed.Entries.Sum(e => e.Debit).Should().BeGreaterThan(0);
        parsed.Entries.Sum(e => e.Credit).Should().BeGreaterThan(0);

        var engine = new TaxDebtCalculationEngine();
        var groups = engine.BuildGroups(parsed.Entries, "debtType", null, null, "customOrder");
        groups.Should().NotBeEmpty();
        groups[0].DisplayName.Should().Be("مالیات");

        var exporter = new TaxDebtExcelExportService();
        var xlsxBytes = exporter.GenerateExcel(
            new UpdateTaxStatementIdentityDto
            {
                TaxpayerName = parsed.TaxpayerName,
                NationalId = parsed.NationalId
            },
            TaxDebtCalculationEngine.ComputeYearsSpan(parsed.Entries),
            parsed.Entries,
            new TaxStatementExportRequestDto { GroupBy = "debtType", ExportScope = "full" },
            engine);

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var ms = new MemoryStream(xlsxBytes);
        using var pkg = new ExcelPackage(ms);
        pkg.Workbook.Worksheets.Count.Should().BeGreaterThanOrEqualTo(2);
        pkg.Workbook.Worksheets["خلاصه تجمیعی"].Should().NotBeNull();
        pkg.Workbook.Worksheets["ریز تراکنش‌ها"].Should().NotBeNull();
    }

    [Fact]
    public void Engine_ShouldNormalizeDatesDirectionsAndSettlementFlags()
    {
        TaxDebtCalculationEngine.NormalizeDateToJalali("1402/05/10").Should().Be("1402/05/10");
        TaxDebtCalculationEngine.NormalizeDateToJalali("۱۴۰۳/۰۱/۰۵").Should().Be("1403/01/05");
        TaxDebtCalculationEngine.NormalizeDateToJalali(new DateTime(2018, 12, 9)).Should().Be("1397/09/18");
        TaxDebtCalculationEngine.NormalizeDateToJalali(43443d).Should().Be("1397/09/18");
        TaxDebtCalculationEngine.NormalizeDateToJalali("12/09/2018 00:00:00").Should().Be("1397/09/18");
        TaxDebtCalculationEngine.NormalizeDateToJalali("-").Should().Be("-");
        TaxDebtCalculationEngine.NormalizeDateToJalali(null).Should().Be("-");

        TaxDebtCalculationEngine.NormalizeDirection("DT", 100m).Should().Be("debit");
        TaxDebtCalculationEngine.NormalizeDirection("CT", 100m).Should().Be("credit");
        TaxDebtCalculationEngine.NormalizeDirection("بدهکاری", -10m).Should().Be("debit");
        TaxDebtCalculationEngine.NormalizeDirection("بستانکاری", 10m).Should().Be("credit");

        TaxDebtCalculationEngine.HasSettlement("Y").Should().BeTrue();
        TaxDebtCalculationEngine.HasSettlement("بله").Should().BeTrue();
        TaxDebtCalculationEngine.HasSettlement("N").Should().BeFalse();
        TaxDebtCalculationEngine.HasSettlement("خیر").Should().BeFalse();
        TaxDebtCalculationEngine.HasSettlement("no").Should().BeFalse();
    }

    [Fact]
    public async Task ExcelParser_ShouldParseRealPalayeshSanim53ColumnExport()
    {
        var path = FindSamplePath("پالایش.xlsx", subDir: null);
        var parser = new TaxStatementExcelParser();

        await using var fs = File.OpenRead(path);
        var parsed = await parser.ParseAsync(fs, "پالایش.xlsx");

        parsed.Entries.Should().HaveCount(14576);
        parsed.NationalId.Should().Be("14003570909");
        parsed.TaxpayerName.Should().Be("پالایش نفت آبادان");
        parsed.TaxOffice.Should().NotBeNullOrWhiteSpace();
        parsed.TaxSource.Should().Be("عوارض آلاینده های محیط زیست");

        // Ensure mapped Persian labels were chosen over raw English codes (TAXLB / ASSESS)
        parsed.Entries.Should().NotContain(e => e.DebtType == "TAXLB");
        parsed.Entries.Should().NotContain(e => e.TxnType == "ASSESS");
        parsed.Entries.Should().Contain(e => e.DebtType == "مالیات");
        parsed.Entries.Should().Contain(e => e.TxnType == "ارزیابی");
        parsed.Entries.Should().Contain(e => e.Dir == "debit");
        parsed.Entries.Should().Contain(e => e.Dir == "credit");

        // Ensure Gregorian Excel dates were converted to valid Jalali dates
        var firstEntry = parsed.Entries[0];
        TaxDebtCalculationEngine.ParseJalali(firstEntry.ValueDate).Should().NotBeNull();
        firstEntry.ValueDate.Should().Be("1397/09/18");

        parsed.Entries.Sum(e => e.Debit).Should().BeGreaterThan(0);
        parsed.Entries.Sum(e => e.Credit).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task PdfParser_ShouldParseRealRtPdfMetadataAndAllRows()
    {
        var path = FindSamplePath("Rt.pdf");
        var parser = new TaxStatementPdfParser();

        await using var fs = File.OpenRead(path);
        var parsed = await parser.ParseAsync(fs, "Rt.pdf");

        _output.WriteLine($"TaxpayerName: {parsed.TaxpayerName}");
        _output.WriteLine($"NationalId: {parsed.NationalId}");
        _output.WriteLine($"EconomicCode: {parsed.EconomicCode}");
        _output.WriteLine($"TaxSource: {parsed.TaxSource}");
        _output.WriteLine($"TaxOffice: {parsed.TaxOffice}");
        _output.WriteLine($"Rows count: {parsed.Entries.Count}");
        foreach (var sample in parsed.Entries.Take(5))
        {
            _output.WriteLine($"Row {sample.RowOrder} (#{sample.TxnId}): Date={sample.ValueDate} Year={sample.Year} Period={sample.Period} DebtType={sample.DebtType} TxnType={sample.TxnType} Dr={sample.Debit} Cr={sample.Credit} Entity={sample.Entity} Desc={sample.Desc}");
        }

        parsed.Entries.Should().HaveCount(193);
        parsed.NationalId.Should().Be("10420356788");
        parsed.TaxpayerName.Should().Contain("پدیده");
        parsed.TaxSource.Should().Contain("مالیات");
        parsed.Entries.Should().OnlyContain(e => System.Text.RegularExpressions.Regex.IsMatch(e.Year, @"^1[34]\d{2}$"));
        parsed.Entries.Should().OnlyContain(e => e.ValueDate == "-" || System.Text.RegularExpressions.Regex.IsMatch(e.ValueDate, @"^1[34]\d{2}/\d{2}/\d{2}$"));
    }

    private static byte[] BuildSyntheticExcel(params (string NationalId, string Name, string DebtType, string Year, decimal Debit, decimal Credit, string Date)[] rows)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var pkg = new ExcelPackage();
        var ws = pkg.Workbook.Worksheets.Add("Sheet1");
        ws.Cells[1, 1].Value = "شناسه ملی";
        ws.Cells[1, 2].Value = "نام مؤدی";
        ws.Cells[1, 3].Value = "نوع بدهی";
        ws.Cells[1, 4].Value = "نوع تراکنش";
        ws.Cells[1, 5].Value = "سال مالیاتی";
        ws.Cells[1, 6].Value = "بدهکار";
        ws.Cells[1, 7].Value = "بستانکار";
        ws.Cells[1, 8].Value = "تاریخ ارزش";
        ws.Cells[1, 9].Value = "شرح پرداخت";

        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            int rowIdx = i + 2;
            ws.Cells[rowIdx, 1].Value = r.NationalId;
            ws.Cells[rowIdx, 2].Value = r.Name;
            ws.Cells[rowIdx, 3].Value = r.DebtType;
            ws.Cells[rowIdx, 4].Value = r.Credit > 0 ? "انتقال بانکی" : "اظهارنامه";
            ws.Cells[rowIdx, 5].Value = r.Year;
            ws.Cells[rowIdx, 6].Value = r.Debit;
            ws.Cells[rowIdx, 7].Value = r.Credit;
            ws.Cells[rowIdx, 8].Value = r.Date;
            ws.Cells[rowIdx, 9].Value = $"توضیح {i + 1}";
        }

        return pkg.GetAsByteArray();
    }

    private static (SqliteConnection Conn, TaxSummaryDbContext Ctx, TaxDebtAnalysisService Service, Mock<ISqlServerReportService> SqlMock) CreateTestService()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<TaxSummaryDbContext>()
            .UseSqlite(conn)
            .Options;
        var ctx = new TaxSummaryDbContext(options);
        ctx.Database.EnsureCreated();

        var repo = new TaxDebtRepository(ctx);
        var sqlMock = new Mock<ISqlServerReportService>();
        var service = new TaxDebtAnalysisService(
            repo,
            sqlMock.Object,
            new TaxStatementExcelParser(),
            new TaxStatementPdfParser(),
            new TaxDebtExcelExportService(),
            new TaxDebtCalculationEngine());

        return (conn, ctx, service, sqlMock);
    }

    [Fact]
    public async Task ExcelParser_ParseGroupedAsync_ShouldSplitMultiTaxpayerSheetAndKeepBook3Single()
    {
        var parser = new TaxStatementExcelParser();

        var bytes = BuildSyntheticExcel(
            ("10100430706", "شرکت نمونه اول", "مالیات", "1401", 1_000_000m, 0m, "1402/01/15"),
            ("10100430706", "شرکت نمونه اول", "مالیات", "1401", 0m, 400_000m, "1402/03/20"),
            ("10100430714", "شرکت نمونه دوم", "مالیات ارزش افزوده", "1402", 2_500_000m, 0m, "1402/05/10"),
            ("10100430714", "شرکت نمونه دوم", "جریمه دیر کرد پرداخت", "1402", 300_000m, 0m, "1402/05/10"));

        await using (var ms = new MemoryStream(bytes))
        {
            var grouped = await parser.ParseGroupedAsync(ms, "multi.xlsx", splitByTaxpayer: true);
            grouped.Should().HaveCount(2);
            grouped.Select(g => g.NationalId).Should().BeEquivalentTo(new[] { "10100430706", "10100430714" });

            var first = grouped.Single(g => g.NationalId == "10100430706");
            first.TaxpayerName.Should().Be("شرکت نمونه اول");
            first.Entries.Should().HaveCount(2);
            first.Entries.Should().OnlyContain(e => e.RowNationalId == "10100430706");
        }

        // Single-taxpayer real Book3.xlsx should remain 1 dossier even when splitByTaxpayer is true
        await using (var book3 = File.OpenRead(FindSamplePath("Book3.xlsx")))
        {
            var groupedBook3 = await parser.ParseGroupedAsync(book3, "Book3.xlsx", splitByTaxpayer: true);
            groupedBook3.Should().HaveCount(1);
            groupedBook3[0].Entries.Should().HaveCount(85);
        }
    }

    [Fact]
    public async Task Service_ImportMultipleFilesAsync_ShouldSupportSplittingAndDuplicateStrategies()
    {
        var (conn, ctx, service, _) = CreateTestService();
        using var _conn = conn;
        using var _ctx = ctx;

        var initialBytes = BuildSyntheticExcel(
            ("10100430706", "شرکت الف", "مالیات", "1401", 500_000m, 0m, "1402/01/10"),
            ("10100430714", "شرکت ب", "مالیات", "1401", 800_000m, 0m, "1402/01/10"));

        await using var s1 = new MemoryStream(initialBytes);
        var batch1 = await service.ImportMultipleFilesAsync(
            new[] { ((Stream)s1, "batch1.xlsx") },
            userId: null,
            saveDossier: true,
            splitByTaxpayer: true,
            duplicateStrategy: "ReplaceByNationalId");

        batch1.IsSuccess.Should().BeTrue();
        batch1.Value!.DossiersCreated.Should().Be(2);
        batch1.Value.DossiersUpdated.Should().Be(0);

        // Replace 10100430706 & verify existing 10100430714 stays intact
        var replaceBytes = BuildSyntheticExcel(
            ("10100430706", "شرکت الف", "مالیات", "1402", 900_000m, 0m, "1402/04/10"),
            ("10100430706", "شرکت الف", "مالیات", "1402", 0m, 200_000m, "1402/06/10"));

        await using var s2 = new MemoryStream(replaceBytes);
        var batch2 = await service.ImportMultipleFilesAsync(
            new[] { ((Stream)s2, "replace_706.xlsx") },
            userId: null,
            saveDossier: true,
            splitByTaxpayer: true,
            duplicateStrategy: "ReplaceByNationalId");

        batch2.IsSuccess.Should().BeTrue();
        batch2.Value!.DossiersCreated.Should().Be(0);
        batch2.Value.DossiersUpdated.Should().Be(1);
        batch2.Value.Outcomes[0].Action.Should().Be("Replaced");

        // Append to 10100430714
        var appendBytes = BuildSyntheticExcel(
            ("10100430714", "شرکت ب", "مالیات", "1402", 0m, 300_000m, "1402/07/01"));

        await using var s3 = new MemoryStream(appendBytes);
        var batch3 = await service.ImportMultipleFilesAsync(
            new[] { ((Stream)s3, "append_714.xlsx") },
            userId: null,
            saveDossier: true,
            splitByTaxpayer: true,
            duplicateStrategy: "AppendByNationalId");

        batch3.IsSuccess.Should().BeTrue();
        batch3.Value!.DossiersUpdated.Should().Be(1);
        batch3.Value.Outcomes[0].Action.Should().Be("Appended");

        var listRes = await service.GetDossiersAsync(null);
        listRes.IsSuccess.Should().BeTrue();
        listRes.Value.Should().HaveCount(2);
        listRes.Value!.Single(d => d.NationalId == "10100430706").TotalRowCount.Should().Be(2);
        listRes.Value.Single(d => d.NationalId == "10100430714").TotalRowCount.Should().Be(2);

        // Batch delete one dossier
        var targetId = listRes.Value.Single(d => d.NationalId == "10100430706").Id;
        var delRes = await service.DeleteDossiersBatchAsync(new List<Guid> { targetId });
        delRes.IsSuccess.Should().BeTrue();
        delRes.Value.Should().Be(1);
    }

    [Fact]
    public async Task Service_SqlBatchAndSelectiveSyncFromExcel_ShouldUpdateOnlyExcelNationalIds()
    {
        var (conn, ctx, service, sqlMock) = CreateTestService();
        using var _conn = conn;
        using var _ctx = ctx;

        var connId = Guid.NewGuid();
        var mapping = new Dictionary<string, string>
        {
            ["nationalId"] = "NationalId",
            ["taxpayerName"] = "TaxpayerName",
            ["debtType"] = "DebtType",
            ["txnType"] = "TxnType",
            ["year"] = "TaxYear",
            ["debit"] = "Debit",
            ["credit"] = "Credit",
            ["valueDate"] = "ValueDate"
        };

        var sqlRows = new List<Dictionary<string, object?>>
        {
            new() { ["NationalId"] = "10100430706", ["TaxpayerName"] = "مؤدی ۷۰۶", ["DebtType"] = "مالیات", ["TxnType"] = "اظهارنامه", ["TaxYear"] = "1401", ["Debit"] = 1000m, ["Credit"] = 0m, ["ValueDate"] = "1402/01/01" },
            new() { ["NationalId"] = "10100430714", ["TaxpayerName"] = "مؤدی ۷۱۴", ["DebtType"] = "مالیات", ["TxnType"] = "اظهارنامه", ["TaxYear"] = "1401", ["Debit"] = 2000m, ["Credit"] = 0m, ["ValueDate"] = "1402/01/01" }
        };

        sqlMock
            .Setup(s => s.ExecuteReadOnlyMultiFilterQueryAsync(
                connId, "TableOrView", "dbo", "TaxStmt", null,
                It.IsAny<string?>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success((new List<string> { "NationalId", "TaxpayerName" }, sqlRows)));

        var sqlBatchRes = await service.ImportFromSqlServerBatchAsync(new SqlStatementImportRequestDto
        {
            ConnectionId = connId,
            QueryMode = "TableOrView",
            SchemaName = "dbo",
            ObjectName = "TaxStmt",
            ColumnMapping = mapping,
            SelectedNationalIds = new List<string> { "10100430706", "10100430714" },
            SaveDossier = true,
            SplitByTaxpayer = true,
            DuplicateStrategy = "ReplaceByNationalId"
        }, userId: null, userRole: "Admin");

        sqlBatchRes.IsSuccess.Should().BeTrue();
        sqlBatchRes.Value!.DossiersCreated.Should().Be(2);

        // Save SQL statement source
        var saveSrcRes = await service.SaveSqlSourceAsync(new SaveTaxSqlStatementSourceDto
        {
            Title = "جدول بدهی آزمایشی",
            ConnectionId = connId,
            QueryMode = "TableOrView",
            SchemaName = "dbo",
            ObjectName = "TaxStmt",
            ColumnMapping = mapping
        }, userId: null, userRole: "Admin");

        saveSrcRes.IsSuccess.Should().BeTrue();
        var srcId = saveSrcRes.Value!.Id;

        sqlMock
            .Setup(s => s.ExecuteTaxStatementSqlSyncAsync(
                connId, "dbo", "TaxStmt",
                It.IsAny<Dictionary<string, string>>(),
                "NationalIdOnly",
                It.Is<List<string>>(nids => nids.Count == 1 && nids[0] == "10100430706"),
                It.Is<List<TaxStatementEntryDto>>(rows => rows.Count == 2),
                It.IsAny<Guid?>(), "admin", It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExecuteSqlSyncFromExcelResultDto
            {
                Success = true,
                Message = "OK",
                AffectedNationalIdsCount = 1,
                DeletedSqlRows = 1,
                InsertedSqlRows = 2
            }));

        var syncRes = await service.ExecuteSqlSyncFromExcelAsync(new ExecuteSqlSyncFromExcelRequestDto
        {
            SqlSourceId = srcId,
            ScopeMode = "NationalIdOnly",
            ConfirmedNationalIds = new List<string> { "10100430706" },
            AlsoUpdateLocalDossiers = true,
            Entries = new List<TaxStatementEntryDto>
            {
                new() { RowOrder = 1, RowNationalId = "10100430706", RowTaxpayerName = "مؤدی ۷۰۶ جدید", DebtType = "مالیات", TxnType = "اظهارنامه", Year = "1402", Debit = 5000m, Credit = 0m, Dir = "debit", Amount = 5000m, ValueDate = "1402/02/01" },
                new() { RowOrder = 2, RowNationalId = "10100430706", RowTaxpayerName = "مؤدی ۷۰۶ جدید", DebtType = "مالیات", TxnType = "انتقال بانکی", Year = "1402", Debit = 0m, Credit = 1500m, Dir = "credit", Amount = 1500m, ValueDate = "1402/04/01" }
            }
        }, userId: null, username: "admin", ipAddress: "127.0.0.1");

        syncRes.IsSuccess.Should().BeTrue();
        syncRes.Value!.AffectedNationalIdsCount.Should().Be(1);
        syncRes.Value.DeletedSqlRows.Should().Be(1);
        syncRes.Value.InsertedSqlRows.Should().Be(2);
        syncRes.Value.LocalDossiersUpdated.Should().Be(1);

        var dossiersAfter = (await service.GetDossiersAsync(null)).Value!;
        dossiersAfter.Single(d => d.NationalId == "10100430706").TotalRowCount.Should().Be(2);
        dossiersAfter.Single(d => d.NationalId == "10100430706").TotalDebit.Should().Be(5000m);
        dossiersAfter.Single(d => d.NationalId == "10100430714").TotalRowCount.Should().Be(1); // untouched!
        dossiersAfter.Single(d => d.NationalId == "10100430714").TotalDebit.Should().Be(2000m);
    }
}
