using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Application.Services.TaxDebt;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities.TaxDebt;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;

namespace TaxSummary.Infrastructure.Services.TaxDebt;

public class TaxDebtAnalysisService : ITaxDebtAnalysisService
{
    private readonly ITaxDebtRepository _repository;
    private readonly ISqlServerReportService _sqlServerReportService;
    private readonly TaxStatementExcelParser _excelParser;
    private readonly TaxStatementPdfParser _pdfParser;
    private readonly TaxDebtExcelExportService _excelExporter;
    private readonly TaxDebtCalculationEngine _engine;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Dictionary<string, string[]> CanonicalSqlAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["debtType"] = new[] { "نگاشت نوع بدهی", "نوع بدهی", "DebtType", "debt_type", "DebtTitle" },
        ["txnType"] = new[] { "نگاشت نوع تراکنش", "نوع تراکنش", "منشاء", "TxnType", "txn_type", "TransactionType", "Origin" },
        ["year"] = new[] { "سال مالیاتی", "سال عملکرد", "سال", "TaxYear", "FiscalYear", "Year", "tax_year" },
        ["period"] = new[] { "دوره زمانی", "دوره", "Period", "TaxPeriod", "period" },
        ["amount"] = new[] { "مبلغ", "مبلغ قابل پرداخت", "Amount", "amount", "TotalAmount" },
        ["debit"] = new[] { "بدهکار", "بدهکاری", "بدهکار (ریال)", "Debit", "debit", "DebitAmount" },
        ["credit"] = new[] { "بستانکار", "بستانکاری", "بستانکار (ریال)", "Credit", "credit", "CreditAmount" },
        ["dir"] = new[] { "شاخص بدهکاری/بستانکاری", "شاخص بدهکاری / بستانکاری", "نگاشت بدهکاری یا بستانکاری", "بدهکاری یا بستانکاری", "ماهیت", "Direction", "Dir", "Side" },
        ["valueDate"] = new[] { "تاریخ ارزش", "تاریخ", "ValueDate", "value_date", "Date" },
        ["applyDate"] = new[] { "تاریخ اعمال", "ApplyDate", "apply_date" },
        ["settleMark"] = new[] { "نشان تسویه", "نگاشت فلگ تسویه", "فلگ تسویه", "SettleMark", "settle_mark", "IsSettled" },
        ["settleDate"] = new[] { "تاریخ تسویه", "SettleDate", "settle_date" },
        ["desc"] = new[] { "شرح پرداخت", "مرجع مالیات", "توضیحات", "توضیح", "Description", "Desc", "PaymentDesc" },
        ["entity"] = new[] { "موجودیت", "نگاشت موجودیت تراکنش", "شعبه", "موجودیت تراکنش", "کد شعبه", "Entity", "Branch", "entity" },
        ["txnId"] = new[] { "شناسه تراکنش", "TxnId", "TransactionId", "txn_id", "Id" },
        ["taxpayerName"] = new[] { "نام مؤدی", "نام مودی", "نام کامل", "نام شرکت", "نام شخص حقوقی", "TaxpayerName", "CompanyName" },
        ["nationalId"] = new[] { "شناسه ملی", "شماره ملی", "کد ملی", "تین سنیم مودی", "NationalId", "TaxpayerId" },
        ["taxSource"] = new[] { "منبع مالیاتی", "نگاشت منبع مالیات", "نام منبع", "منبع مالیات", "TaxSource", "SourceName" }
    };

    public TaxDebtAnalysisService(
        ITaxDebtRepository repository,
        ISqlServerReportService sqlServerReportService,
        TaxStatementExcelParser excelParser,
        TaxStatementPdfParser pdfParser,
        TaxDebtExcelExportService excelExporter,
        TaxDebtCalculationEngine engine)
    {
        _repository = repository;
        _sqlServerReportService = sqlServerReportService;
        _excelParser = excelParser;
        _pdfParser = pdfParser;
        _excelExporter = excelExporter;
        _engine = engine;
    }

    public async Task<Result<List<TaxStatementDossierSummaryDto>>> GetDossiersAsync(string? search, CancellationToken ct = default)
    {
        var items = await _repository.GetDossiersAsync(search, take: 500, ct);
        return Result.Success(items.Select(MapSummary).ToList());
    }

    public async Task<Result<TaxStatementDossierDetailDto>> GetDossierByIdAsync(Guid id, CancellationToken ct = default)
    {
        var dossier = await _repository.GetDossierWithEntriesAsync(id, ct);
        if (dossier == null)
            return Result.Failure<TaxStatementDossierDetailDto>("پرونده صورت وضعیت مالیاتی مورد نظر یافت نشد.");

        return Result.Success(MapDetail(dossier, new List<string>()));
    }

    public async Task<Result<TaxStatementDossierDetailDto>> ImportFromExcelOrCsvAsync(
        Stream stream,
        string fileName,
        Guid? userId,
        bool saveDossier = true,
        CancellationToken ct = default)
    {
        try
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var sourceType = ext == ".csv" ? TaxStatementSourceType.Csv : TaxStatementSourceType.Excel;
            var parsed = await _excelParser.ParseAsync(stream, fileName, ct);

            var (detail, _) = await FinalizeWithStrategyAsync(
                parsed,
                sourceType,
                fileName,
                sqlConnectionId: null,
                sqlSourceConfigJson: null,
                userId,
                saveDossier,
                "CreateNew",
                ct);
            return Result.Success(detail);
        }
        catch (Exception ex)
        {
            return Result.Failure<TaxStatementDossierDetailDto>(ex.Message);
        }
    }

    public async Task<Result<TaxStatementDossierDetailDto>> ImportFromPdfAsync(
        Stream stream,
        string fileName,
        Guid? userId,
        bool saveDossier = true,
        CancellationToken ct = default)
    {
        try
        {
            var parsed = await _pdfParser.ParseAsync(stream, fileName, ct);

            var (detail, _) = await FinalizeWithStrategyAsync(
                parsed,
                TaxStatementSourceType.Pdf,
                fileName,
                sqlConnectionId: null,
                sqlSourceConfigJson: null,
                userId,
                saveDossier,
                "CreateNew",
                ct);
            return Result.Success(detail);
        }
        catch (Exception ex)
        {
            return Result.Failure<TaxStatementDossierDetailDto>(ex.Message);
        }
    }

    public async Task<Result<BatchImportResultDto>> ImportMultipleFilesAsync(
        IEnumerable<(Stream Stream, string FileName)> files,
        Guid? userId,
        bool saveDossier = true,
        bool splitByTaxpayer = true,
        string duplicateStrategy = "ReplaceByNationalId",
        CancellationToken ct = default)
    {
        var result = new BatchImportResultDto();

        foreach (var (stream, fileName) in files)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            try
            {
                List<ParsedStatementResult> parsedList;
                TaxStatementSourceType sourceType;

                if (ext is ".xlsx" or ".csv")
                {
                    sourceType = ext == ".csv" ? TaxStatementSourceType.Csv : TaxStatementSourceType.Excel;
                    parsedList = await _excelParser.ParseGroupedAsync(stream, fileName, splitByTaxpayer, ct);
                }
                else if (ext == ".pdf")
                {
                    sourceType = TaxStatementSourceType.Pdf;
                    parsedList = await _pdfParser.ParseGroupedAsync(stream, fileName, splitByTaxpayer, ct);
                }
                else
                {
                    result.TotalItemsProcessed++;
                    result.FailedCount++;
                    result.Outcomes.Add(new BatchImportItemOutcomeDto
                    {
                        SourceName = fileName,
                        Success = false,
                        Action = "Failed",
                        Error = "فرمت فایل پشتیبانی نمی‌شود (فقط xlsx، csv و pdf)."
                    });
                    continue;
                }

                foreach (var parsed in parsedList)
                {
                    result.TotalItemsProcessed++;
                    try
                    {
                        var (detail, action) = await FinalizeWithStrategyAsync(
                            parsed,
                            sourceType,
                            fileName,
                            sqlConnectionId: null,
                            sqlSourceConfigJson: null,
                            userId,
                            saveDossier,
                            duplicateStrategy,
                            ct);

                        if (action == "Created") result.DossiersCreated++;
                        else if (action is "Replaced" or "Appended") result.DossiersUpdated++;

                        result.PrimaryDossier ??= detail;
                        result.Outcomes.Add(new BatchImportItemOutcomeDto
                        {
                            SourceName = fileName,
                            TaxpayerName = detail.TaxpayerName,
                            NationalId = detail.NationalId,
                            TaxSource = detail.TaxSource,
                            Success = true,
                            Action = action,
                            RowCount = detail.TotalRowCount,
                            Dossier = detail
                        });
                    }
                    catch (Exception itemEx)
                    {
                        result.FailedCount++;
                        result.Outcomes.Add(new BatchImportItemOutcomeDto
                        {
                            SourceName = fileName,
                            TaxpayerName = parsed.TaxpayerName,
                            NationalId = parsed.NationalId,
                            TaxSource = parsed.TaxSource,
                            Success = false,
                            Action = "Failed",
                            Error = itemEx.Message
                        });
                    }
                }
            }
            catch (Exception fileEx)
            {
                result.TotalItemsProcessed++;
                result.FailedCount++;
                result.Outcomes.Add(new BatchImportItemOutcomeDto
                {
                    SourceName = fileName,
                    Success = false,
                    Action = "Failed",
                    Error = fileEx.Message
                });
            }
        }

        if (result.TotalItemsProcessed == 0)
            return Result.Failure<BatchImportResultDto>("هیچ فایلی برای بارگذاری ارسال نشد.");

        return Result.Success(result);
    }

    public async Task<Result<SqlStatementInspectionResponseDto>> InspectSqlSourceAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        CancellationToken ct = default)
    {
        var inspectRes = await _sqlServerReportService.InspectObjectAsync(new SqlTableInspectionRequestDto
        {
            ConnectionId = connectionId,
            QueryMode = queryMode,
            SchemaName = schemaName,
            ObjectName = objectName,
            CustomSqlQuery = customSqlQuery,
            SampleRowsCount = 15
        }, ct);

        if (inspectRes.IsFailure)
            return Result.Failure<SqlStatementInspectionResponseDto>(inspectRes.Error);

        var ins = inspectRes.Value!;
        var availableCols = ins.Columns.Select(c => c.OriginalHeader).ToList();
        var suggested = AutoSuggestMapping(availableCols);

        var sampleByOrig = new List<Dictionary<string, object?>>(ins.SampleRows.Count);
        foreach (var row in ins.SampleRows)
        {
            var dict = new Dictionary<string, object?>();
            foreach (var col in ins.Columns)
            {
                row.TryGetValue(col.FieldName, out var val);
                dict[col.OriginalHeader] = val;
            }
            sampleByOrig.Add(dict);
        }

        return Result.Success(new SqlStatementInspectionResponseDto
        {
            ConnectionId = ins.ConnectionId,
            ConnectionName = ins.ConnectionName,
            QueryMode = ins.QueryMode,
            SchemaName = ins.SchemaName,
            ObjectName = ins.ObjectName,
            TotalEstimatedRows = ins.TotalEstimatedRows,
            AvailableColumns = availableCols,
            SuggestedMapping = suggested,
            SampleRows = sampleByOrig
        });
    }

    public async Task<Result<TaxStatementDossierDetailDto>> ImportFromSqlServerAsync(
        SqlStatementImportRequestDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<TaxStatementDossierDetailDto>("اجرای کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه (Admin) مجاز است.");
        }

        var rawResult = await _sqlServerReportService.ExecuteReadOnlyRawQueryAsync(
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            request.FilterColumn,
            request.FilterValue,
            request.MaxRows,
            ct);

        if (rawResult.IsFailure)
            return Result.Failure<TaxStatementDossierDetailDto>(rawResult.Error);

        var (_, rawRows) = rawResult.Value;
        var parsedList = MapSqlRowsToStatements(rawRows, request, splitByTaxpayer: false);
        var sourceName = string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase)
            ? "SQL Custom Query"
            : $"[{request.SchemaName}].[{request.ObjectName}]";

        var configJson = JsonSerializer.Serialize(request, JsonOptions);

        var (detail, _) = await FinalizeWithStrategyAsync(
            parsedList[0],
            TaxStatementSourceType.SqlServer,
            sourceName,
            request.ConnectionId,
            configJson,
            userId,
            request.SaveDossier,
            request.DuplicateStrategy,
            ct);
        return Result.Success(detail);
    }

    public async Task<Result<BatchImportResultDto>> ImportFromSqlServerBatchAsync(
        SqlStatementImportRequestDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<BatchImportResultDto>("اجرای کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه (Admin) مجاز است.");
        }

        Result<(List<string> Columns, List<Dictionary<string, object?>> Rows)> rawResult;
        var selectedNids = (request.SelectedNationalIds ?? new List<string>())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (selectedNids.Count > 0)
        {
            if (!request.ColumnMapping.TryGetValue("nationalId", out var nidCol) || string.IsNullOrWhiteSpace(nidCol))
                return Result.Failure<BatchImportResultDto>("برای دریافت شناسه‌های ملی انتخاب‌شده، نگاشت ستون «شناسه ملی» الزامی است.");

            rawResult = await _sqlServerReportService.ExecuteReadOnlyMultiFilterQueryAsync(
                request.ConnectionId,
                request.QueryMode,
                request.SchemaName,
                request.ObjectName,
                request.CustomSqlQuery,
                nidCol,
                selectedNids,
                request.MaxRows,
                ct);
        }
        else
        {
            rawResult = await _sqlServerReportService.ExecuteReadOnlyRawQueryAsync(
                request.ConnectionId,
                request.QueryMode,
                request.SchemaName,
                request.ObjectName,
                request.CustomSqlQuery,
                request.FilterColumn,
                request.FilterValue,
                request.MaxRows,
                ct);
        }

        if (rawResult.IsFailure)
            return Result.Failure<BatchImportResultDto>(rawResult.Error);

        var (_, rawRows) = rawResult.Value;
        List<ParsedStatementResult> parsedList;
        try
        {
            parsedList = MapSqlRowsToStatements(rawRows, request, request.SplitByTaxpayer);
        }
        catch (Exception ex)
        {
            return Result.Failure<BatchImportResultDto>(ex.Message);
        }

        var sourceName = string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase)
            ? "SQL Custom Query"
            : $"[{request.SchemaName}].[{request.ObjectName}]";

        var batchResult = new BatchImportResultDto
        {
            TotalRowsFetched = rawRows.Count
        };
        if ((request.MaxRows > 0 && rawRows.Count >= request.MaxRows) || rawRows.Count >= 1_000_000)
        {
            batchResult.IsTruncated = true;
            batchResult.TruncationWarning = $"توجه: تعداد ردیف‌های دریافتی به سقف مجاز ({rawRows.Count:N0} ردیف) رسیده است و ممکن است بخشی از رکوردهای جدول دریافت نشده باشد.";
        }
        var hasNidCol = request.ColumnMapping.TryGetValue("nationalId", out var mappedNidCol) && !string.IsNullOrWhiteSpace(mappedNidCol);

        foreach (var parsed in parsedList)
        {
            batchResult.TotalItemsProcessed++;
            try
            {
                // Clone per-taxpayer SQL sync config so single-dossier RefreshFromSqlServerAsync refreshes only this taxpayer
                var perDossierReq = new SqlStatementImportRequestDto
                {
                    ConnectionId = request.ConnectionId,
                    QueryMode = request.QueryMode,
                    SchemaName = request.SchemaName,
                    ObjectName = request.ObjectName,
                    CustomSqlQuery = request.CustomSqlQuery,
                    ColumnMapping = request.ColumnMapping,
                    FilterColumn = hasNidCol && !string.IsNullOrWhiteSpace(parsed.NationalId) ? mappedNidCol : request.FilterColumn,
                    FilterValue = hasNidCol && !string.IsNullOrWhiteSpace(parsed.NationalId) ? parsed.NationalId : request.FilterValue,
                    MaxRows = request.MaxRows,
                    SaveDossier = request.SaveDossier,
                    SplitByTaxpayer = false,
                    DuplicateStrategy = request.DuplicateStrategy,
                    TaxpayerName = parsed.TaxpayerName,
                    NationalId = parsed.NationalId,
                    TaxSource = parsed.TaxSource
                };
                var configJson = JsonSerializer.Serialize(perDossierReq, JsonOptions);

                var (detail, action) = await FinalizeWithStrategyAsync(
                    parsed,
                    TaxStatementSourceType.SqlServer,
                    sourceName,
                    request.ConnectionId,
                    configJson,
                    userId,
                    request.SaveDossier,
                    request.DuplicateStrategy,
                    ct);

                if (action == "Created") batchResult.DossiersCreated++;
                else if (action is "Replaced" or "Appended") batchResult.DossiersUpdated++;

                batchResult.PrimaryDossier ??= detail;
                batchResult.Outcomes.Add(new BatchImportItemOutcomeDto
                {
                    SourceName = sourceName,
                    TaxpayerName = detail.TaxpayerName,
                    NationalId = detail.NationalId,
                    TaxSource = detail.TaxSource,
                    Success = true,
                    Action = action,
                    RowCount = detail.TotalRowCount,
                    Dossier = detail
                });
            }
            catch (Exception ex)
            {
                batchResult.FailedCount++;
                batchResult.Outcomes.Add(new BatchImportItemOutcomeDto
                {
                    SourceName = sourceName,
                    TaxpayerName = parsed.TaxpayerName,
                    NationalId = parsed.NationalId,
                    Success = false,
                    Action = "Failed",
                    Error = ex.Message
                });
            }
        }

        return Result.Success(batchResult);
    }

    public async Task<Result<List<TaxSqlStatementSourceDto>>> GetSqlSourcesAsync(CancellationToken ct = default)
    {
        var items = await _repository.GetSqlSourcesAsync(ct);
        return Result.Success(items.Select(MapSqlSourceDto).ToList());
    }

    public async Task<Result<TaxSqlStatementSourceDto>> SaveSqlSourceAsync(
        SaveTaxSqlStatementSourceDto request,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default)
    {
        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<TaxSqlStatementSourceDto>("ذخیره کوئری سفارشی SELECT صرفاً برای مدیر ارشد سامانه مجاز است.");
        }

        var mappingJson = JsonSerializer.Serialize(request.ColumnMapping ?? new Dictionary<string, string>(), JsonOptions);
        var entity = TaxSqlStatementSource.Create(
            request.Title,
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            mappingJson,
            userId);

        await _repository.AddSqlSourceAsync(entity, ct);
        return Result.Success(MapSqlSourceDto(entity));
    }

    public async Task<Result<bool>> DeleteSqlSourceAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await _repository.GetSqlSourceByIdAsync(id, ct);
        if (existing == null)
            return Result.Failure<bool>("منبع SQL مورد نظر یافت نشد.");

        await _repository.DeleteSqlSourceAsync(existing, ct);
        return Result.Success(true);
    }

    public async Task<Result<SqlTaxStatementDirectoryResultDto>> QuerySqlDirectoryAsync(
        SqlTaxStatementDirectoryRequestDto request,
        CancellationToken ct = default)
    {
        var resolved = await ResolveSqlParamsAsync(
            request.SqlSourceId,
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            request.ColumnMapping,
            ct);

        if (resolved.IsFailure)
            return Result.Failure<SqlTaxStatementDirectoryResultDto>(resolved.Error);

        var p = resolved.Value;
        return await _sqlServerReportService.QueryTaxStatementDirectoryAsync(
            p.ConnectionId,
            p.QueryMode,
            p.SchemaName,
            p.ObjectName,
            p.CustomSqlQuery,
            p.Mapping,
            request.Search,
            request.PageNumber,
            request.PageSize,
            ct);
    }

    public async Task<Result<TaxStatementDossierDetailDto>> LoadTaxpayerLiveFromSqlAsync(
        SqlLiveLoadTaxpayerRequestDto request,
        Guid? userId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.NationalId))
            return Result.Failure<TaxStatementDossierDetailDto>("شناسه ملی مؤدی برای بارگذاری زنده الزامی است.");

        var resolved = await ResolveSqlParamsAsync(
            request.SqlSourceId,
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            request.ColumnMapping,
            ct);

        if (resolved.IsFailure)
            return Result.Failure<TaxStatementDossierDetailDto>(resolved.Error);

        var p = resolved.Value;
        if (!p.Mapping.TryGetValue("nationalId", out var nidCol) || string.IsNullOrWhiteSpace(nidCol))
            return Result.Failure<TaxStatementDossierDetailDto>("ستون «شناسه ملی» در منبع SQL نگاشت نشده است.");

        var rawResult = await _sqlServerReportService.ExecuteReadOnlyRawQueryAsync(
            p.ConnectionId,
            p.QueryMode,
            p.SchemaName,
            p.ObjectName,
            p.CustomSqlQuery,
            nidCol,
            request.NationalId.Trim(),
            maxRows: 0,
            ct);

        if (rawResult.IsFailure)
            return Result.Failure<TaxStatementDossierDetailDto>(rawResult.Error);

        var (_, rawRows) = rawResult.Value;
        var importReq = new SqlStatementImportRequestDto
        {
            ConnectionId = p.ConnectionId,
            QueryMode = p.QueryMode,
            SchemaName = p.SchemaName,
            ObjectName = p.ObjectName,
            CustomSqlQuery = p.CustomSqlQuery,
            ColumnMapping = p.Mapping,
            FilterColumn = nidCol,
            FilterValue = request.NationalId.Trim(),
            MaxRows = 0,
            SaveDossier = request.SaveDossier,
            SplitByTaxpayer = false,
            DuplicateStrategy = request.DuplicateStrategy,
            TaxpayerName = request.TaxpayerName,
            NationalId = request.NationalId.Trim(),
            TaxSource = request.TaxSource
        };

        var parsedList = MapSqlRowsToStatements(rawRows, importReq, splitByTaxpayer: false);
        var sourceName = string.Equals(p.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase)
            ? "SQL Custom Query"
            : $"[{p.SchemaName}].[{p.ObjectName}]";
        var configJson = JsonSerializer.Serialize(importReq, JsonOptions);

        var (detail, _) = await FinalizeWithStrategyAsync(
            parsedList[0],
            TaxStatementSourceType.SqlServer,
            sourceName,
            p.ConnectionId,
            configJson,
            userId,
            request.SaveDossier,
            request.DuplicateStrategy,
            ct);

        return Result.Success(detail);
    }

    public async Task<Result<SqlSyncFromExcelPreviewDto>> PreviewSqlSyncFromExcelAsync(
        Guid sqlSourceId,
        Stream stream,
        string fileName,
        string scopeMode,
        CancellationToken ct = default)
    {
        var source = await _repository.GetSqlSourceByIdAsync(sqlSourceId, ct);
        if (source == null)
            return Result.Failure<SqlSyncFromExcelPreviewDto>("منبع SQL انتخاب‌شده یافت نشد.");

        var mapping = JsonSerializer.Deserialize<Dictionary<string, string>>(source.ColumnMappingJson, JsonOptions)
                      ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var grouped = await _excelParser.ParseGroupedAsync(stream, fileName, splitByTaxpayer: true, ct);
            var allEntries = grouped.SelectMany(g => g.Entries).ToList();

            return await _sqlServerReportService.PreviewTaxStatementSqlSyncAsync(
                source.Id,
                source.Title,
                source.ConnectionId,
                source.QueryMode,
                source.SchemaName,
                source.ObjectName,
                mapping,
                scopeMode,
                allEntries,
                ct);
        }
        catch (Exception ex)
        {
            return Result.Failure<SqlSyncFromExcelPreviewDto>(ex.Message);
        }
    }

    public async Task<Result<ExecuteSqlSyncFromExcelResultDto>> ExecuteSqlSyncFromExcelAsync(
        ExecuteSqlSyncFromExcelRequestDto request,
        Guid? userId,
        string username,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var source = await _repository.GetSqlSourceByIdAsync(request.SqlSourceId, ct);
        if (source == null)
            return Result.Failure<ExecuteSqlSyncFromExcelResultDto>("منبع SQL انتخاب‌شده یافت نشد.");

        var mapping = JsonSerializer.Deserialize<Dictionary<string, string>>(source.ColumnMappingJson, JsonOptions)
                      ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var execResult = await _sqlServerReportService.ExecuteTaxStatementSqlSyncAsync(
            source.ConnectionId,
            source.SchemaName,
            source.ObjectName,
            mapping,
            request.ScopeMode,
            request.ConfirmedNationalIds,
            request.Entries,
            userId,
            username,
            ipAddress,
            ct);

        if (execResult.IsFailure)
            return execResult;

        var res = execResult.Value!;

        if (request.AlsoUpdateLocalDossiers)
        {
            var cleanNids = new HashSet<string>(
                request.ConfirmedNationalIds.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()),
                StringComparer.Ordinal);

            var groups = request.Entries
                .Where(e => !string.IsNullOrWhiteSpace(e.RowNationalId) && cleanNids.Contains(e.RowNationalId!.Trim()))
                .GroupBy(e => e.RowNationalId!.Trim(), StringComparer.Ordinal);

            int localUpdated = 0;
            mapping.TryGetValue("nationalId", out var nidCol);
            var tableName = $"[{source.SchemaName}].[{source.ObjectName}]";

            foreach (var grp in groups)
            {
                var list = grp.ToList();
                for (int i = 0; i < list.Count; i++) list[i].RowOrder = i + 1;

                var name = list.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                           ?? $"پرونده مؤدی ({grp.Key})";
                var taxSrc = list.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

                var parsed = new ParsedStatementResult(
                    TaxpayerName: name,
                    NationalId: grp.Key,
                    EconomicCode: null,
                    TaxSource: taxSrc,
                    TaxOffice: null,
                    Entries: list,
                    Warnings: new List<string>());

                var perDossierReq = new SqlStatementImportRequestDto
                {
                    ConnectionId = source.ConnectionId,
                    QueryMode = source.QueryMode,
                    SchemaName = source.SchemaName,
                    ObjectName = source.ObjectName,
                    ColumnMapping = mapping,
                    FilterColumn = nidCol,
                    FilterValue = grp.Key,
                    MaxRows = 0,
                    SaveDossier = true,
                    SplitByTaxpayer = false,
                    DuplicateStrategy = "ReplaceByNationalId",
                    TaxpayerName = name,
                    NationalId = grp.Key,
                    TaxSource = taxSrc
                };

                await FinalizeWithStrategyAsync(
                    parsed,
                    TaxStatementSourceType.SqlServer,
                    tableName,
                    source.ConnectionId,
                    JsonSerializer.Serialize(perDossierReq, JsonOptions),
                    userId,
                    saveDossier: true,
                    duplicateStrategy: "ReplaceByNationalId",
                    ct);
                localUpdated++;
            }

            res.LocalDossiersUpdated = localUpdated;
        }

        return Result.Success(res);
    }

    public async Task<Result<TaxStatementDossierDetailDto>> RefreshFromSqlServerAsync(
        Guid dossierId,
        Guid? userId,
        string? userRole,
        CancellationToken ct = default)
    {
        var dossier = await _repository.GetDossierByIdAsync(dossierId, ct);
        if (dossier == null)
            return Result.Failure<TaxStatementDossierDetailDto>("پرونده مورد نظر یافت نشد.");

        if (dossier.SourceType != TaxStatementSourceType.SqlServer || string.IsNullOrWhiteSpace(dossier.SqlSourceConfigJson))
            return Result.Failure<TaxStatementDossierDetailDto>("این پرونده به منبع SQL Server متصل نیست.");

        var request = JsonSerializer.Deserialize<SqlStatementImportRequestDto>(dossier.SqlSourceConfigJson, JsonOptions);
        if (request == null)
            return Result.Failure<TaxStatementDossierDetailDto>("پیکربندی اتصال SQL این پرونده نامعتبر است.");

        if (string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<TaxStatementDossierDetailDto>("به‌روزرسانی پرونده مبتنی بر کوئری سفارشی صرفاً توسط مدیر ارشد سامانه مجاز است.");
        }

        var rawResult = await _sqlServerReportService.ExecuteReadOnlyRawQueryAsync(
            request.ConnectionId,
            request.QueryMode,
            request.SchemaName,
            request.ObjectName,
            request.CustomSqlQuery,
            request.FilterColumn,
            request.FilterValue,
            request.MaxRows,
            ct);

        if (rawResult.IsFailure)
            return Result.Failure<TaxStatementDossierDetailDto>(rawResult.Error);

        var (_, rawRows) = rawResult.Value;
        var parsed = MapSqlRowsToStatements(rawRows, request, splitByTaxpayer: false)[0];
        var newEntries = parsed.Entries.Select(dto => ToEntity(dossier.Id, dto)).ToList();

        var totalDebit = parsed.Entries.Sum(e => e.Debit);
        var totalCredit = parsed.Entries.Sum(e => e.Credit);
        var totalPenalty = _engine.ComputePenalties(parsed.Entries).Sum(p => p.Penalty);
        var yearsSpan = TaxDebtCalculationEngine.ComputeYearsSpan(parsed.Entries);

        dossier.UpdateTotals(newEntries.Count, totalDebit, totalCredit, totalPenalty, yearsSpan);
        await _repository.ReplaceEntriesAsync(dossier, newEntries, ct);
        await _repository.UpdateDossierAsync(dossier, ct);

        var reloaded = await _repository.GetDossierWithEntriesAsync(dossier.Id, ct);
        return Result.Success(MapDetail(reloaded!, parsed.Warnings));
    }

    public async Task<Result<TaxStatementDossierSummaryDto>> UpdateDossierIdentityAsync(
        Guid id,
        UpdateTaxStatementIdentityDto request,
        CancellationToken ct = default)
    {
        var dossier = await _repository.GetDossierByIdAsync(id, ct);
        if (dossier == null)
            return Result.Failure<TaxStatementDossierSummaryDto>("پرونده صورت وضعیت مورد نظر یافت نشد.");

        dossier.UpdateIdentity(
            request.TaxpayerName,
            request.NationalId,
            request.EconomicCode,
            request.TaxSource,
            request.TaxOffice);

        await _repository.UpdateDossierAsync(dossier, ct);
        return Result.Success(MapSummary(dossier));
    }

    public async Task<Result<bool>> DeleteDossierAsync(Guid id, CancellationToken ct = default)
    {
        var dossier = await _repository.GetDossierByIdAsync(id, ct);
        if (dossier == null)
            return Result.Failure<bool>("پرونده صورت وضعیت مورد نظر یافت نشد.");

        await _repository.DeleteDossierAsync(dossier, ct);
        return Result.Success(true);
    }

    public async Task<Result<int>> DeleteDossiersBatchAsync(List<Guid> ids, CancellationToken ct = default)
    {
        if (ids == null || ids.Count == 0)
            return Result.Failure<int>("هیچ پرونده‌ای برای حذف انتخاب نشده است.");

        var count = await _repository.DeleteDossiersBatchAsync(ids, ct);
        return Result.Success(count);
    }

    public async Task<Result<(byte[] FileBytes, string FileName)>> ExportExcelAsync(
        TaxStatementExportRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            UpdateTaxStatementIdentityDto identity;
            string yearsSpan;
            List<TaxStatementEntryDto> entries;

            if (request.DossierId.HasValue)
            {
                var dossier = await _repository.GetDossierWithEntriesAsync(request.DossierId.Value, ct);
                if (dossier == null)
                    return Result.Failure<(byte[], string)>("پرونده صورت وضعیت مورد نظر یافت نشد.");

                identity = new UpdateTaxStatementIdentityDto
                {
                    TaxpayerName = request.Identity?.TaxpayerName ?? dossier.TaxpayerName,
                    NationalId = request.Identity?.NationalId ?? dossier.NationalId,
                    EconomicCode = request.Identity?.EconomicCode ?? dossier.EconomicCode,
                    TaxSource = request.Identity?.TaxSource ?? dossier.TaxSource,
                    TaxOffice = request.Identity?.TaxOffice ?? dossier.TaxOffice
                };
                entries = dossier.Entries.OrderBy(e => e.RowOrder).Select(MapEntryDto).ToList();
                yearsSpan = dossier.YearsSpan ?? TaxDebtCalculationEngine.ComputeYearsSpan(entries);
            }
            else if (request.Entries != null && request.Entries.Count > 0)
            {
                identity = request.Identity ?? new UpdateTaxStatementIdentityDto { TaxpayerName = "پرونده مالیاتی بارگذاری‌شده" };
                entries = request.Entries;
                yearsSpan = request.YearsSpan ?? TaxDebtCalculationEngine.ComputeYearsSpan(entries);
            }
            else
            {
                return Result.Failure<(byte[], string)>("هیچ داده‌ای برای صدور فایل اکسل وجود ندارد.");
            }

            var bytes = _excelExporter.GenerateExcel(identity, yearsSpan, entries, request, _engine);
            var safeCode = Regex.Replace(identity.NationalId ?? "گزارش", @"[—\s\/\\:*?""<>|]", string.Empty);
            if (string.IsNullOrWhiteSpace(safeCode)) safeCode = "گزارش";

            var prefix = request.ExportScope?.ToLowerInvariant() switch
            {
                "penalty" => "جریمه-دیرکرد",
                "allrows" => "ریز-کل-تراکنش‌ها",
                _ => "صورت-وضعیت-بدهی"
            };

            return Result.Success((bytes, $"{prefix}-{safeCode}.xlsx"));
        }
        catch (Exception ex)
        {
            return Result.Failure<(byte[], string)>($"خطا در تولید فایل اکسل: {ex.Message}");
        }
    }

    private async Task<Result<(Guid ConnectionId, string QueryMode, string SchemaName, string ObjectName, string? CustomSqlQuery, Dictionary<string, string> Mapping)>> ResolveSqlParamsAsync(
        Guid? sqlSourceId,
        Guid? connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        Dictionary<string, string>? columnMapping,
        CancellationToken ct)
    {
        if (sqlSourceId.HasValue)
        {
            var src = await _repository.GetSqlSourceByIdAsync(sqlSourceId.Value, ct);
            if (src == null)
                return Result.Failure<(Guid, string, string, string, string?, Dictionary<string, string>)>("منبع SQL ذخیره‌شده یافت نشد.");

            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(src.ColumnMappingJson, JsonOptions)
                      ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            return Result.Success((src.ConnectionId, src.QueryMode, src.SchemaName, src.ObjectName, src.CustomSqlQuery, map));
        }

        if (!connectionId.HasValue || connectionId.Value == Guid.Empty)
            return Result.Failure<(Guid, string, string, string, string?, Dictionary<string, string>)>("شناسه اتصال SQL Server الزامی است.");

        return Result.Success((
            connectionId.Value,
            queryMode,
            schemaName,
            objectName,
            customSqlQuery,
            columnMapping ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
    }

    private async Task<(TaxStatementDossierDetailDto Detail, string Action)> FinalizeWithStrategyAsync(
        ParsedStatementResult parsed,
        TaxStatementSourceType sourceType,
        string? sourceFileName,
        Guid? sqlConnectionId,
        string? sqlSourceConfigJson,
        Guid? userId,
        bool saveDossier,
        string duplicateStrategy,
        CancellationToken ct)
    {
        var strategy = string.IsNullOrWhiteSpace(duplicateStrategy) ? "CreateNew" : duplicateStrategy.Trim();

        if (saveDossier && !string.IsNullOrWhiteSpace(parsed.NationalId) &&
            (string.Equals(strategy, "ReplaceByNationalId", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(strategy, "AppendByNationalId", StringComparison.OrdinalIgnoreCase)))
        {
            var existing = await _repository.FindByNationalIdAsync(parsed.NationalId, parsed.TaxSource, ct);
            if (existing != null)
            {
                if (string.Equals(strategy, "ReplaceByNationalId", StringComparison.OrdinalIgnoreCase))
                {
                    var newEntities = parsed.Entries.Select(dto => ToEntity(existing.Id, dto)).ToList();
                    var yearsSpanR = TaxDebtCalculationEngine.ComputeYearsSpan(parsed.Entries);
                    var drR = parsed.Entries.Sum(e => e.Debit);
                    var crR = parsed.Entries.Sum(e => e.Credit);
                    var penR = _engine.ComputePenalties(parsed.Entries).Sum(p => p.Penalty);

                    if (!string.IsNullOrWhiteSpace(parsed.TaxpayerName) && parsed.TaxpayerName != "پرونده مالیاتی بارگذاری‌شده")
                    {
                        existing.UpdateIdentity(parsed.TaxpayerName, parsed.NationalId, parsed.EconomicCode ?? existing.EconomicCode, parsed.TaxSource ?? existing.TaxSource, parsed.TaxOffice ?? existing.TaxOffice);
                    }
                    if (sqlConnectionId.HasValue)
                        existing.UpdateSqlSyncMetadata(sqlConnectionId, sqlSourceConfigJson);

                    existing.UpdateTotals(newEntities.Count, drR, crR, penR, yearsSpanR);
                    await _repository.ReplaceEntriesAsync(existing, newEntities, ct);
                    await _repository.UpdateDossierAsync(existing, ct);

                    var reloadedR = await _repository.GetDossierWithEntriesAsync(existing.Id, ct);
                    return (MapDetail(reloadedR!, parsed.Warnings), "Replaced");
                }
                else // AppendByNationalId
                {
                    var loadedExisting = await _repository.GetDossierWithEntriesAsync(existing.Id, ct);
                    var baseOrder = loadedExisting!.Entries.Count > 0 ? loadedExisting.Entries.Max(e => e.RowOrder) : 0;
                    var appendedDtos = parsed.Entries.Select((dto, idx) =>
                    {
                        dto.RowOrder = baseOrder + idx + 1;
                        return dto;
                    }).ToList();
                    var appendedEntities = appendedDtos.Select(dto => ToEntity(existing.Id, dto)).ToList();

                    var combinedDtos = loadedExisting.Entries.OrderBy(e => e.RowOrder).Select(MapEntryDto).Concat(appendedDtos).ToList();
                    var yearsSpanA = TaxDebtCalculationEngine.ComputeYearsSpan(combinedDtos);
                    var drA = combinedDtos.Sum(e => e.Debit);
                    var crA = combinedDtos.Sum(e => e.Credit);
                    var penA = _engine.ComputePenalties(combinedDtos).Sum(p => p.Penalty);

                    existing.UpdateTotals(combinedDtos.Count, drA, crA, penA, yearsSpanA);
                    await _repository.AppendEntriesAsync(existing, appendedEntities, ct);
                    await _repository.UpdateDossierAsync(existing, ct);

                    var reloadedA = await _repository.GetDossierWithEntriesAsync(existing.Id, ct);
                    return (MapDetail(reloadedA!, parsed.Warnings), "Appended");
                }
            }
        }

        var yearsSpan = TaxDebtCalculationEngine.ComputeYearsSpan(parsed.Entries);
        var totalDebit = parsed.Entries.Sum(e => e.Debit);
        var totalCredit = parsed.Entries.Sum(e => e.Credit);
        var totalPenalty = _engine.ComputePenalties(parsed.Entries).Sum(p => p.Penalty);

        var dossier = TaxStatementDossier.Create(
            parsed.TaxpayerName,
            parsed.NationalId,
            parsed.EconomicCode,
            parsed.TaxSource,
            parsed.TaxOffice,
            yearsSpan,
            sourceType,
            sourceFileName,
            sqlConnectionId,
            sqlSourceConfigJson,
            userId);

        dossier.UpdateTotals(parsed.Entries.Count, totalDebit, totalCredit, totalPenalty, yearsSpan);

        if (saveDossier)
        {
            var entityRows = parsed.Entries.Select(dto => ToEntity(dossier.Id, dto)).ToList();
            await _repository.AddDossierAsync(dossier, entityRows, ct);
        }

        var detail = MapSummaryToDetail(dossier, parsed.Entries, parsed.Warnings);
        return (detail, saveDossier ? "Created" : "Preview");
    }

    private static List<ParsedStatementResult> MapSqlRowsToStatements(
        List<Dictionary<string, object?>> rawRows,
        SqlStatementImportRequestDto request,
        bool splitByTaxpayer)
    {
        if (rawRows.Count == 0)
            throw new InvalidOperationException("هیچ ردیفی از جدول یا کوئری SQL Server با شرایط انتخاب‌شده یافت نشد.");

        var map = request.ColumnMapping;
        string? GetMapped(Dictionary<string, object?> row, string canonicalKey)
        {
            if (!map.TryGetValue(canonicalKey, out var sqlCol) || string.IsNullOrWhiteSpace(sqlCol))
                return null;
            if (!row.TryGetValue(sqlCol, out var val) || val == null || val == DBNull.Value)
                return null;
            return FormatSqlCell(val);
        }

        object? GetMappedRaw(Dictionary<string, object?> row, string canonicalKey)
        {
            if (!map.TryGetValue(canonicalKey, out var sqlCol) || string.IsNullOrWhiteSpace(sqlCol))
                return null;
            row.TryGetValue(sqlCol, out var val);
            return val == DBNull.Value ? null : val;
        }

        var entries = new List<TaxStatementEntryDto>(rawRows.Count);
        int order = 1;

        foreach (var row in rawRows)
        {
            decimal amt = 0m;
            string dir = "debit";

            if (map.ContainsKey("amount") && !string.IsNullOrWhiteSpace(map["amount"]))
            {
                amt = TaxDebtCalculationEngine.ParseNum(GetMappedRaw(row, "amount"));
                if (amt == 0m) continue;

                dir = TaxDebtCalculationEngine.NormalizeDirection(GetMapped(row, "dir"), amt);
            }
            else
            {
                var dr = TaxDebtCalculationEngine.ParseNum(GetMappedRaw(row, "debit"));
                var cr = TaxDebtCalculationEngine.ParseNum(GetMappedRaw(row, "credit"));
                if (dr == 0m && cr == 0m) continue;
                if (dr > 0m)
                {
                    amt = dr;
                    dir = "debit";
                }
                else
                {
                    amt = cr;
                    dir = "credit";
                }
            }

            var effDir = amt < 0m ? (dir == "debit" ? "credit" : "debit") : dir;
            var absAmt = Math.Abs(amt);
            static string OrDash(string? s) => string.IsNullOrWhiteSpace(s) ? "-" : s.Trim();

            var rowNid = TaxDebtCalculationEngine.ToEnglishDigits(GetMapped(row, "nationalId"))?.Trim();
            if (string.IsNullOrWhiteSpace(rowNid) || rowNid == "-") rowNid = request.NationalId?.Trim();

            var rowName = GetMapped(row, "taxpayerName")?.Trim();
            if (string.IsNullOrWhiteSpace(rowName) || rowName == "-") rowName = request.TaxpayerName?.Trim();

            var rowSource = GetMapped(row, "taxSource")?.Trim();
            if (string.IsNullOrWhiteSpace(rowSource) || rowSource == "-") rowSource = request.TaxSource?.Trim();

            entries.Add(new TaxStatementEntryDto
            {
                RowOrder = order++,
                DebtType = OrDash(GetMapped(row, "debtType")),
                TxnType = OrDash(GetMapped(row, "txnType")),
                Year = TaxDebtCalculationEngine.ToEnglishDigits(OrDash(GetMapped(row, "year"))),
                Period = TaxDebtCalculationEngine.ToEnglishDigits(OrDash(GetMapped(row, "period"))),
                Desc = OrDash(GetMapped(row, "desc")),
                Entity = OrDash(GetMapped(row, "entity")),
                TxnId = OrDash(GetMapped(row, "txnId")),
                ValueDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetMappedRaw(row, "valueDate")),
                ApplyDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetMappedRaw(row, "applyDate")),
                SettleMark = OrDash(GetMapped(row, "settleMark")),
                SettleDate = TaxDebtCalculationEngine.NormalizeDateToJalali(GetMappedRaw(row, "settleDate")),
                Dir = dir,
                Amount = amt,
                Debit = effDir == "debit" ? absAmt : 0m,
                Credit = effDir == "credit" ? absAmt : 0m,
                RowNationalId = rowNid,
                RowTaxpayerName = rowName,
                RowTaxSource = rowSource
            });
        }

        if (entries.Count == 0)
            throw new InvalidOperationException("هیچ ردیف تراکنش دارای مبلغ غیرصفر در نتیجه کوئری SQL Server یافت نشد.");

        var distinctNids = entries
            .Select(e => e.RowNationalId)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (!splitByTaxpayer || distinctNids.Count <= 1)
        {
            var singleNid = distinctNids.FirstOrDefault() ?? request.NationalId;
            var singleName = entries.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                             ?? request.TaxpayerName
                             ?? (string.IsNullOrWhiteSpace(singleNid) ? $"گزارش SQL ({request.ObjectName})" : $"پرونده مؤدی ({singleNid})");
            var singleSrc = entries.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? request.TaxSource;

            return new List<ParsedStatementResult>
            {
                new(
                    TaxpayerName: singleName,
                    NationalId: singleNid,
                    EconomicCode: null,
                    TaxSource: singleSrc,
                    TaxOffice: null,
                    Entries: entries,
                    Warnings: new List<string>())
            };
        }

        var buckets = new Dictionary<string, List<TaxStatementEntryDto>>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            var key = string.IsNullOrWhiteSpace(e.RowNationalId) ? "__UNASSIGNED__" : e.RowNationalId!;
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<TaxStatementEntryDto>();
                buckets[key] = list;
            }
            list.Add(e);
        }

        var results = new List<ParsedStatementResult>(buckets.Count);
        foreach (var (key, list) in buckets)
        {
            for (int i = 0; i < list.Count; i++) list[i].RowOrder = i + 1;
            var nid = key == "__UNASSIGNED__" ? null : key;
            var name = list.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                       ?? (nid != null ? $"پرونده مؤدی ({nid})" : $"گزارش SQL ({request.ObjectName})");
            var src = list.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? request.TaxSource;

            results.Add(new ParsedStatementResult(
                TaxpayerName: name,
                NationalId: nid,
                EconomicCode: null,
                TaxSource: src,
                TaxOffice: null,
                Entries: list,
                Warnings: new List<string>()));
        }

        return results;
    }

    private static string FormatSqlCell(object val)
    {
        if (val is DateTime dt)
        {
            var pc = new PersianCalendar();
            return $"{pc.GetYear(dt):0000}/{pc.GetMonth(dt):00}/{pc.GetDayOfMonth(dt):00}";
        }
        if (val is DateTimeOffset dto)
        {
            var pc = new PersianCalendar();
            var local = dto.LocalDateTime;
            return $"{pc.GetYear(local):0000}/{pc.GetMonth(local):00}/{pc.GetDayOfMonth(local):00}";
        }
        if (val is bool b) return b ? "بلی" : "خیر";
        return val.ToString()?.Trim() ?? string.Empty;
    }

    private static Dictionary<string, string> AutoSuggestMapping(List<string> availableCols)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var normAvailable = availableCols.Select(c => (Raw: c, Norm: TaxDebtCalculationEngine.Norm(c))).ToList();

        foreach (var (canonical, aliases) in CanonicalSqlAliases)
        {
            string? match = null;
            foreach (var alias in aliases)
            {
                var nAlias = TaxDebtCalculationEngine.Norm(alias);
                var exact = normAvailable.FirstOrDefault(x => string.Equals(x.Norm, nAlias, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(exact.Raw))
                {
                    match = exact.Raw;
                    break;
                }
            }

            if (match == null)
            {
                foreach (var alias in aliases)
                {
                    var nAlias = TaxDebtCalculationEngine.Norm(alias);
                    var partial = normAvailable.FirstOrDefault(x => x.Norm.Contains(nAlias, StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(partial.Raw))
                    {
                        match = partial.Raw;
                        break;
                    }
                }
            }

            if (match != null)
                result[canonical] = match;
        }

        return result;
    }

    private static TaxStatementEntry ToEntity(Guid dossierId, TaxStatementEntryDto dto) =>
        TaxStatementEntry.Create(
            dossierId,
            dto.RowOrder,
            dto.DebtType,
            dto.TxnType,
            dto.Year,
            dto.Period,
            dto.Desc,
            dto.Entity,
            dto.TxnId,
            dto.ValueDate,
            dto.ApplyDate,
            dto.SettleMark,
            dto.SettleDate,
            dto.Dir,
            dto.Amount,
            dto.Debit,
            dto.Credit);

    private static TaxStatementEntryDto MapEntryDto(TaxStatementEntry e) => new()
    {
        Id = e.Id,
        RowOrder = e.RowOrder,
        DebtType = e.DebtType,
        TxnType = e.TxnType,
        Year = e.TaxYear,
        Period = e.Period,
        Desc = e.Description,
        Entity = e.Entity,
        TxnId = e.TxnId,
        ValueDate = e.ValueDate,
        ApplyDate = e.ApplyDate,
        SettleMark = e.SettleMark,
        SettleDate = e.SettleDate,
        Dir = e.Direction,
        Amount = e.Amount,
        Debit = e.Debit,
        Credit = e.Credit
    };

    private static TaxStatementDossierSummaryDto MapSummary(TaxStatementDossier d) => new()
    {
        Id = d.Id,
        Title = d.Title,
        TaxpayerName = d.TaxpayerName,
        NationalId = d.NationalId,
        EconomicCode = d.EconomicCode,
        TaxSource = d.TaxSource,
        TaxOffice = d.TaxOffice,
        YearsSpan = d.YearsSpan,
        SourceType = d.SourceType,
        SourceTypeLabel = d.SourceType switch
        {
            TaxStatementSourceType.Excel => "فایل اکسل (XLSX)",
            TaxStatementSourceType.Csv => "فایل CSV",
            TaxStatementSourceType.Pdf => "صورت حساب PDF",
            TaxStatementSourceType.SqlServer => "جدول / کوئری SQL Server",
            _ => "نامشخص"
        },
        SourceFileName = d.SourceFileName,
        SqlConnectionId = d.SqlConnectionId,
        TotalRowCount = d.TotalRowCount,
        TotalDebit = d.TotalDebit,
        TotalCredit = d.TotalCredit,
        NetBalance = d.NetBalance,
        CalculatedPenaltyTotal = d.CalculatedPenaltyTotal,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt
    };

    private static TaxStatementDossierDetailDto MapDetail(TaxStatementDossier d, List<string> warnings) =>
        MapSummaryToDetail(d, d.Entries.OrderBy(e => e.RowOrder).Select(MapEntryDto).ToList(), warnings);

    private static TaxStatementDossierDetailDto MapSummaryToDetail(
        TaxStatementDossier d,
        List<TaxStatementEntryDto> entries,
        List<string> warnings)
    {
        var summary = MapSummary(d);
        return new TaxStatementDossierDetailDto
        {
            Id = summary.Id,
            Title = summary.Title,
            TaxpayerName = summary.TaxpayerName,
            NationalId = summary.NationalId,
            EconomicCode = summary.EconomicCode,
            TaxSource = summary.TaxSource,
            TaxOffice = summary.TaxOffice,
            YearsSpan = summary.YearsSpan,
            SourceType = summary.SourceType,
            SourceTypeLabel = summary.SourceTypeLabel,
            SourceFileName = summary.SourceFileName,
            SqlConnectionId = summary.SqlConnectionId,
            SqlSourceConfigJson = d.SqlSourceConfigJson,
            TotalRowCount = summary.TotalRowCount,
            TotalDebit = summary.TotalDebit,
            TotalCredit = summary.TotalCredit,
            NetBalance = summary.NetBalance,
            CalculatedPenaltyTotal = summary.CalculatedPenaltyTotal,
            CreatedAt = summary.CreatedAt,
            UpdatedAt = summary.UpdatedAt,
            Warnings = warnings,
            Entries = entries
        };
    }

    private TaxSqlStatementSourceDto MapSqlSourceDto(TaxSqlStatementSource s) => new()
    {
        Id = s.Id,
        Title = s.Title,
        ConnectionId = s.ConnectionId,
        QueryMode = s.QueryMode,
        SchemaName = s.SchemaName,
        ObjectName = s.ObjectName,
        CustomSqlQuery = s.CustomSqlQuery,
        ColumnMapping = JsonSerializer.Deserialize<Dictionary<string, string>>(s.ColumnMappingJson, JsonOptions)
                        ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        CreatedAt = s.CreatedAt,
        UpdatedAt = s.UpdatedAt
    };
}
