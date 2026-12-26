using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Orchestrates multi-dimensional Pivot execution, distinct slicer lookups, and RTL Excel Pivot exports
/// uniformly across System, Excel custom dataset, and live SQL Server reports.
/// </summary>
public class PivotReportingService : IPivotReportingService
{
    private const int MaxRawRowsForNativeExcelPivot = 50000;

    private readonly IReportingRepository _reportingRepository;
    private readonly IExecutiveReportingService _executiveReportingService;
    private readonly ICustomDatasetService _customDatasetService;
    private readonly ISqlServerReportService _sqlServerReportService;
    private readonly IReportExportService _exportService;
    private readonly ILogger<PivotReportingService> _logger;

    public PivotReportingService(
        IReportingRepository reportingRepository,
        IExecutiveReportingService executiveReportingService,
        ICustomDatasetService customDatasetService,
        ISqlServerReportService sqlServerReportService,
        IReportExportService exportService,
        ILogger<PivotReportingService> logger)
    {
        _reportingRepository = reportingRepository ?? throw new ArgumentNullException(nameof(reportingRepository));
        _executiveReportingService = executiveReportingService ?? throw new ArgumentNullException(nameof(executiveReportingService));
        _customDatasetService = customDatasetService ?? throw new ArgumentNullException(nameof(customDatasetService));
        _sqlServerReportService = sqlServerReportService ?? throw new ArgumentNullException(nameof(sqlServerReportService));
        _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<PivotExecutionResultDto>> ExecutePivotAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var accessResult = await ValidateAndResolveReportContextAsync(
                reportCode,
                request.FilterParameters,
                userAssignedOfficeIds,
                userRole,
                ct);

            if (accessResult.IsFailure)
                return Result.Failure<PivotExecutionResultDto>(accessResult.Error);

            var (report, sourceKind, columns, effectiveOfficeIds) = accessResult.Value;

            var fieldValidation = ValidateRequestedFields(request, columns);
            if (fieldValidation.IsFailure)
                return Result.Failure<PivotExecutionResultDto>(fieldValidation.Error);

            PivotGroupedDataPayloadDto groupedPayload;
            if (ReferencesSrsTotalPoints(request))
            {
                // _srsTotalPoints is a synthetic runtime column computed in memory (not a SQL/SQLite column).
                // Strip any filter on _srsTotalPoints before hitting the underlying source; AggregateRawRows applies it in memory.
                var nonSrsFilters = request.PivotFilters?
                    .Where(f => !string.Equals(f.FieldName, ExecutiveReportingService.SrsTotalPointsFieldName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var rawParams = CloneParamsWithPivotFilters(request.FilterParameters, nonSrsFilters, 100000);
                var execRes = await _executiveReportingService.ExecuteStandardReportAsync(
                    report.Code,
                    rawParams,
                    effectiveOfficeIds,
                    userRole,
                    ct);
                if (execRes.IsFailure || execRes.Value == null)
                    return Result.Failure<PivotExecutionResultDto>(execRes.Error ?? "خطا در اجرای گزارش جهت محاسبه امتیاز ردیف (SRS)");

                if (execRes.Value.Columns.Count > 0)
                    columns = execRes.Value.Columns.ToList();

                if (!columns.Any(c => string.Equals(c.FieldName, ExecutiveReportingService.SrsTotalPointsFieldName, StringComparison.OrdinalIgnoreCase)))
                {
                    columns.Insert(Math.Min(1, columns.Count), ExecutiveReportingService.CreateSrsTotalPointsColumn());
                }

                groupedPayload = PivotMatrixBuilder.AggregateRawRows(execRes.Value.Rows, request, columns);
            }
            else if (sourceKind == "SqlServer")
            {
                var sqlRes = await _sqlServerReportService.QuerySqlServerPivotAsync(
                    report.Code,
                    request,
                    columns,
                    effectiveOfficeIds,
                    ct);
                if (sqlRes.IsFailure || sqlRes.Value == null)
                    return Result.Failure<PivotExecutionResultDto>(sqlRes.Error ?? "خطا در اجرای جدول محوری SQL Server");
                groupedPayload = sqlRes.Value;
            }
            else if (sourceKind == "Excel")
            {
                var excelRes = await _customDatasetService.QueryCustomDatasetPivotAsync(
                    report.Code,
                    request,
                    ct);
                if (excelRes.IsFailure || excelRes.Value == null)
                    return Result.Failure<PivotExecutionResultDto>(excelRes.Error ?? "خطا در اجرای جدول محوری مجموعه داده");
                groupedPayload = excelRes.Value;
            }
            else
            {
                var sysFilter = CloneParamsWithPivotFilters(request.FilterParameters, request.PivotFilters, 100000);
                var sysRes = await _executiveReportingService.GetSystemReportRowsForPivotAsync(
                    report.Code,
                    sysFilter,
                    effectiveOfficeIds,
                    userRole,
                    100000,
                    ct);
                if (sysRes.IsFailure)
                    return Result.Failure<PivotExecutionResultDto>(sysRes.Error);

                if (sysRes.Value.Columns.Count > 0)
                    columns = sysRes.Value.Columns;

                groupedPayload = PivotMatrixBuilder.AggregateRawRows(sysRes.Value.Rows, request, columns);
            }

            sw.Stop();
            var matrix = PivotMatrixBuilder.BuildMatrix(
                groupedPayload,
                request,
                columns,
                report.Code,
                report.Title,
                sourceKind,
                sw.ElapsedMilliseconds);

            try
            {
                var filterSummary = $"Pivot(Rows:{request.RowFields.Count},Cols:{request.ColumnFields.Count},Vals:{request.ValueFields.Count})";
                var log = ReportExecutionLog.Record(
                    report.Id,
                    report.Code,
                    Guid.Empty,
                    "PivotEngine",
                    sw.ElapsedMilliseconds,
                    (int)Math.Min(int.MaxValue, matrix.TotalSourceRowCount),
                    filterSummary);
                await _reportingRepository.LogExecutionAsync(log, ct);
            }
            catch
            {
                // Ignore secondary audit logging exceptions
            }

            return Result.Success(matrix);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing pivot for report '{ReportCode}'", reportCode);
            return Result.Failure<PivotExecutionResultDto>($"خطا در اجرای جدول محوری گزارش: {ex.Message}");
        }
    }

    public async Task<Result<List<string>>> GetFieldDistinctValuesAsync(
        string reportCode,
        PivotFieldValuesRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        try
        {
            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var accessResult = await ValidateAndResolveReportContextAsync(
                reportCode,
                filterParams,
                userAssignedOfficeIds,
                userRole,
                ct);

            if (accessResult.IsFailure)
                return Result.Failure<List<string>>(accessResult.Error);

            var (report, sourceKind, columns, effectiveOfficeIds) = accessResult.Value;

            if (!columns.Any(c => c.FieldName.Equals(request.FieldName, StringComparison.OrdinalIgnoreCase)))
                return Result.Failure<List<string>>($"ستون «{request.FieldName}» در گزارش معتبر نیست.");

            if (string.Equals(request.FieldName, ExecutiveReportingService.SrsTotalPointsFieldName, StringComparison.OrdinalIgnoreCase))
            {
                var srsFilter = CloneParamsWithPivotFilters(filterParams, null, 100000);
                var execRes = await _executiveReportingService.ExecuteStandardReportAsync(
                    report.Code,
                    srsFilter,
                    effectiveOfficeIds,
                    userRole,
                    ct);
                if (execRes.IsFailure || execRes.Value == null)
                    return Result.Failure<List<string>>(execRes.Error ?? "خطا در دریافت مقادیر یکتای امتیاز ردیف (SRS)");

                var srsLimit = Math.Clamp(request.Limit, 1, 500);
                var srsSearch = request.SearchTerm?.Trim();
                var srsValues = execRes.Value.Rows
                    .Select(r => r.TryGetValue(ExecutiveReportingService.SrsTotalPointsFieldName, out var v) ? v?.ToString()?.Trim() : null)
                    .Where(s => !string.IsNullOrWhiteSpace(s) && s != "-")
                    .Where(s => string.IsNullOrWhiteSpace(srsSearch) || s!.Contains(srsSearch, StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(s => decimal.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : decimal.MaxValue)
                    .ThenBy(s => s, StringComparer.CurrentCultureIgnoreCase)
                    .Take(srsLimit)
                    .Select(s => s!)
                    .ToList();

                return Result.Success(srsValues);
            }

            if (sourceKind == "SqlServer")
            {
                return await _sqlServerReportService.GetSqlServerFieldDistinctValuesAsync(
                    report.Code,
                    request,
                    effectiveOfficeIds,
                    ct);
            }

            if (sourceKind == "Excel")
            {
                return await _customDatasetService.GetCustomDatasetFieldDistinctValuesAsync(
                    report.Code,
                    request,
                    ct);
            }

            var sysRes = await _executiveReportingService.GetSystemReportRowsForPivotAsync(
                report.Code,
                filterParams,
                effectiveOfficeIds,
                userRole,
                100000,
                ct);
            if (sysRes.IsFailure)
                return Result.Failure<List<string>>(sysRes.Error);

            var limit = Math.Clamp(request.Limit, 1, 500);
            var search = request.SearchTerm?.Trim();
            var values = sysRes.Value.Rows
                .Select(r => r.TryGetValue(request.FieldName, out var v) ? v?.ToString()?.Trim() : null)
                .Where(s => !string.IsNullOrWhiteSpace(s) && s != "-")
                .Where(s => string.IsNullOrWhiteSpace(search) || s!.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase)
                .Take(limit)
                .Select(s => s!)
                .ToList();

            return Result.Success(values);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting distinct field values for '{ReportCode}', field '{FieldName}'", reportCode, request.FieldName);
            return Result.Failure<List<string>>($"خطا در دریافت مقادیر یکتا: {ex.Message}");
        }
    }

    public async Task<Result<byte[]>> ExportPivotToExcelAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default)
    {
        try
        {
            var pivotRes = await ExecutePivotAsync(reportCode, request, userAssignedOfficeIds, userRole, ct);
            if (pivotRes.IsFailure || pivotRes.Value == null)
                return Result.Failure<byte[]>(pivotRes.Error ?? "خطا در اجرای جدول محوری جهت صدور اکسل");

            var pivotData = pivotRes.Value;
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            var columns = report != null
                ? ExecutiveReportingService.ParseColumnsFromConfigurationJson(report.ConfigurationJson)
                : new List<ReportColumnMetadataDto>();

            var filterSummary = ExecutiveReportingService.BuildFilterSummary(
                request.FilterParameters ?? new ReportFilterParametersDto(),
                columns);

            List<ReportColumnMetadataDto>? rawCols = null;
            List<Dictionary<string, object?>>? rawRows = null;

            if (request.IncludeRawDataSheetInExport)
            {
                var rawParams = CloneParamsWithPivotFilters(
                    request.FilterParameters,
                    request.PivotFilters,
                    MaxRawRowsForNativeExcelPivot);

                var execRes = await _executiveReportingService.ExecuteStandardReportAsync(
                    reportCode,
                    rawParams,
                    userAssignedOfficeIds,
                    userRole,
                    ct);

                if (execRes.IsSuccess && execRes.Value != null)
                {
                    rawCols = execRes.Value.Columns.Where(c => c.IsVisible).ToList();
                    rawRows = execRes.Value.Rows;

                    if (execRes.Value.TotalRowCount > MaxRawRowsForNativeExcelPivot)
                    {
                        filterSummary += $" | محدودیت داده‌های خام PivotTable: {MaxRawRowsForNativeExcelPivot:N0} از {execRes.Value.TotalRowCount:N0} رکورد";
                    }
                }
            }

            return await _exportService.ExportPivotToExcelAsync(
                pivotData,
                filterSummary,
                rawCols,
                rawRows,
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting pivot to Excel for '{ReportCode}'", reportCode);
            return Result.Failure<byte[]>($"خطا در صدور اکسل جدول محوری: {ex.Message}");
        }
    }

    private async Task<Result<(ReportDefinition Report, string SourceKind, List<ReportColumnMetadataDto> Columns, List<Guid>? EffectiveOfficeIds)>>
        ValidateAndResolveReportContextAsync(
            string reportCode,
            ReportFilterParametersDto? parameters,
            List<Guid>? userAssignedOfficeIds,
            string? userRole,
            CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reportCode))
            return Result.Failure<(ReportDefinition, string, List<ReportColumnMetadataDto>, List<Guid>?)>("کد گزارش نامعتبر است.");

        var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
        if (report == null)
            return Result.Failure<(ReportDefinition, string, List<ReportColumnMetadataDto>, List<Guid>?)>($"گزارش با کد '{reportCode}' یافت نشد.");

        var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
        if (!isAdmin && (!report.IsActive || report.IsExpired))
            return Result.Failure<(ReportDefinition, string, List<ReportColumnMetadataDto>, List<Guid>?)>("دسترسی به این گزارش به دلیل پایان مهلت اعتبار یا بایگانی شدن امکان‌پذیر نیست.");

        if (!isAdmin && !report.IsRoleAllowed(userRole))
            return Result.Failure<(ReportDefinition, string, List<ReportColumnMetadataDto>, List<Guid>?)>("شما مجوز دسترسی به این گزارش را ندارید.");

        List<Guid>? effectiveOfficeIds = userAssignedOfficeIds;
        if (parameters?.OfficeId != null)
        {
            if (userAssignedOfficeIds != null && userAssignedOfficeIds.Count > 0 && !userAssignedOfficeIds.Contains(parameters.OfficeId.Value))
                return Result.Failure<(ReportDefinition, string, List<ReportColumnMetadataDto>, List<Guid>?)>("شما مجوز دسترسی به این اداره را ندارید.");
            effectiveOfficeIds = new List<Guid> { parameters.OfficeId.Value };
        }

        var sourceKind = ExecutiveReportingService.DetermineSourceKind(report);
        var columns = ExecutiveReportingService.ParseColumnsFromConfigurationJson(report.ConfigurationJson);

        var viewSettings = ExecutiveReportingService.ParseViewSettingsFromJson(report.ConfigurationJson);
        var resolvedCaps = ExecutiveReportingService.ResolveCapabilities(report, sourceKind, report.ConfigurationJson, viewSettings);
        if (resolvedCaps.ShowPerformanceTab &&
            !columns.Any(c => string.Equals(c.FieldName, ExecutiveReportingService.SrsTotalPointsFieldName, StringComparison.OrdinalIgnoreCase)))
        {
            columns.Insert(Math.Min(1, columns.Count), ExecutiveReportingService.CreateSrsTotalPointsColumn());
        }

        return Result.Success((report, sourceKind, columns, effectiveOfficeIds));
    }

    private static bool ReferencesSrsTotalPoints(PivotQueryRequestDto request)
    {
        static bool IsSrs(string? fieldName) =>
            string.Equals(fieldName, ExecutiveReportingService.SrsTotalPointsFieldName, StringComparison.OrdinalIgnoreCase);

        return (request.RowFields?.Any(r => IsSrs(r.FieldName)) ?? false) ||
               (request.ColumnFields?.Any(c => IsSrs(c.FieldName)) ?? false) ||
               (request.ValueFields?.Any(v => IsSrs(v.FieldName)) ?? false) ||
               (request.PivotFilters?.Any(f => IsSrs(f.FieldName)) ?? false);
    }

    private static Result ValidateRequestedFields(PivotQueryRequestDto request, List<ReportColumnMetadataDto> columns)
    {
        if (columns.Count == 0)
            return Result.Success(); // System reports with dynamic schema handled on execution

        var colMap = columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

        foreach (var rd in request.RowFields ?? new List<PivotDimensionSpecDto>())
        {
            if (!colMap.ContainsKey(rd.FieldName))
                return Result.Failure($"ستون سطر «{rd.FieldName}» در ساختار گزارش وجود ندارد.");
        }

        foreach (var cd in request.ColumnFields ?? new List<PivotDimensionSpecDto>())
        {
            if (!colMap.ContainsKey(cd.FieldName))
                return Result.Failure($"ستون ماتریس «{cd.FieldName}» در ساختار گزارش وجود ندارد.");
        }

        foreach (var vs in request.ValueFields ?? new List<PivotValueSpecDto>())
        {
            if (vs.FieldName.Equals(PivotMatrixBuilder.RowCountFieldName, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!colMap.TryGetValue(vs.FieldName, out var mCol))
                return Result.Failure($"ستون مقدار «{vs.FieldName}» در ساختار گزارش وجود ندارد.");

            var agg = vs.Aggregation.ToLowerInvariant();
            if (agg is "sum" or "average" or "min" or "max" &&
                string.Equals(mCol.DataType, "date", StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure($"محاسبه «{vs.Aggregation}» برای ستون تاریخ «{mCol.PersianLabel}» مجاز نیست. از «تعداد» یا «تعداد یکتا» استفاده نمایید.");
            }
        }

        foreach (var pf in request.PivotFilters ?? new List<PivotFilterConditionDto>())
        {
            if (!colMap.ContainsKey(pf.FieldName))
                return Result.Failure($"ستون فیلتر «{pf.FieldName}» در ساختار گزارش وجود ندارد.");
        }

        return Result.Success();
    }

    private static ReportFilterParametersDto CloneParamsWithPivotFilters(
        ReportFilterParametersDto? source,
        List<PivotFilterConditionDto>? pivotFilters,
        int pageSize)
    {
        var src = source ?? new ReportFilterParametersDto();
        var mergedPivotFilters = new List<PivotFilterConditionDto>();
        if (src.PivotFilters != null) mergedPivotFilters.AddRange(src.PivotFilters);
        if (pivotFilters != null) mergedPivotFilters.AddRange(pivotFilters);

        return new ReportFilterParametersDto
        {
            ShamsiDateFrom = src.ShamsiDateFrom,
            ShamsiDateTo = src.ShamsiDateTo,
            OfficeId = src.OfficeId,
            Department = src.Department,
            PayrollCycleId = src.PayrollCycleId,
            CaseStatus = src.CaseStatus,
            TaxSourceCode = src.TaxSourceCode,
            FiscalYear = src.FiscalYear,
            SearchTerm = src.SearchTerm,
            AuditorName = src.AuditorName,
            SortBy = src.SortBy,
            SortDescending = src.SortDescending,
            ColumnFilters = src.ColumnFilters,
            PivotFilters = mergedPivotFilters.Count > 0 ? mergedPivotFilters : null,
            PageNumber = 1,
            PageSize = pageSize
        };
    }
}
