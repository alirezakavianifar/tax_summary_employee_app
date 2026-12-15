using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services.Reporting;

public class TaxpayerDrilldownService : ITaxpayerDrilldownService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly TaxSummaryDbContext _db;
    private readonly IReportingRepository _reportingRepository;
    private readonly IExecutiveReportingService _executiveReportingService;
    private readonly ISqlServerReportService _sqlServerReportService;
    private readonly ILogger<TaxpayerDrilldownService> _logger;

    public TaxpayerDrilldownService(
        TaxSummaryDbContext db,
        IReportingRepository reportingRepository,
        IExecutiveReportingService executiveReportingService,
        ISqlServerReportService sqlServerReportService,
        ILogger<TaxpayerDrilldownService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _reportingRepository = reportingRepository ?? throw new ArgumentNullException(nameof(reportingRepository));
        _executiveReportingService = executiveReportingService ?? throw new ArgumentNullException(nameof(executiveReportingService));
        _sqlServerReportService = sqlServerReportService ?? throw new ArgumentNullException(nameof(sqlServerReportService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<TaxpayerDirectoryResultDto>> GetDirectoryAsync(
        string reportCode,
        TaxpayerDirectoryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var ctxRes = await ResolveContextAsync(reportCode, userRole, ct);
        if (ctxRes.IsFailure)
            return Result.Failure<TaxpayerDirectoryResultDto>(ctxRes.Error);

        var ctx = ctxRes.Value!;
        request ??= new TaxpayerDirectoryQueryRequestDto();

        if (ctx.SourceKind == "SqlServer")
        {
            return await _sqlServerReportService.QuerySqlServerDrilldownDirectoryAsync(
                ctx.Report.Code,
                request,
                ctx.ResolvedConfig,
                ctx.Columns,
                userAssignedOfficeIds,
                ct);
        }

        if (ctx.SourceKind == "Excel")
        {
            return await QuerySqliteDirectoryAsync(ctx, request, ct);
        }

        return await QuerySystemDirectoryAsync(ctx, request, userAssignedOfficeIds, userRole, ct);
    }

    public async Task<Result<TaxpayerSummaryResultDto>> GetSummaryAsync(
        string reportCode,
        TaxpayerSummaryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var ctxRes = await ResolveContextAsync(reportCode, userRole, ct);
        if (ctxRes.IsFailure)
            return Result.Failure<TaxpayerSummaryResultDto>(ctxRes.Error);

        var ctx = ctxRes.Value!;
        request ??= new TaxpayerSummaryQueryRequestDto();

        if (ctx.SourceKind == "SqlServer")
        {
            return await _sqlServerReportService.QuerySqlServerDrilldownSummaryAsync(
                ctx.Report.Code,
                request,
                ctx.ResolvedConfig,
                ctx.Columns,
                userAssignedOfficeIds,
                ct);
        }

        if (ctx.SourceKind == "Excel")
        {
            return await QuerySqliteSummaryAsync(ctx, request, ct);
        }

        return await QuerySystemSummaryAsync(ctx, request, userAssignedOfficeIds, userRole, ct);
    }

    public async Task<Result<TaxpayerDetailResultDto>> GetDetailsAsync(
        string reportCode,
        TaxpayerDetailQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var ctxRes = await ResolveContextAsync(reportCode, userRole, ct);
        if (ctxRes.IsFailure)
            return Result.Failure<TaxpayerDetailResultDto>(ctxRes.Error);

        var ctx = ctxRes.Value!;
        request ??= new TaxpayerDetailQueryRequestDto();

        if (ctx.SourceKind == "SqlServer")
        {
            return await _sqlServerReportService.QuerySqlServerDrilldownDetailsAsync(
                ctx.Report.Code,
                request,
                ctx.ResolvedConfig,
                ctx.Columns,
                userAssignedOfficeIds,
                ct);
        }

        if (ctx.SourceKind == "Excel")
        {
            return await QuerySqliteDetailsAsync(ctx, request, ct);
        }

        return await QuerySystemDetailsAsync(ctx, request, userAssignedOfficeIds, userRole, ct);
    }

    public async Task<Result<(byte[] Content, string FileName)>> ExportCsvAsync(
        string reportCode,
        TaxpayerDrilldownExportRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var viewType = (request?.ViewType ?? "summary").Trim().ToLowerInvariant();
        if (viewType == "directory")
        {
            var dirQuery = request?.DirectoryQuery ?? new TaxpayerDirectoryQueryRequestDto();
            dirQuery.PageNumber = 1;
            dirQuery.PageSize = 50000;
            var dirRes = await GetDirectoryAsync(reportCode, dirQuery, userAssignedOfficeIds, userRole, ct);
            if (dirRes.IsFailure)
                return Result.Failure<(byte[], string)>(dirRes.Error);

            var data = dirRes.Value!;
            var headers = new[]
            {
                "نام اداره سنیم",
                "نام مودی",
                "تین سنیم مودی",
                "تعداد کل پرونده‌ها",
                $"تعداد {data.ResolvedConfig.GroupALabel}",
                $"تعداد {data.ResolvedConfig.GroupBLabel}"
            };

            var lines = new List<string>(data.Items.Count + 1)
            {
                string.Join(",", headers.Select(EscapeCsv))
            };
            foreach (var item in data.Items)
            {
                lines.Add(string.Join(",", new[]
                {
                    EscapeCsv(item.Office),
                    EscapeCsv(item.TaxpayerName),
                    EscapeCsv(item.Tin),
                    EscapeCsv(item.TotalCount.ToString(CultureInfo.InvariantCulture)),
                    EscapeCsv(item.GroupACount.ToString(CultureInfo.InvariantCulture)),
                    EscapeCsv(item.GroupBCount.ToString(CultureInfo.InvariantCulture))
                }));
            }

            var bytes = EncodeUtf8WithBom(string.Join("\r\n", lines));
            return Result.Success((bytes, $"فهرست_مودیان_{reportCode}.csv"));
        }

        if (viewType == "summary")
        {
            var sumQuery = request?.SummaryQuery ?? new TaxpayerSummaryQueryRequestDto();
            sumQuery.PageNumber = 1;
            sumQuery.PageSize = 50000;
            var sumRes = await GetSummaryAsync(reportCode, sumQuery, userAssignedOfficeIds, userRole, ct);
            if (sumRes.IsFailure)
                return Result.Failure<(byte[], string)>(sumRes.Error);

            var data = sumRes.Value!;
            var bytes = BuildRowsCsv(data.Columns, data.Rows);
            var fileName = !string.IsNullOrWhiteSpace(sumQuery.SelectedTin)
                ? $"خلاصه_پرونده_{sumQuery.SelectedTin}.csv"
                : $"گزارش_خلاصه_مودیان_{reportCode}.csv";
            return Result.Success((bytes, fileName));
        }

        if (viewType is "groupa" or "groupb")
        {
            var detQuery = request?.DetailQuery ?? new TaxpayerDetailQueryRequestDto();
            detQuery.PageNumber = 1;
            detQuery.PageSize = 50000;
            var detRes = await GetDetailsAsync(reportCode, detQuery, userAssignedOfficeIds, userRole, ct);
            if (detRes.IsFailure)
                return Result.Failure<(byte[], string)>(detRes.Error);

            var data = detRes.Value!;
            var isA = viewType == "groupa";
            var cols = isA ? data.GroupAColumns : data.GroupBColumns;
            var rows = isA ? data.GroupARows : data.GroupBRows;
            var bytes = BuildRowsCsv(cols, rows);
            var suffix = $"{detQuery.Tin}_{detQuery.TaxSource}_{detQuery.FiscalYear}".Trim('_');
            var prefix = isA ? "جزئیات_قطعی" : "جزئیات_سایر_وضعیتها";
            return Result.Success((bytes, $"{prefix}_{suffix}.csv"));
        }

        return Result.Failure<(byte[], string)>("نوع خروجی درخواستی معتبر نیست.");
    }

    #region Context Resolution

    private sealed class DrilldownContext
    {
        public required ReportDefinition Report { get; init; }
        public required string SourceKind { get; init; }
        public required CustomDatasetConfigJsonDto? Config { get; init; }
        public required List<CustomDatasetColumnDto> Columns { get; init; }
        public required TaxpayerDrilldownConfigDto ResolvedConfig { get; init; }
    }

    private async Task<Result<DrilldownContext>> ResolveContextAsync(
        string reportCode,
        string? userRole,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reportCode))
            return Result.Failure<DrilldownContext>("کد گزارش الزامی است.");

        var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode.Trim().ToUpperInvariant(), ct);
        if (report == null)
            return Result.Failure<DrilldownContext>($"گزارش با کد '{reportCode}' یافت نشد.");

        var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
        if (!report.IsActive && !isAdmin)
            return Result.Failure<DrilldownContext>("این گزارش غیرفعال شده است.");

        if (report.IsExpired && !isAdmin)
            return Result.Failure<DrilldownContext>("مهلت اعتبار این گزارش به پایان رسیده است.");

        if (!string.IsNullOrWhiteSpace(report.RequiredRole) && !isAdmin)
        {
            var allowedRoles = report.RequiredRole
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (string.IsNullOrWhiteSpace(userRole) ||
                !allowedRoles.Contains(userRole, StringComparer.OrdinalIgnoreCase))
            {
                return Result.Failure<DrilldownContext>("شما مجوز دسترسی به این گزارش را ندارید.");
            }
        }

        var sourceKind = ExecutiveReportingService.DetermineSourceKind(report);
        var viewSettings = ExecutiveReportingService.ParseViewSettingsFromJson(report.ConfigurationJson);
        var capabilities = ExecutiveReportingService.ResolveCapabilities(report, sourceKind, report.ConfigurationJson, viewSettings);

        if (!capabilities.ShowTaxpayerDrilldownTab)
            return Result.Failure<DrilldownContext>("نمای سلسله‌مراتبی تفکیک مودیان برای این گزارش فعال نشده است.");

        CustomDatasetConfigJsonDto? customConfig = null;
        List<CustomDatasetColumnDto> columns = new();
        if (!string.IsNullOrWhiteSpace(report.ConfigurationJson))
        {
            try
            {
                customConfig = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
                if (customConfig?.Columns != null && customConfig.Columns.Count > 0)
                    columns = customConfig.Columns;
            }
            catch
            {
                // Fallback below
            }
        }

        if (columns.Count == 0)
        {
            columns = ExecutiveReportingService.ParseColumnsFromConfigurationJson(report.ConfigurationJson)
                .Select(c => new CustomDatasetColumnDto
                {
                    FieldName = c.FieldName,
                    PersianLabel = c.PersianLabel,
                    OriginalHeader = c.PersianLabel,
                    DataType = c.DataType,
                    IsVisible = c.IsVisible,
                    IsSortable = c.IsSortable,
                    HasAggregateSum = c.HasAggregateSum,
                    Aggregate = c.Aggregate,
                    Alignment = c.Alignment,
                    DisplayOrder = c.DisplayOrder
                })
                .ToList();
        }

        var resolvedConfig = TaxpayerDrilldownFieldResolver.ResolveConfig(columns, viewSettings?.TaxpayerDrilldownConfig);

        return Result.Success(new DrilldownContext
        {
            Report = report,
            SourceKind = sourceKind,
            Config = customConfig,
            Columns = columns,
            ResolvedConfig = resolvedConfig
        });
    }

    #endregion

    #region SQLite (Excel Custom Dataset) Execution

    private async Task<Result<TaxpayerDirectoryResultDto>> QuerySqliteDirectoryAsync(
        DrilldownContext ctx,
        TaxpayerDirectoryQueryRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var tableName = ctx.Config?.DatasetTableName;
            if (string.IsNullOrWhiteSpace(tableName))
                return Result.Failure<TaxpayerDirectoryResultDto>("جدول داده‌های این گزارش یافت نشد.");

            var conn = (SqliteConnection)_db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);

            var cfg = ctx.ResolvedConfig;
            var tinExpr = cfg.TinField != null ? BuildSqliteNormExpr(cfg.TinField, "بدون-تین") : "'بدون-تین'";
            var nameExpr = cfg.TaxpayerNameField != null ? BuildSqliteNormExpr(cfg.TaxpayerNameField, "بدون نام") : "'بدون نام'";
            var officeExpr = cfg.OfficeField != null ? BuildSqliteNormExpr(cfg.OfficeField, "-") : "'-'";
            var principalExpr = cfg.PrincipalBalanceField != null ? BuildSqliteNumericExpr(cfg.PrincipalBalanceField) : "0";
            var totalBalExpr = cfg.TotalBalanceField != null ? BuildSqliteNumericExpr(cfg.TotalBalanceField) : "0";

            var (groupACond, kwParams) = BuildSqliteGroupAPredicate(cfg.StatusField, cfg.GroupAStatusKeywords, "kw_dir");

            // 1. Overall stats across entire dataset
            var stats = new TaxpayerDrilldownStatsDto
            {
                GroupALabel = cfg.GroupALabel,
                GroupBLabel = cfg.GroupBLabel
            };
            using (var statsCmd = conn.CreateCommand())
            {
                statsCmd.CommandText = $@"
                    SELECT
                        COUNT(1),
                        COUNT(DISTINCT NULLIF({tinExpr}, 'بدون-تین')),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END),
                        COALESCE(SUM({principalExpr}), 0),
                        COALESCE(SUM({totalBalExpr}), 0)
                    FROM [{tableName}];";
                foreach (var p in kwParams) statsCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));

                using var rdr = await statsCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    stats.TotalCases = rdr.IsDBNull(0) ? 0 : Convert.ToInt32(rdr.GetValue(0));
                    stats.UniqueTaxpayers = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                    stats.GroupACount = rdr.IsDBNull(2) ? 0 : Convert.ToInt32(rdr.GetValue(2));
                    stats.GroupBCount = Math.Max(0, stats.TotalCases - stats.GroupACount);
                    stats.TotalPrincipalBalance = rdr.IsDBNull(3) ? 0m : Convert.ToDecimal(rdr.GetValue(3));
                    stats.TotalBalanceWithOrder = rdr.IsDBNull(4) ? 0m : Convert.ToDecimal(rdr.GetValue(4));
                }
            }

            // 2. Available offices
            var availableOffices = cfg.OfficeField != null
                ? await GetSqliteDistinctColumnValuesAsync(conn, tableName, cfg.OfficeField, ct)
                : new List<string>();

            // 3. Directory filters
            var whereParts = new List<string> { "1=1" };
            var sqlParams = new List<SqliteParameter>();
            foreach (var kp in kwParams) sqlParams.Add(new SqliteParameter(kp.ParameterName, kp.Value));

            if (!string.IsNullOrWhiteSpace(request.OfficeFilter) && cfg.OfficeField != null)
            {
                whereParts.Add($"{officeExpr} = @DirOffice");
                sqlParams.Add(new SqliteParameter("@DirOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter)));
            }

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var q = $"%{TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm)}%";
                whereParts.Add($"({officeExpr} LIKE @DirSearch OR {nameExpr} LIKE @DirSearch OR {tinExpr} LIKE @DirSearch)");
                sqlParams.Add(new SqliteParameter("@DirSearch", q));
            }

            var whereSql = string.Join(" AND ", whereParts);

            // 4. Total grouped count
            int totalGroupedCount;
            using (var cntCmd = conn.CreateCommand())
            {
                cntCmd.CommandText = $@"
                    SELECT COUNT(1) FROM (
                        SELECT 1 FROM [{tableName}] WHERE {whereSql} GROUP BY {tinExpr}, {officeExpr}
                    );";
                foreach (var p in sqlParams) cntCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                totalGroupedCount = Convert.ToInt32(await cntCmd.ExecuteScalarAsync(ct));
            }

            // 5. Paged grouped rows
            var page = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, 500);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalGroupedCount / (double)pageSize));
            if (page > totalPages) page = totalPages;
            var offset = (page - 1) * pageSize;

            var sortSql = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => $"TaxpayerName {(request.SortDescending ? "DESC" : "ASC")}",
                "office" => $"Office {(request.SortDescending ? "DESC" : "ASC")}",
                "tin" => $"Tin {(request.SortDescending ? "DESC" : "ASC")}",
                "groupa" => $"GroupACount {(request.SortDescending ? "DESC" : "ASC")}",
                "groupb" => $"(COUNT(1) - SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END)) {(request.SortDescending ? "DESC" : "ASC")}",
                _ => $"TotalCount {(request.SortDescending ? "DESC" : "ASC")}, TaxpayerName ASC"
            };

            var items = new List<TaxpayerDirectoryItemDto>();
            using (var dataCmd = conn.CreateCommand())
            {
                dataCmd.CommandText = $@"
                    SELECT
                        {officeExpr} AS Office,
                        MAX({nameExpr}) AS TaxpayerName,
                        {tinExpr} AS Tin,
                        COUNT(1) AS TotalCount,
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END) AS GroupACount,
                        COALESCE(SUM({principalExpr}), 0) AS PrincipalBalanceSum,
                        COALESCE(SUM({totalBalExpr}), 0) AS TotalBalanceSum
                    FROM [{tableName}]
                    WHERE {whereSql}
                    GROUP BY {tinExpr}, {officeExpr}
                    ORDER BY {sortSql}
                    LIMIT @PageSize OFFSET @Offset;";
                foreach (var p in sqlParams) dataCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                dataCmd.Parameters.Add(new SqliteParameter("@PageSize", pageSize));
                dataCmd.Parameters.Add(new SqliteParameter("@Offset", offset));

                using var rdr = await dataCmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var totalCnt = Convert.ToInt32(rdr.GetValue(3));
                    var gaCnt = rdr.IsDBNull(4) ? 0 : Convert.ToInt32(rdr.GetValue(4));
                    items.Add(new TaxpayerDirectoryItemDto
                    {
                        Office = rdr.IsDBNull(0) ? "-" : rdr.GetString(0),
                        TaxpayerName = rdr.IsDBNull(1) ? "بدون نام" : rdr.GetString(1),
                        Tin = rdr.IsDBNull(2) ? "بدون-تین" : rdr.GetString(2),
                        TotalCount = totalCnt,
                        GroupACount = gaCnt,
                        GroupBCount = Math.Max(0, totalCnt - gaCnt),
                        PrincipalBalanceSum = rdr.IsDBNull(5) ? 0m : Convert.ToDecimal(rdr.GetValue(5)),
                        TotalBalanceSum = rdr.IsDBNull(6) ? 0m : Convert.ToDecimal(rdr.GetValue(6))
                    });
                }
            }

            return Result.Success(new TaxpayerDirectoryResultDto
            {
                Stats = stats,
                Items = items,
                TotalCount = totalGroupedCount,
                PageNumber = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                AvailableOffices = availableOffices,
                ResolvedConfig = cfg
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQLite drill-down directory for '{ReportCode}'", ctx.Report.Code);
            return Result.Failure<TaxpayerDirectoryResultDto>($"خطا در دریافت فهرست مودیان: {ex.Message}");
        }
    }

    private async Task<Result<TaxpayerSummaryResultDto>> QuerySqliteSummaryAsync(
        DrilldownContext ctx,
        TaxpayerSummaryQueryRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var tableName = ctx.Config?.DatasetTableName;
            if (string.IsNullOrWhiteSpace(tableName))
                return Result.Failure<TaxpayerSummaryResultDto>("جدول داده‌های این گزارش یافت نشد.");

            var conn = (SqliteConnection)_db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);

            var cfg = ctx.ResolvedConfig;
            var colByField = ctx.Columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            var tinExpr = cfg.TinField != null ? BuildSqliteNormExpr(cfg.TinField, "بدون-تین") : "'بدون-تین'";
            var nameExpr = cfg.TaxpayerNameField != null ? BuildSqliteNormExpr(cfg.TaxpayerNameField, "بدون نام") : "'بدون نام'";
            var officeExpr = cfg.OfficeField != null ? BuildSqliteNormExpr(cfg.OfficeField, "-") : "'-'";
            var sourceExpr = cfg.TaxSourceField != null ? BuildSqliteNormExpr(cfg.TaxSourceField, "") : "''";
            var yearExpr = cfg.FiscalYearField != null ? BuildSqliteNormExpr(cfg.FiscalYearField, "") : "''";
            var statusExpr = cfg.StatusField != null ? BuildSqliteNormExpr(cfg.StatusField, "") : "''";
            var principalExpr = cfg.PrincipalBalanceField != null ? BuildSqliteNumericExpr(cfg.PrincipalBalanceField) : "0";
            var totalBalExpr = cfg.TotalBalanceField != null ? BuildSqliteNumericExpr(cfg.TotalBalanceField) : "0";

            var (groupACond, kwParams) = BuildSqliteGroupAPredicate(cfg.StatusField, cfg.GroupAStatusKeywords, "kw_sum");

            // 1. Taxpayer Banner when scoped to SelectedTin
            TaxpayerBannerDto? banner = null;
            if (!string.IsNullOrWhiteSpace(request.SelectedTin) && cfg.TinField != null)
            {
                using var bCmd = conn.CreateCommand();
                bCmd.CommandText = $@"
                    SELECT
                        MAX({nameExpr}),
                        MAX({officeExpr}),
                        COUNT(1),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END)
                    FROM [{tableName}]
                    WHERE {tinExpr} = @BannerTin;";
                foreach (var p in kwParams) bCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                bCmd.Parameters.Add(new SqliteParameter("@BannerTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin)));

                using var rdr = await bCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    var cnt = rdr.IsDBNull(2) ? 0 : Convert.ToInt32(rdr.GetValue(2));
                    var ga = rdr.IsDBNull(3) ? 0 : Convert.ToInt32(rdr.GetValue(3));
                    banner = new TaxpayerBannerDto
                    {
                        Tin = request.SelectedTin.Trim(),
                        TaxpayerName = rdr.IsDBNull(0) ? "بدون نام" : rdr.GetString(0),
                        Office = rdr.IsDBNull(1) ? "-" : rdr.GetString(1),
                        TotalCount = cnt,
                        GroupACount = ga,
                        GroupBCount = Math.Max(0, cnt - ga)
                    };
                }
            }

            // 2. Filter dropdown options
            var filterOptions = new TaxpayerSummaryFilterOptionsDto
            {
                Offices = cfg.OfficeField != null ? await GetSqliteDistinctColumnValuesAsync(conn, tableName, cfg.OfficeField, ct) : new List<string>(),
                TaxSources = cfg.TaxSourceField != null ? await GetSqliteDistinctColumnValuesAsync(conn, tableName, cfg.TaxSourceField, ct) : new List<string>(),
                FiscalYears = (cfg.FiscalYearField != null ? await GetSqliteDistinctColumnValuesAsync(conn, tableName, cfg.FiscalYearField, ct) : new List<string>()).OrderByDescending(y => y).ToList(),
                Statuses = cfg.StatusField != null ? await GetSqliteDistinctColumnValuesAsync(conn, tableName, cfg.StatusField, ct) : new List<string>()
            };

            // 3. Summary WHERE clause
            var whereParts = new List<string> { "1=1" };
            var sqlParams = new List<SqliteParameter>();
            foreach (var kp in kwParams) sqlParams.Add(new SqliteParameter(kp.ParameterName, kp.Value));

            if (!string.IsNullOrWhiteSpace(request.SelectedTin) && cfg.TinField != null)
            {
                whereParts.Add($"{tinExpr} = @SelTin");
                sqlParams.Add(new SqliteParameter("@SelTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin)));
            }
            if (!string.IsNullOrWhiteSpace(request.OfficeFilter) && cfg.OfficeField != null)
            {
                whereParts.Add($"{officeExpr} = @SumOffice");
                sqlParams.Add(new SqliteParameter("@SumOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.TaxSourceFilter) && cfg.TaxSourceField != null)
            {
                whereParts.Add($"{sourceExpr} = @SumSource");
                sqlParams.Add(new SqliteParameter("@SumSource", TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSourceFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.FiscalYearFilter) && cfg.FiscalYearField != null)
            {
                whereParts.Add($"{yearExpr} = @SumYear");
                sqlParams.Add(new SqliteParameter("@SumYear", TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYearFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.StatusFilter) && cfg.StatusField != null)
            {
                if (request.StatusFilter == "__GROUP_A__")
                    whereParts.Add($"({groupACond})");
                else if (request.StatusFilter == "__GROUP_B__")
                    whereParts.Add($"NOT ({groupACond})");
                else
                {
                    whereParts.Add($"{statusExpr} = @SumStatus");
                    sqlParams.Add(new SqliteParameter("@SumStatus", TaxpayerDrilldownFieldResolver.NormalizePersian(request.StatusFilter)));
                }
            }

            var summaryColObjects = cfg.SummaryColumns
                .Where(f => colByField.ContainsKey(f))
                .Select(f => colByField[f])
                .ToList();
            if (summaryColObjects.Count == 0)
                summaryColObjects = ctx.Columns.Where(c => c.IsVisible).Take(10).ToList();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var q = $"%{TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm)}%";
                var searchExprs = summaryColObjects
                    .Take(12)
                    .Select(c => $"{BuildSqliteNormExpr(c.FieldName, "")} LIKE @SumSearch")
                    .ToList();
                if (searchExprs.Count > 0)
                {
                    whereParts.Add($"({string.Join(" OR ", searchExprs)})");
                    sqlParams.Add(new SqliteParameter("@SumSearch", q));
                }
            }

            var whereSql = string.Join(" AND ", whereParts);

            // 4. Stats for filtered summary
            var stats = new TaxpayerDrilldownStatsDto
            {
                GroupALabel = cfg.GroupALabel,
                GroupBLabel = cfg.GroupBLabel
            };

            using (var sCmd = conn.CreateCommand())
            {
                sCmd.CommandText = $@"
                    SELECT
                        COUNT(1),
                        COUNT(DISTINCT NULLIF({tinExpr}, 'بدون-تین')),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END),
                        COALESCE(SUM({principalExpr}), 0),
                        COALESCE(SUM({totalBalExpr}), 0)
                    FROM [{tableName}]
                    WHERE {whereSql};";
                foreach (var p in sqlParams) sCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));

                using var rdr = await sCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    stats.TotalCases = rdr.IsDBNull(0) ? 0 : Convert.ToInt32(rdr.GetValue(0));
                    stats.UniqueTaxpayers = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                    stats.GroupACount = rdr.IsDBNull(2) ? 0 : Convert.ToInt32(rdr.GetValue(2));
                    stats.GroupBCount = Math.Max(0, stats.TotalCases - stats.GroupACount);
                    stats.TotalPrincipalBalance = rdr.IsDBNull(3) ? 0m : Convert.ToDecimal(rdr.GetValue(3));
                    stats.TotalBalanceWithOrder = rdr.IsDBNull(4) ? 0m : Convert.ToDecimal(rdr.GetValue(4));
                }
            }

            // 5. Paged data rows
            var page = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, 500);
            var totalPages = Math.Max(1, (int)Math.Ceiling(stats.TotalCases / (double)pageSize));
            if (page > totalPages) page = totalPages;
            var offset = (page - 1) * pageSize;

            string sortSql = "_row_id ASC";
            if (!string.IsNullOrWhiteSpace(request.SortBy) && colByField.ContainsKey(request.SortBy))
            {
                sortSql = $"[{colByField[request.SortBy].FieldName}] {(request.SortDescending ? "DESC" : "ASC")}";
            }
            else if (!string.IsNullOrWhiteSpace(ctx.Config?.DefaultSortField) && colByField.ContainsKey(ctx.Config.DefaultSortField))
            {
                sortSql = $"[{colByField[ctx.Config.DefaultSortField].FieldName}] {(ctx.Config.DefaultSortDescending ? "DESC" : "ASC")}";
            }

            var selectCols = string.Join(", ", summaryColObjects.Select(c => $"[{c.FieldName}]"));
            var rows = new List<Dictionary<string, object?>>();

            using (var dCmd = conn.CreateCommand())
            {
                dCmd.CommandText = $@"
                    SELECT {selectCols}
                    FROM [{tableName}]
                    WHERE {whereSql}
                    ORDER BY {sortSql}
                    LIMIT @PageSize OFFSET @Offset;";
                foreach (var p in sqlParams) dCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                dCmd.Parameters.Add(new SqliteParameter("@PageSize", pageSize));
                dCmd.Parameters.Add(new SqliteParameter("@Offset", offset));

                using var rdr = await dCmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < summaryColObjects.Count; i++)
                    {
                        var col = summaryColObjects[i];
                        row[col.FieldName] = rdr.IsDBNull(i)
                            ? null
                            : CustomDatasetFieldHelper.FormatTypedValue(rdr.GetValue(i), col.DataType);
                    }
                    rows.Add(row);
                }
            }

            return Result.Success(new TaxpayerSummaryResultDto
            {
                Stats = stats,
                TaxpayerBanner = banner,
                Columns = TaxpayerDrilldownFieldResolver.ToColumnMetadataList(ctx.Columns, summaryColObjects.Select(c => c.FieldName).ToList()),
                Rows = rows,
                TotalCount = stats.TotalCases,
                PageNumber = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                FilterOptions = filterOptions,
                ResolvedConfig = cfg
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQLite drill-down summary for '{ReportCode}'", ctx.Report.Code);
            return Result.Failure<TaxpayerSummaryResultDto>($"خطا در دریافت گزارش خلاصه پرونده‌ها: {ex.Message}");
        }
    }

    private async Task<Result<TaxpayerDetailResultDto>> QuerySqliteDetailsAsync(
        DrilldownContext ctx,
        TaxpayerDetailQueryRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var tableName = ctx.Config?.DatasetTableName;
            if (string.IsNullOrWhiteSpace(tableName))
                return Result.Failure<TaxpayerDetailResultDto>("جدول داده‌های این گزارش یافت نشد.");

            var conn = (SqliteConnection)_db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);

            var cfg = ctx.ResolvedConfig;
            var colByField = ctx.Columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            var whereParts = new List<string> { "1=1" };
            var sqlParams = new List<SqliteParameter>();

            if (cfg.TinField != null)
            {
                whereParts.Add($"{BuildSqliteNormExpr(cfg.TinField, "بدون-تین")} = @DetTin");
                sqlParams.Add(new SqliteParameter("@DetTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.Tin)));
            }
            if (cfg.TaxSourceField != null && request.TaxSource != null)
            {
                whereParts.Add($"{BuildSqliteNormExpr(cfg.TaxSourceField, "")} = @DetSource");
                sqlParams.Add(new SqliteParameter("@DetSource", TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSource)));
            }
            if (cfg.FiscalYearField != null && request.FiscalYear != null)
            {
                whereParts.Add($"{BuildSqliteNormExpr(cfg.FiscalYearField, "")} = @DetYear");
                sqlParams.Add(new SqliteParameter("@DetYear", TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYear)));
            }
            if (cfg.OfficeField != null && !string.IsNullOrWhiteSpace(request.Office) && string.IsNullOrWhiteSpace(request.TaxSource) && string.IsNullOrWhiteSpace(request.FiscalYear))
            {
                whereParts.Add($"{BuildSqliteNormExpr(cfg.OfficeField, "-")} = @DetOffice");
                sqlParams.Add(new SqliteParameter("@DetOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.Office)));
            }

            var detailFieldSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in cfg.GroupAColumns.Concat(cfg.GroupBColumns))
                if (colByField.ContainsKey(f)) detailFieldSet.Add(f);
            foreach (var f in new[] { cfg.TinField, cfg.TaxpayerNameField, cfg.OfficeField, cfg.TaxSourceField, cfg.FiscalYearField, cfg.StatusField, cfg.PrincipalBalanceField, cfg.TotalBalanceField })
                if (!string.IsNullOrWhiteSpace(f) && colByField.ContainsKey(f)) detailFieldSet.Add(f);

            var selectedCols = detailFieldSet.Select(f => colByField[f]).ToList();
            if (selectedCols.Count == 0)
                selectedCols = ctx.Columns.ToList();

            var selectSql = string.Join(", ", selectedCols.Select(c => $"[{c.FieldName}]"));
            var matchedRows = new List<Dictionary<string, object?>>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $@"
                    SELECT {selectSql}
                    FROM [{tableName}]
                    WHERE {string.Join(" AND ", whereParts)}
                    ORDER BY _row_id ASC
                    LIMIT 5000;";
                foreach (var p in sqlParams) cmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));

                using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < selectedCols.Count; i++)
                    {
                        var col = selectedCols[i];
                        row[col.FieldName] = rdr.IsDBNull(i)
                            ? null
                            : CustomDatasetFieldHelper.FormatTypedValue(rdr.GetValue(i), col.DataType);
                    }
                    matchedRows.Add(row);
                }
            }

            return Result.Success(BuildDetailResultFromRows(matchedRows, ctx.Columns, cfg, request));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQLite drill-down details for '{ReportCode}'", ctx.Report.Code);
            return Result.Failure<TaxpayerDetailResultDto>($"خطا در دریافت جزئیات پرونده: {ex.Message}");
        }
    }

    private static string BuildSqliteNormExpr(string fieldName, string defaultVal)
    {
        var clean = $"REPLACE(REPLACE(REPLACE(TRIM(COALESCE(CAST([{fieldName}] AS TEXT), '')), char(8204), ' '), 'ي', 'ی'), 'ك', 'ک')";
        if (string.IsNullOrEmpty(defaultVal))
            return clean;
        var escapedDef = defaultVal.Replace("'", "''");
        return $"COALESCE(NULLIF({clean}, ''), '{escapedDef}')";
    }

    private static string BuildSqliteNumericExpr(string fieldName)
    {
        return $"CAST(REPLACE(REPLACE(COALESCE(CAST([{fieldName}] AS TEXT), '0'), ',', ''), '٬', '') AS REAL)";
    }

    private static (string ConditionSql, List<SqliteParameter> Parameters) BuildSqliteGroupAPredicate(
        string? statusField,
        IReadOnlyList<string> keywords,
        string prefix)
    {
        if (string.IsNullOrWhiteSpace(statusField))
            return ("1=0", new List<SqliteParameter>());

        var normExpr = BuildSqliteNormExpr(statusField, "");
        var kwList = (keywords != null && keywords.Count > 0 ? keywords : TaxpayerDrilldownFieldResolver.DefaultGroupAKeywords)
            .Select(TaxpayerDrilldownFieldResolver.NormalizePersian)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (kwList.Count == 0)
            return ("1=0", new List<SqliteParameter>());

        var parts = new List<string>(kwList.Count);
        var parms = new List<SqliteParameter>(kwList.Count);
        for (int i = 0; i < kwList.Count; i++)
        {
            var pName = $"@{prefix}_{i}";
            parts.Add($"{normExpr} LIKE {pName}");
            parms.Add(new SqliteParameter(pName, $"%{kwList[i]}%"));
        }
        return ($"({string.Join(" OR ", parts)})", parms);
    }

    private static async Task<List<string>> GetSqliteDistinctColumnValuesAsync(
        SqliteConnection conn,
        string tableName,
        string fieldName,
        CancellationToken ct)
    {
        var normExpr = BuildSqliteNormExpr(fieldName, "");
        var list = new List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"
            SELECT DISTINCT {normExpr} AS Val
            FROM [{tableName}]
            WHERE {normExpr} <> ''
            ORDER BY Val ASC
            LIMIT 1000;";
        using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            if (!rdr.IsDBNull(0))
            {
                var v = rdr.GetValue(0)?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(v))
                    list.Add(v);
            }
        }
        return list;
    }

    #endregion

    #region System Reports (In-Memory Execution)

    private async Task<Result<List<Dictionary<string, object?>>>> FetchSystemRowsAsync(
        DrilldownContext ctx,
        List<Guid>? userAssignedOfficeIds,
        string? userRole,
        CancellationToken ct)
    {
        var sysRes = await _executiveReportingService.GetSystemReportRowsForPivotAsync(
            ctx.Report.Code,
            new ReportFilterParametersDto { PageNumber = 1, PageSize = 100000 },
            userAssignedOfficeIds,
            userRole,
            100000,
            ct);
        if (sysRes.IsFailure)
            return Result.Failure<List<Dictionary<string, object?>>>(sysRes.Error);

        return Result.Success(sysRes.Value.Rows);
    }

    private async Task<Result<TaxpayerDirectoryResultDto>> QuerySystemDirectoryAsync(
        DrilldownContext ctx,
        TaxpayerDirectoryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole,
        CancellationToken ct)
    {
        var rowsRes = await FetchSystemRowsAsync(ctx, userAssignedOfficeIds, userRole, ct);
        if (rowsRes.IsFailure) return Result.Failure<TaxpayerDirectoryResultDto>(rowsRes.Error);

        var rows = rowsRes.Value!;
        var cfg = ctx.ResolvedConfig;
        var stats = ComputeStatsInMemory(rows, cfg);

        string Str(Dictionary<string, object?> r, string? f, string fallback = "") =>
            !string.IsNullOrWhiteSpace(f) && r.TryGetValue(f, out var v) && v != null
                ? TaxpayerDrilldownFieldResolver.NormalizePersian(v.ToString()) is var n && !string.IsNullOrEmpty(n) ? n : fallback
                : fallback;

        var offices = rows
            .Select(r => Str(r, cfg.OfficeField))
            .Where(o => !string.IsNullOrEmpty(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(o => o)
            .ToList();

        var grouped = rows
            .GroupBy(r => (Tin: Str(r, cfg.TinField, "بدون-تین"), Office: Str(r, cfg.OfficeField, "-")))
            .Select(g =>
            {
                var first = g.First();
                var ga = g.Count(r => cfg.StatusField != null && TaxpayerDrilldownFieldResolver.IsGroupAStatus(Str(r, cfg.StatusField), cfg.GroupAStatusKeywords));
                var total = g.Count();
                return new TaxpayerDirectoryItemDto
                {
                    Office = g.Key.Office,
                    Tin = g.Key.Tin,
                    TaxpayerName = Str(first, cfg.TaxpayerNameField, "بدون نام"),
                    TotalCount = total,
                    GroupACount = ga,
                    GroupBCount = total - ga,
                    PrincipalBalanceSum = cfg.PrincipalBalanceField == null ? 0m : g.Sum(r => TaxpayerDrilldownFieldResolver.ParseDecimal(r.GetValueOrDefault(cfg.PrincipalBalanceField))),
                    TotalBalanceSum = cfg.TotalBalanceField == null ? 0m : g.Sum(r => TaxpayerDrilldownFieldResolver.ParseDecimal(r.GetValueOrDefault(cfg.TotalBalanceField)))
                };
            });

        if (!string.IsNullOrWhiteSpace(request.OfficeFilter))
        {
            var offNorm = TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter);
            grouped = grouped.Where(i => string.Equals(i.Office, offNorm, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var q = TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm);
            grouped = grouped.Where(i => $"{i.Office} {i.TaxpayerName} {i.Tin}".Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var list = grouped.OrderByDescending(i => i.TotalCount).ThenBy(i => i.TaxpayerName).ToList();
        var page = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 500);
        var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)pageSize));
        if (page > totalPages) page = totalPages;

        return Result.Success(new TaxpayerDirectoryResultDto
        {
            Stats = stats,
            Items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            TotalCount = list.Count,
            PageNumber = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            AvailableOffices = offices,
            ResolvedConfig = cfg
        });
    }

    private async Task<Result<TaxpayerSummaryResultDto>> QuerySystemSummaryAsync(
        DrilldownContext ctx,
        TaxpayerSummaryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole,
        CancellationToken ct)
    {
        var rowsRes = await FetchSystemRowsAsync(ctx, userAssignedOfficeIds, userRole, ct);
        if (rowsRes.IsFailure) return Result.Failure<TaxpayerSummaryResultDto>(rowsRes.Error);

        var rows = rowsRes.Value!;
        var cfg = ctx.ResolvedConfig;

        string Str(Dictionary<string, object?> r, string? f, string fallback = "") =>
            !string.IsNullOrWhiteSpace(f) && r.TryGetValue(f, out var v) && v != null
                ? TaxpayerDrilldownFieldResolver.NormalizePersian(v.ToString()) is var n && !string.IsNullOrEmpty(n) ? n : fallback
                : fallback;

        TaxpayerBannerDto? banner = null;
        if (!string.IsNullOrWhiteSpace(request.SelectedTin) && cfg.TinField != null)
        {
            var selTin = TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin);
            var tinRows = rows.Where(r => Str(r, cfg.TinField, "بدون-تین") == selTin).ToList();
            var ga = tinRows.Count(r => TaxpayerDrilldownFieldResolver.IsGroupAStatus(Str(r, cfg.StatusField), cfg.GroupAStatusKeywords));
            var first = tinRows.FirstOrDefault();
            banner = new TaxpayerBannerDto
            {
                Tin = request.SelectedTin.Trim(),
                TaxpayerName = first != null ? Str(first, cfg.TaxpayerNameField, "بدون نام") : "بدون نام",
                Office = first != null ? Str(first, cfg.OfficeField, "-") : "-",
                TotalCount = tinRows.Count,
                GroupACount = ga,
                GroupBCount = tinRows.Count - ga
            };
        }

        var filterOptions = new TaxpayerSummaryFilterOptionsDto
        {
            Offices = rows.Select(r => Str(r, cfg.OfficeField)).Where(x => x != "").Distinct().OrderBy(x => x).ToList(),
            TaxSources = rows.Select(r => Str(r, cfg.TaxSourceField)).Where(x => x != "").Distinct().OrderBy(x => x).ToList(),
            FiscalYears = rows.Select(r => Str(r, cfg.FiscalYearField)).Where(x => x != "").Distinct().OrderByDescending(x => x).ToList(),
            Statuses = rows.Select(r => Str(r, cfg.StatusField)).Where(x => x != "").Distinct().OrderBy(x => x).ToList(),
        };

        IEnumerable<Dictionary<string, object?>> q = rows;
        if (!string.IsNullOrWhiteSpace(request.SelectedTin) && cfg.TinField != null)
        {
            var selTin = TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin);
            q = q.Where(r => Str(r, cfg.TinField, "بدون-تین") == selTin);
        }
        if (!string.IsNullOrWhiteSpace(request.OfficeFilter) && cfg.OfficeField != null)
            q = q.Where(r => Str(r, cfg.OfficeField) == TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter));
        if (!string.IsNullOrWhiteSpace(request.TaxSourceFilter) && cfg.TaxSourceField != null)
            q = q.Where(r => Str(r, cfg.TaxSourceField) == TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSourceFilter));
        if (!string.IsNullOrWhiteSpace(request.FiscalYearFilter) && cfg.FiscalYearField != null)
            q = q.Where(r => Str(r, cfg.FiscalYearField) == TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYearFilter));
        if (!string.IsNullOrWhiteSpace(request.StatusFilter) && cfg.StatusField != null)
        {
            if (request.StatusFilter == "__GROUP_A__")
                q = q.Where(r => TaxpayerDrilldownFieldResolver.IsGroupAStatus(Str(r, cfg.StatusField), cfg.GroupAStatusKeywords));
            else if (request.StatusFilter == "__GROUP_B__")
                q = q.Where(r => !TaxpayerDrilldownFieldResolver.IsGroupAStatus(Str(r, cfg.StatusField), cfg.GroupAStatusKeywords));
            else
                q = q.Where(r => Str(r, cfg.StatusField) == TaxpayerDrilldownFieldResolver.NormalizePersian(request.StatusFilter));
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm);
            q = q.Where(r => cfg.SummaryColumns.Any(col => Str(r, col).Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var filtered = q.ToList();
        var stats = ComputeStatsInMemory(filtered, cfg);
        var page = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 500);
        var totalPages = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        if (page > totalPages) page = totalPages;

        return Result.Success(new TaxpayerSummaryResultDto
        {
            Stats = stats,
            TaxpayerBanner = banner,
            Columns = TaxpayerDrilldownFieldResolver.ToColumnMetadataList(ctx.Columns, cfg.SummaryColumns),
            Rows = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            TotalCount = filtered.Count,
            PageNumber = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            FilterOptions = filterOptions,
            ResolvedConfig = cfg
        });
    }

    private async Task<Result<TaxpayerDetailResultDto>> QuerySystemDetailsAsync(
        DrilldownContext ctx,
        TaxpayerDetailQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole,
        CancellationToken ct)
    {
        var rowsRes = await FetchSystemRowsAsync(ctx, userAssignedOfficeIds, userRole, ct);
        if (rowsRes.IsFailure) return Result.Failure<TaxpayerDetailResultDto>(rowsRes.Error);

        var cfg = ctx.ResolvedConfig;
        string Str(Dictionary<string, object?> r, string? f, string fallback = "") =>
            !string.IsNullOrWhiteSpace(f) && r.TryGetValue(f, out var v) && v != null
                ? TaxpayerDrilldownFieldResolver.NormalizePersian(v.ToString()) is var n && !string.IsNullOrEmpty(n) ? n : fallback
                : fallback;

        var matched = rowsRes.Value!.Where(r =>
        {
            if (cfg.TinField != null && Str(r, cfg.TinField, "بدون-تین") != TaxpayerDrilldownFieldResolver.NormalizePersian(request.Tin))
                return false;
            if (cfg.TaxSourceField != null && request.TaxSource != null && Str(r, cfg.TaxSourceField) != TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSource))
                return false;
            if (cfg.FiscalYearField != null && request.FiscalYear != null && Str(r, cfg.FiscalYearField) != TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYear))
                return false;
            return true;
        }).ToList();

        return Result.Success(BuildDetailResultFromRows(matched, ctx.Columns, cfg, request));
    }

    #endregion

    #region Shared Projections & CSV

    internal static TaxpayerDetailResultDto BuildDetailResultFromRows(
        List<Dictionary<string, object?>> matchedRows,
        IReadOnlyList<CustomDatasetColumnDto> allColumns,
        TaxpayerDrilldownConfigDto cfg,
        TaxpayerDetailQueryRequestDto request)
    {
        var groupARows = new List<Dictionary<string, object?>>();
        var groupBRows = new List<Dictionary<string, object?>>();

        foreach (var row in matchedRows)
        {
            var statusVal = cfg.StatusField != null && row.TryGetValue(cfg.StatusField, out var sv)
                ? sv?.ToString()
                : null;
            if (TaxpayerDrilldownFieldResolver.IsGroupAStatus(statusVal, cfg.GroupAStatusKeywords))
                groupARows.Add(row);
            else
                groupBRows.Add(row);
        }

        var first = matchedRows.FirstOrDefault();
        string FirstStr(string? field, string fallback) =>
            first != null && !string.IsNullOrWhiteSpace(field) && first.TryGetValue(field, out var val) && val != null && !string.IsNullOrWhiteSpace(val.ToString())
                ? val.ToString()!.Trim()
                : fallback;

        var stats = ComputeStatsInMemory(matchedRows, cfg);

        return new TaxpayerDetailResultDto
        {
            Stats = stats,
            Criteria = new TaxpayerDetailCriteriaDto
            {
                Tin = request.Tin,
                Office = FirstStr(cfg.OfficeField, string.IsNullOrWhiteSpace(request.Office) ? "-" : request.Office),
                TaxSource = !string.IsNullOrWhiteSpace(request.TaxSource) ? request.TaxSource : FirstStr(cfg.TaxSourceField, "-"),
                FiscalYear = !string.IsNullOrWhiteSpace(request.FiscalYear) ? request.FiscalYear : FirstStr(cfg.FiscalYearField, "-"),
                TaxpayerName = FirstStr(cfg.TaxpayerNameField, "بدون نام"),
                TotalMatched = matchedRows.Count,
                GroupACount = groupARows.Count,
                GroupBCount = groupBRows.Count
            },
            GroupALabel = cfg.GroupALabel,
            GroupBLabel = cfg.GroupBLabel,
            GroupAColumns = TaxpayerDrilldownFieldResolver.ToColumnMetadataList(allColumns, cfg.GroupAColumns),
            GroupBColumns = TaxpayerDrilldownFieldResolver.ToColumnMetadataList(allColumns, cfg.GroupBColumns),
            GroupARows = ProjectRows(groupARows, cfg.GroupAColumns),
            GroupBRows = ProjectRows(groupBRows, cfg.GroupBColumns),
            ResolvedConfig = cfg
        };
    }

    private static List<Dictionary<string, object?>> ProjectRows(
        List<Dictionary<string, object?>> source,
        IReadOnlyList<string> fieldNames)
    {
        if (fieldNames.Count == 0) return source;
        var result = new List<Dictionary<string, object?>>(source.Count);
        foreach (var row in source)
        {
            var projected = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in fieldNames)
            {
                projected[f] = row.TryGetValue(f, out var val) ? val : null;
            }
            result.Add(projected);
        }
        return result;
    }

    private static TaxpayerDrilldownStatsDto ComputeStatsInMemory(
        IReadOnlyList<Dictionary<string, object?>> rows,
        TaxpayerDrilldownConfigDto cfg)
    {
        var tins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int ga = 0;
        decimal sumPrincipal = 0m;
        decimal sumTotal = 0m;

        foreach (var r in rows)
        {
            if (cfg.TinField != null && r.TryGetValue(cfg.TinField, out var tVal) && tVal != null)
            {
                var tinStr = TaxpayerDrilldownFieldResolver.NormalizePersian(tVal.ToString());
                if (!string.IsNullOrEmpty(tinStr) && tinStr != "بدون-تین")
                    tins.Add(tinStr);
            }

            var statusVal = cfg.StatusField != null && r.TryGetValue(cfg.StatusField, out var sVal)
                ? sVal?.ToString()
                : null;
            if (TaxpayerDrilldownFieldResolver.IsGroupAStatus(statusVal, cfg.GroupAStatusKeywords))
                ga++;

            if (cfg.PrincipalBalanceField != null && r.TryGetValue(cfg.PrincipalBalanceField, out var pVal))
                sumPrincipal += TaxpayerDrilldownFieldResolver.ParseDecimal(pVal);

            if (cfg.TotalBalanceField != null && r.TryGetValue(cfg.TotalBalanceField, out var totVal))
                sumTotal += TaxpayerDrilldownFieldResolver.ParseDecimal(totVal);
        }

        return new TaxpayerDrilldownStatsDto
        {
            TotalCases = rows.Count,
            UniqueTaxpayers = tins.Count,
            GroupACount = ga,
            GroupBCount = Math.Max(0, rows.Count - ga),
            TotalPrincipalBalance = sumPrincipal,
            TotalBalanceWithOrder = sumTotal,
            GroupALabel = cfg.GroupALabel,
            GroupBLabel = cfg.GroupBLabel
        };
    }

    private static byte[] BuildRowsCsv(
        IReadOnlyList<ReportColumnMetadataDto> columns,
        IReadOnlyList<Dictionary<string, object?>> rows)
    {
        var lines = new List<string>(rows.Count + 1)
        {
            string.Join(",", columns.Select(c => EscapeCsv(c.PersianLabel)))
        };

        foreach (var row in rows)
        {
            var cells = columns.Select(c =>
            {
                var val = row.TryGetValue(c.FieldName, out var v) ? v : null;
                return EscapeCsv(val?.ToString() ?? string.Empty);
            });
            lines.Add(string.Join(",", cells));
        }

        return EncodeUtf8WithBom(string.Join("\r\n", lines));
    }

    private static string EscapeCsv(string? value)
    {
        var s = value ?? string.Empty;
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }

    private static byte[] EncodeUtf8WithBom(string text)
    {
        var bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(text);
        var result = new byte[bom.Length + body.Length];
        Buffer.BlockCopy(bom, 0, result, 0, bom.Length);
        Buffer.BlockCopy(body, 0, result, bom.Length, body.Length);
        return result;
    }

    #endregion
}
