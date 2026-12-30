using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniExcelLibs;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services.Reporting;

public class CustomDatasetService : ICustomDatasetService
{
    private readonly TaxSummaryDbContext _db;
    private readonly IReportingRepository _reportingRepository;
    private readonly ILogger<CustomDatasetService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public CustomDatasetService(
        TaxSummaryDbContext db,
        IReportingRepository reportingRepository,
        ILogger<CustomDatasetService> logger)
    {
        _db = db;
        _reportingRepository = reportingRepository;
        _logger = logger;
    }

    public async Task<Result<ExcelInspectionResultDto>> InspectExcelStreamAsync(
        Stream stream,
        string fileName,
        string? sheetName = null,
        int sampleRowsCount = 15,
        CancellationToken ct = default)
    {
        try
        {
            if (stream == null || stream.Length == 0)
                return Result.Failure<ExcelInspectionResultDto>("فایل اکسل بارگذاری شده خالی است.");

            // MiniExcel requires seekable stream
            Stream workStream = stream;
            MemoryStream? ms = null;
            if (!stream.CanSeek)
            {
                ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                ms.Position = 0;
                workStream = ms;
            }
            else
            {
                workStream.Position = 0;
            }

            var sheetNames = MiniExcel.GetSheetNames(workStream).ToList();
            if (sheetNames.Count == 0)
                return Result.Failure<ExcelInspectionResultDto>("هیچ برگه کاری (Worksheet) در فایل اکسل یافت نشد.");

            var selectedSheet = !string.IsNullOrWhiteSpace(sheetName) && sheetNames.Contains(sheetName)
                ? sheetName
                : sheetNames[0];

            workStream.Position = 0;
            var rows = workStream.Query(sheetName: selectedSheet, useHeaderRow: true).Take(sampleRowsCount).ToList();

            if (rows.Count == 0)
                return Result.Failure<ExcelInspectionResultDto>($"برگه کاری '{selectedSheet}' فاقد رکورد داده است.");

            // Extract original headers from first row
            var firstRow = (IDictionary<string, object>)rows[0];
            var rawHeaders = firstRow.Keys.Where(k => !string.IsNullOrWhiteSpace(k)).ToList();

            var columns = new List<CustomDatasetColumnDto>();
            int colIndex = 1;

            foreach (var rawHeader in rawHeaders)
            {
                var fieldName = $"c_{colIndex:02}";
                var persianLabel = rawHeader.Trim();

                // Gather sample non-empty values
                var sampleValues = new List<string>();
                foreach (var row in rows)
                {
                    var dict = (IDictionary<string, object>)row;
                    if (dict.TryGetValue(rawHeader, out var val) && val != null)
                    {
                        var s = val.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(s) && !sampleValues.Contains(s))
                        {
                            sampleValues.Add(s);
                            if (sampleValues.Count >= 5) break;
                        }
                    }
                }

                var dataType = CustomDatasetFieldHelper.InferDataType(persianLabel, sampleValues);
                var isCurrency = dataType == "currency";
                var isIdOrYear = dataType is "id" or "year";

                columns.Add(new CustomDatasetColumnDto
                {
                    FieldName = fieldName,
                    OriginalHeader = persianLabel,
                    PersianLabel = persianLabel,
                    DataType = dataType,
                    IsVisible = true,
                    IsSortable = true,
                    HasAggregateSum = isCurrency,
                    Aggregate = isCurrency ? "Sum" : null,
                    Alignment = isCurrency ? "left" : (isIdOrYear || dataType == "date" ? "center" : "right"),
                    DisplayOrder = colIndex,
                    SampleValues = sampleValues.Take(3).ToList()
                });

                colIndex++;
            }

            // Create sample rows mapped to safe fieldNames
            var sampleRows = new List<Dictionary<string, object?>>();
            foreach (var row in rows)
            {
                var dict = (IDictionary<string, object>)row;
                var sampleRow = new Dictionary<string, object?>();

                foreach (var col in columns)
                {
                    dict.TryGetValue(col.OriginalHeader, out var cellVal);
                    sampleRow[col.FieldName] = CustomDatasetFieldHelper.FormatSampleCellValue(cellVal, col.DataType);
                }

                sampleRows.Add(sampleRow);
            }

            var cleanBaseName = Path.GetFileNameWithoutExtension(fileName);
            var suggestedCode = CustomDatasetFieldHelper.GenerateSafeReportCode(cleanBaseName);
            var suggestedTitle = $"گزارش {cleanBaseName}";

            var result = new ExcelInspectionResultDto
            {
                FileName = fileName,
                FileSizeBytes = workStream.Length,
                SheetNames = sheetNames,
                SelectedSheet = selectedSheet,
                TotalEstimatedRows = rows.Count,
                SuggestedReportCode = suggestedCode,
                SuggestedReportTitle = suggestedTitle,
                Columns = columns,
                SampleRows = sampleRows
            };

            ms?.Dispose();
            return Result.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inspecting Excel file '{FileName}'", fileName);
            return Result.Failure<ExcelInspectionResultDto>($"خطا در بررسی ساختار فایل اکسل: {ex.Message}");
        }
    }

    public async Task<Result<ReportDefinitionDto>> CreateCustomDatasetAsync(
        Stream stream,
        string fileName,
        CreateCustomDatasetRequestDto request,
        Guid? createdByUserId,
        string? userRole = null,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.ReportCode))
                return Result.Failure<ReportDefinitionDto>("کد گزارش الزامی است.");

            if (string.IsNullOrWhiteSpace(request.Title))
                return Result.Failure<ReportDefinitionDto>("عنوان گزارش الزامی است.");

            if (request.Columns == null || request.Columns.Count == 0)
                return Result.Failure<ReportDefinitionDto>("تعریف ستون‌های گزارش الزامی است.");

            var cleanCode = CustomDatasetFieldHelper.GenerateSafeReportCode(request.ReportCode);

            // Check if code already exists
            var existing = await _reportingRepository.GetReportDefinitionByCodeAsync(cleanCode, ct);
            if (existing != null)
            {
                return Result.Failure<ReportDefinitionDto>($"گزارشی با کد '{cleanCode}' قبلاً در سامانه ثبت شده است.");
            }

            var tableName = $"custom_dataset_{cleanCode.ToLowerInvariant()}";

            // Prepare stream
            Stream workStream = stream;
            MemoryStream? ms = null;
            if (!stream.CanSeek)
            {
                ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                ms.Position = 0;
                workStream = ms;
            }
            else
            {
                workStream.Position = 0;
            }

            var sheetNames = MiniExcel.GetSheetNames(workStream).ToList();
            var targetSheet = !string.IsNullOrWhiteSpace(request.SheetName) && sheetNames.Contains(request.SheetName)
                ? request.SheetName
                : sheetNames.FirstOrDefault() ?? "Sheet1";

            // 1. Create SQLite Table
            await CreatePhysicalTableAsync(tableName, request.Columns, ct);

            // 2. Stream Data and Batch Insert
            workStream.Position = 0;
            int totalInserted = await StreamAndInsertRowsAsync(workStream, targetSheet, tableName, request.Columns, ct);

            // 3. Create Indexes for Filter Fields
            await CreateIndexesAsync(tableName, request.QuickFilterColumns, request.Columns, ct);

            var resolvedViewSettings = request.ViewSettings == null
                ? null
                : await ExecutiveReportingService.ResolveAuthorizedViewSettingsAsync(_db, request.ViewSettings, null, userRole, ct);

            // 4. Build Configuration JSON
            var configDto = new CustomDatasetConfigJsonDto
            {
                SourceType = "Excel",
                DatasetTableName = tableName,
                OriginalFileName = fileName,
                UploadedSheetName = targetSheet,
                TotalRowCount = totalInserted,
                DefaultSortField = request.DefaultSortField ?? request.Columns.FirstOrDefault(c => c.IsVisible)?.FieldName,
                DefaultSortDescending = request.DefaultSortDescending,
                QuickFilterColumns = request.QuickFilterColumns ?? new List<string>(),
                Columns = request.Columns,
                ViewSettings = resolvedViewSettings
            };

            var configJson = JsonSerializer.Serialize(configDto, JsonOptions);

            DateTime? calculatedExpiresAt = request.ExpiresAt;
            if (request.ValidityDays.HasValue && request.ValidityDays.Value > 0)
            {
                calculatedExpiresAt = DateTime.UtcNow.AddDays(request.ValidityDays.Value);
            }

            if (request.DomainSource <= 0 || !await _db.ReportCategories.AnyAsync(c => c.Id == request.DomainSource && c.IsActive, ct))
            {
                return Result.Failure<ReportDefinitionDto>("انتخاب دسته‌بندی موضوعی معتبر و فعال برای گزارش الزامی است.");
            }

            // 5. Create and Register ReportDefinition
            var report = ReportDefinition.Create(
                code: cleanCode,
                title: request.Title,
                description: string.IsNullOrWhiteSpace(request.Description)
                    ? $"گزارش داده‌های بارگذاری شده از {fileName} (تعداد رکورد: {totalInserted:N0})"
                    : request.Description,
                source: (ReportDomainSource)request.DomainSource,
                category: ReportCategory.Operational,
                type: ReportType.Tabular,
                configurationJson: configJson,
                isSystemReport: false,
                requiredRole: string.IsNullOrWhiteSpace(request.RequiredRole) || string.Equals(request.RequiredRole, "ALL", StringComparison.OrdinalIgnoreCase) ? null : request.RequiredRole.Trim(),
                createdByUserId: createdByUserId,
                expiresAt: calculatedExpiresAt);

            await _reportingRepository.AddReportDefinitionAsync(report, ct);

            ms?.Dispose();

            var dto = new ReportDefinitionDto
            {
                Id = report.Id,
                Code = report.Code,
                Title = report.Title,
                Description = report.Description,
                DomainSource = report.DomainSource,
                Category = report.Category,
                Type = report.Type,
                IsSystemReport = report.IsSystemReport,
                SourceKind = "Excel",
                IsActive = report.IsActive,
                RequiredRole = report.RequiredRole,
                ExpiresAt = report.ExpiresAt,
                IsExpired = report.IsExpired,
                CreatedAt = report.CreatedAt,
                UpdatedAt = report.UpdatedAt,
                IsPinned = report.IsPinned,
                PinnedAt = report.PinnedAt,
                DisplayOrder = report.DisplayOrder
            };
            ExecutiveReportingService.PopulateDtoMetadata(report, dto);

            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating custom dataset for report code '{ReportCode}'", request.ReportCode);
            return Result.Failure<ReportDefinitionDto>($"خطا در ایجاد گزارش و بارگذاری مجموعه داده: {ex.Message}");
        }
    }

    public async Task<Result<ReportDefinitionDto>> TweakCustomReportAsync(
        string reportCode,
        TweakCustomReportRequestDto request,
        string? userRole = null,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(reportCode))
                return Result.Failure<ReportDefinitionDto>("کد گزارش الزامی است.");

            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<ReportDefinitionDto>($"گزارش با کد '{reportCode}' یافت نشد.");

            var existingConfig = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions)
                ?? new CustomDatasetConfigJsonDto();

            // Update configuration settings
            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
            var previousColsByField = existingConfig.Columns
                .ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            existingConfig.DefaultSortField = request.DefaultSortField;
            existingConfig.DefaultSortDescending = request.DefaultSortDescending;
            existingConfig.QuickFilterColumns = request.QuickFilterColumns ?? new List<string>();
            if (request.Columns != null)
            {
                foreach (var col in request.Columns)
                {
                    if (previousColsByField.TryGetValue(col.FieldName, out var prevCol))
                    {
                        col.IsPrimaryKey = prevCol.IsPrimaryKey;
                        col.IsIdentity = prevCol.IsIdentity;
                        col.IsComputed = prevCol.IsComputed;
                        col.IsNullable = prevCol.IsNullable;
                        col.SqlDataType = prevCol.SqlDataType;
                        col.MaxLength = prevCol.MaxLength;

                        if (!isAdmin)
                        {
                            col.IsEditable = prevCol.IsEditable;
                        }
                        else if (col.IsIdentity || col.IsComputed || SqlServerReportService.IsReadOnlySqlType(col.SqlDataType))
                        {
                            col.IsEditable = false;
                        }
                    }
                    else if (!isAdmin)
                    {
                        col.IsEditable = false;
                    }
                }

                existingConfig.Columns = request.Columns;
            }
            if (request.DefaultPivotConfig != null)
            {
                existingConfig.DefaultPivotConfig = request.DefaultPivotConfig;
            }
            if (request.ViewSettings != null)
            {
                existingConfig.ViewSettings = await ExecutiveReportingService.ResolveAuthorizedViewSettingsAsync(
                    _db,
                    request.ViewSettings,
                    existingConfig.ViewSettings,
                    userRole,
                    ct);
            }

            if (existingConfig.SqlSource != null)
            {
                existingConfig.SourceType = "SqlServer";
                if (request.BaseFilters != null)
                    existingConfig.SqlSource.BaseFilters = request.BaseFilters;

                if (request.OfficeScopeColumnName != null)
                    existingConfig.SqlSource.OfficeScopeColumnName = string.IsNullOrWhiteSpace(request.OfficeScopeColumnName)
                        ? null
                        : request.OfficeScopeColumnName.Trim();

                if (!string.IsNullOrWhiteSpace(request.CustomSqlQuery) &&
                    string.Equals(existingConfig.SqlSource.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
                {
                    var qv = SqlServerReportService.ValidateReadOnlySelectQuery(request.CustomSqlQuery);
                    if (qv.IsFailure)
                        return Result.Failure<ReportDefinitionDto>(qv.Error);
                    existingConfig.SqlSource.CustomSqlQuery = qv.Value;
                }

                if (request.RowEditPolicy != null)
                {
                    if (!isAdmin)
                        return Result.Failure<ReportDefinitionDto>("تغییر تنظیمات مجوز ویرایش سطرهای SQL Server صرفاً برای مدیر ارشد سامانه (Admin) مجاز است.");

                    if (request.RowEditPolicy.Enabled)
                    {
                        var isTable = string.Equals(existingConfig.SqlSource.QueryMode, "TableOrView", StringComparison.OrdinalIgnoreCase) &&
                                      string.Equals(existingConfig.SqlSource.ObjectType, "TABLE", StringComparison.OrdinalIgnoreCase);
                        if (!isTable)
                            return Result.Failure<ReportDefinitionDto>("امکان تغییر سطرها فقط برای جداول مستقیم (Table) پشتیبانی می‌شود.");

                        var pkCols = existingConfig.Columns
                            .Where(c => c.IsPrimaryKey && !string.IsNullOrWhiteSpace(c.OriginalHeader))
                            .Select(c => c.OriginalHeader)
                            .ToList();

                        if (pkCols.Count == 0 && existingConfig.SqlSource.RowEditPolicy?.PrimaryKeyColumns?.Count > 0)
                            pkCols = existingConfig.SqlSource.RowEditPolicy.PrimaryKeyColumns;

                        if (pkCols.Count == 0)
                            return Result.Failure<ReportDefinitionDto>("کلید اصلی جدول در ساختار گزارش ثبت نشده است. لطفاً ابتدا از زبانه «نگهداری داده‌ها» گزینه «همگام‌سازی ستون‌ها با SQL Server» را اجرا کنید.");

                        if (!request.RowEditPolicy.AllowUpdate && !request.RowEditPolicy.AllowInsert && !request.RowEditPolicy.AllowDelete)
                            return Result.Failure<ReportDefinitionDto>("حداقل یکی از مجوزهای ویرایش، افزودن یا حذف سطر باید انتخاب شود.");

                        existingConfig.SqlSource.RowEditPolicy = new SqlRowEditPolicyDto
                        {
                            Enabled = true,
                            AllowUpdate = request.RowEditPolicy.AllowUpdate,
                            AllowInsert = request.RowEditPolicy.AllowInsert,
                            AllowDelete = request.RowEditPolicy.AllowDelete,
                            PrimaryKeyColumns = pkCols,
                            AllowedRoles = (request.RowEditPolicy.AllowedRoles ?? new List<string>())
                                .Where(r => !string.IsNullOrWhiteSpace(r))
                                .Select(r => r.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList(),
                            AllowedUserIds = (request.RowEditPolicy.AllowedUserIds ?? new List<Guid>())
                                .Where(id => id != Guid.Empty)
                                .Distinct()
                                .ToList()
                        };
                    }
                    else
                    {
                        existingConfig.SqlSource.RowEditPolicy = new SqlRowEditPolicyDto
                        {
                            Enabled = false,
                            PrimaryKeyColumns = existingConfig.SqlSource.RowEditPolicy?.PrimaryKeyColumns
                                ?? existingConfig.Columns.Where(c => c.IsPrimaryKey).Select(c => c.OriginalHeader).ToList()
                        };
                    }
                }
            }

            var updatedConfigJson = JsonSerializer.Serialize(existingConfig, JsonOptions);

            DateTime? newExpiresAt = report.ExpiresAt;
            if (request.ValidityDays.HasValue)
            {
                newExpiresAt = request.ValidityDays.Value > 0
                    ? DateTime.UtcNow.AddDays(request.ValidityDays.Value)
                    : null;
            }
            else if (request.ExpiresAt != null)
            {
                newExpiresAt = request.ExpiresAt;
            }

            string? roleToSet = report.RequiredRole;
            if (request.RequiredRole != null)
            {
                roleToSet = string.IsNullOrWhiteSpace(request.RequiredRole) || string.Equals(request.RequiredRole, "ALL", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : request.RequiredRole.Trim();
            }

            report.Update(
                request.Title,
                request.Description ?? report.Description,
                updatedConfigJson,
                roleToSet,
                newExpiresAt);

            if (!string.IsNullOrWhiteSpace(request.CustomSqlQuery) ||
                (request.ValidityDays.HasValue && request.ValidityDays.Value > 0))
            {
                report.MarkDataRefreshed();
            }

            if (request.DomainSource.HasValue && request.DomainSource.Value > 0)
            {
                var isValidCategory = await _db.ReportCategories.AnyAsync(c => c.Id == request.DomainSource.Value && c.IsActive, ct);
                if (!isValidCategory)
                {
                    return Result.Failure<ReportDefinitionDto>("دسته‌بندی انتخاب شده معتبر یا فعال نمی‌باشد.");
                }
                report.UpdateDomainSource((ReportDomainSource)request.DomainSource.Value);
            }

            await _reportingRepository.UpdateReportDefinitionAsync(report, ct);

            var dto = new ReportDefinitionDto
            {
                Id = report.Id,
                Code = report.Code,
                Title = report.Title,
                Description = report.Description,
                DomainSource = report.DomainSource,
                Category = report.Category,
                Type = report.Type,
                IsSystemReport = report.IsSystemReport,
                SourceKind = string.Equals(existingConfig.SourceType, "SqlServer", StringComparison.OrdinalIgnoreCase) ? "SqlServer" : "Excel",
                IsActive = report.IsActive,
                RequiredRole = report.RequiredRole,
                ExpiresAt = report.ExpiresAt,
                IsExpired = report.IsExpired,
                CreatedAt = report.CreatedAt,
                UpdatedAt = report.UpdatedAt,
                IsPinned = report.IsPinned,
                PinnedAt = report.PinnedAt,
                DisplayOrder = report.DisplayOrder
            };
            ExecutiveReportingService.PopulateDtoMetadata(report, dto);

            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tweaking custom report '{ReportCode}'", reportCode);
            return Result.Failure<ReportDefinitionDto>($"خطا در اعمال تغییرات بر گزارش: {ex.Message}");
        }
    }

    public async Task<Result<int>> AppendDatasetRowsAsync(
        string reportCode,
        Stream stream,
        string? sheetName = null,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<int>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null)
                return Result.Failure<int>("پیکربندی جدول داده این گزارش نامعتبر است.");

            if (string.Equals(config.SourceType, "SqlServer", StringComparison.OrdinalIgnoreCase) || config.SqlSource != null)
                return Result.Failure<int>("امکان افزودن فایل اکسل برای گزارش‌های متصل به SQL Server وجود ندارد.");

            if (string.IsNullOrWhiteSpace(config.DatasetTableName))
                return Result.Failure<int>("پیکربندی جدول داده این گزارش نامعتبر است.");

            Stream workStream = stream;
            MemoryStream? ms = null;
            if (!stream.CanSeek)
            {
                ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                ms.Position = 0;
                workStream = ms;
            }
            else
            {
                workStream.Position = 0;
            }

            var sheetNames = MiniExcel.GetSheetNames(workStream).ToList();
            var targetSheet = !string.IsNullOrWhiteSpace(sheetName) && sheetNames.Contains(sheetName)
                ? sheetName
                : config.UploadedSheetName ?? sheetNames.FirstOrDefault() ?? "Sheet1";

            workStream.Position = 0;
            int appendedCount = await StreamAndInsertRowsAsync(workStream, targetSheet, config.DatasetTableName, config.Columns, ct);

            // Update row count in configuration
            config.TotalRowCount += appendedCount;
            var updatedJson = JsonSerializer.Serialize(config, JsonOptions);
            report.Update(report.Title, report.Description, updatedJson, report.RequiredRole, report.ExpiresAt);
            report.MarkDataRefreshed();
            await _reportingRepository.UpdateReportDefinitionAsync(report, ct);

            ms?.Dispose();
            return Result.Success(appendedCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error appending rows to report '{ReportCode}'", reportCode);
            return Result.Failure<int>($"خطا در افزودن داده‌های جدید به گزارش: {ex.Message}");
        }
    }

    public async Task<Result<int>> ReplaceDatasetRowsAsync(
        string reportCode,
        Stream stream,
        string? sheetName = null,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<int>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null)
                return Result.Failure<int>("پیکربندی جدول داده این گزارش نامعتبر است.");

            if (string.Equals(config.SourceType, "SqlServer", StringComparison.OrdinalIgnoreCase) || config.SqlSource != null)
                return Result.Failure<int>("امکان افزودن فایل اکسل برای گزارش‌های متصل به SQL Server وجود ندارد.");

            if (string.IsNullOrWhiteSpace(config.DatasetTableName))
                return Result.Failure<int>("پیکربندی جدول داده این گزارش نامعتبر است.");

            // Clear existing rows
            var connection = (SqliteConnection)_db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = $"DELETE FROM [{config.DatasetTableName}];";
                await cmd.ExecuteNonQueryAsync(ct);
            }

            Stream workStream = stream;
            MemoryStream? ms = null;
            if (!stream.CanSeek)
            {
                ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                ms.Position = 0;
                workStream = ms;
            }
            else
            {
                workStream.Position = 0;
            }

            var sheetNames = MiniExcel.GetSheetNames(workStream).ToList();
            var targetSheet = !string.IsNullOrWhiteSpace(sheetName) && sheetNames.Contains(sheetName)
                ? sheetName
                : config.UploadedSheetName ?? sheetNames.FirstOrDefault() ?? "Sheet1";

            workStream.Position = 0;
            int newCount = await StreamAndInsertRowsAsync(workStream, targetSheet, config.DatasetTableName, config.Columns, ct);

            config.TotalRowCount = newCount;
            var updatedJson = JsonSerializer.Serialize(config, JsonOptions);
            report.Update(report.Title, report.Description, updatedJson, report.RequiredRole, report.ExpiresAt);
            report.MarkDataRefreshed();
            await _reportingRepository.UpdateReportDefinitionAsync(report, ct);

            ms?.Dispose();
            return Result.Success(newCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error replacing rows in report '{ReportCode}'", reportCode);
            return Result.Failure<int>($"خطا در جایگزینی داده‌های گزارش: {ex.Message}");
        }
    }

    public async Task<Result<bool>> DeleteCustomDatasetAsync(string reportCode, CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<bool>($"گزارش با کد '{reportCode}' یافت نشد.");

            if (report.IsSystemReport)
                return Result.Failure<bool>("امکان حذف گزارش‌های پایه سیستمی وجود ندارد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config != null && !string.IsNullOrWhiteSpace(config.DatasetTableName))
            {
                try
                {
                    var connection = (SqliteConnection)_db.Database.GetDbConnection();
                    if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

                    using var cmd = connection.CreateCommand();
                    cmd.CommandText = $"DROP TABLE IF EXISTS [{config.DatasetTableName}];";
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not drop physical table '{TableName}' for deleted report '{ReportCode}'", config.DatasetTableName, reportCode);
                }
            }

            await _reportingRepository.DeleteReportDefinitionAsync(report.Id, ct);
            return Result.Success(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting custom dataset '{ReportCode}'", reportCode);
            return Result.Failure<bool>($"خطا در حذف گزارش: {ex.Message}");
        }
    }

    public async Task<Result<(List<Dictionary<string, object?>> Rows, Dictionary<string, object?> Summary, int TotalCount)>> QueryCustomDatasetAsync(
        string reportCode,
        ReportFilterParametersDto parameters,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<(List<Dictionary<string, object?>>, Dictionary<string, object?>, int)>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null || string.IsNullOrWhiteSpace(config.DatasetTableName))
                return Result.Failure<(List<Dictionary<string, object?>>, Dictionary<string, object?>, int)>("پیکربندی این مجموعه داده نامعتبر است.");

            var connection = (SqliteConnection)_db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

            var validColumns = config.Columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            var (whereSql, sqlParams) = BuildCustomDatasetWhereClause(config, validColumns, parameters);

            // A. Count Query
            int totalCount = 0;
            using (var countCmd = connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT(1) FROM [{config.DatasetTableName}] WHERE {whereSql};";
                foreach (var p in sqlParams) countCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                var countRes = await countCmd.ExecuteScalarAsync(ct);
                totalCount = Convert.ToInt32(countRes);
            }

            // B. Aggregates Query
            var summaryAggregates = new Dictionary<string, object?>();
            var aggCols = config.Columns.Where(c => c.HasAggregateSum || c.Aggregate == "Sum" || c.Aggregate == "Average").ToList();
            if (aggCols.Count > 0)
            {
                try
                {
                    var aggSelects = aggCols.Select(c =>
                    {
                        var func = c.Aggregate == "Average" ? "AVG" : "TOTAL";
                        return $"{func}(CAST([{c.FieldName}] AS REAL)) AS [{c.FieldName}_agg]";
                    });

                    using var aggCmd = connection.CreateCommand();
                    aggCmd.CommandText = $"SELECT {string.Join(", ", aggSelects)} FROM [{config.DatasetTableName}] WHERE {whereSql};";
                    foreach (var p in sqlParams) aggCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));

                    using var aggReader = await aggCmd.ExecuteReaderAsync(ct);
                    if (await aggReader.ReadAsync(ct))
                    {
                        for (int i = 0; i < aggCols.Count; i++)
                        {
                            var col = aggCols[i];
                            var val = aggReader.IsDBNull(i) ? 0 : aggReader.GetValue(i);
                            summaryAggregates[col.FieldName] = val;
                        }
                    }
                }
                catch (Exception aggEx)
                {
                    _logger.LogWarning(aggEx, "Could not compute aggregates for custom report '{ReportCode}'", reportCode);
                }
            }

            // C. Paged Data Query
            var page = Math.Max(1, parameters.PageNumber);
            var pageSize = Math.Max(1, Math.Min(parameters.PageSize, 100000));
            var offset = (page - 1) * pageSize;

            // Safe Order By
            string sortSql = "_row_id ASC";
            if (!string.IsNullOrWhiteSpace(parameters.SortBy) && validColumns.ContainsKey(parameters.SortBy))
            {
                var dir = parameters.SortDescending ? "DESC" : "ASC";
                sortSql = $"[{parameters.SortBy}] {dir}";
            }
            else if (!string.IsNullOrWhiteSpace(config.DefaultSortField) && validColumns.ContainsKey(config.DefaultSortField))
            {
                var dir = config.DefaultSortDescending ? "DESC" : "ASC";
                sortSql = $"[{config.DefaultSortField}] {dir}";
            }

            var selectCols = string.Join(", ", config.Columns.Select(c => $"[{c.FieldName}]"));
            var dataSql = $@"
                SELECT _row_id, {selectCols} 
                FROM [{config.DatasetTableName}] 
                WHERE {whereSql} 
                ORDER BY {sortSql} 
                LIMIT @PageSize OFFSET @Offset;";

            var rows = new List<Dictionary<string, object?>>();
            using (var dataCmd = connection.CreateCommand())
            {
                dataCmd.CommandText = dataSql;
                foreach (var p in sqlParams) dataCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                dataCmd.Parameters.Add(new SqliteParameter("@PageSize", pageSize));
                dataCmd.Parameters.Add(new SqliteParameter("@Offset", offset));

                using var reader = await dataCmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    row["_row_id"] = reader.GetInt64(0);

                    for (int i = 0; i < config.Columns.Count; i++)
                    {
                        var col = config.Columns[i];
                        var readerIdx = i + 1; // offset by _row_id
                        if (reader.IsDBNull(readerIdx))
                        {
                            row[col.FieldName] = null;
                        }
                        else
                        {
                            var rawVal = reader.GetValue(readerIdx);
                            row[col.FieldName] = CustomDatasetFieldHelper.FormatTypedValue(rawVal, col.DataType);
                        }
                    }

                    rows.Add(row);
                }
            }

            return Result.Success((rows, summaryAggregates, totalCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying custom dataset for report '{ReportCode}'", reportCode);
            return Result.Failure<(List<Dictionary<string, object?>>, Dictionary<string, object?>, int)>($"خطا در اجرای کوئری گزارش اختصاصی: {ex.Message}");
        }
    }

    public async Task<Result<CustomDatasetConfigJsonDto>> GetCustomDatasetConfigAsync(string reportCode, CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<CustomDatasetConfigJsonDto>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null)
                return Result.Failure<CustomDatasetConfigJsonDto>("پیکربندی این گزارش خالی است.");

            config.Title = report.Title;
            config.Description = report.Description;
            config.DomainSource = (int)report.DomainSource;
            config.RequiredRole = report.RequiredRole;
            config.SourceType = ExecutiveReportingService.DetermineSourceKind(report);

            return Result.Success(config);
        }
        catch (Exception ex)
        {
            return Result.Failure<CustomDatasetConfigJsonDto>($"خطا در دریافت اطلاعات پیکربندی: {ex.Message}");
        }
    }

    public async Task<Result<PivotGroupedDataPayloadDto>> QueryCustomDatasetPivotAsync(
        string reportCode,
        PivotQueryRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<PivotGroupedDataPayloadDto>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null || string.IsNullOrWhiteSpace(config.DatasetTableName))
                return Result.Failure<PivotGroupedDataPayloadDto>("پیکربندی این مجموعه داده نامعتبر است.");

            var connection = (SqliteConnection)_db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

            var validColumns = config.Columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);
            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var (baseWhereSql, sqlParams) = BuildCustomDatasetWhereClause(config, validColumns, filterParams);

            var whereClauses = new List<string> { baseWhereSql };
            if (request.PivotFilters != null && request.PivotFilters.Count > 0)
            {
                AppendSqlitePivotFilters(request.PivotFilters, validColumns, whereClauses, sqlParams);
            }
            var effectiveWhereSql = string.Join(" AND ", whereClauses);

            // 1. Total matching rows
            long totalSourceRows;
            using (var countCmd = connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT(1) FROM [{config.DatasetTableName}] WHERE {effectiveWhereSql};";
                foreach (var p in sqlParams) countCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                totalSourceRows = Convert.ToInt64(await countCmd.ExecuteScalarAsync(ct));
            }

            if (totalSourceRows == 0)
                return Result.Success(new PivotGroupedDataPayloadDto { TotalSourceRowCount = 0 });

            // 2. Dimension Expressions
            var rowDims = request.RowFields ?? new List<PivotDimensionSpecDto>();
            var colDims = request.ColumnFields ?? new List<PivotDimensionSpecDto>();
            var valSpecs = request.ValueFields ?? new List<PivotValueSpecDto>();

            var rowExprs = new List<(string ExprSql, CustomDatasetColumnDto Col, string? Granularity)>();
            foreach (var rd in rowDims)
            {
                if (!validColumns.TryGetValue(rd.FieldName, out var col))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون سطر «{rd.FieldName}» در گزارش معتبر نیست.");
                rowExprs.Add((BuildSqlitePivotDimensionExpr(col, rd.DateGranularity), col, rd.DateGranularity));
            }

            var colExprs = new List<(string ExprSql, CustomDatasetColumnDto Col, string? Granularity)>();
            foreach (var cd in colDims)
            {
                if (!validColumns.TryGetValue(cd.FieldName, out var col))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون ماتریس «{cd.FieldName}» در گزارش معتبر نیست.");
                colExprs.Add((BuildSqlitePivotDimensionExpr(col, cd.DateGranularity), col, cd.DateGranularity));
            }

            // 3. Measure Select Expressions
            var metricSelects = new List<string>();
            var hasCountDistinct = false;

            for (int i = 0; i < valSpecs.Count; i++)
            {
                var vs = valSpecs[i];
                var mKey = PivotMatrixBuilder.GetMeasureKey(i);
                var agg = vs.Aggregation.ToLowerInvariant();

                if (vs.FieldName.Equals(PivotMatrixBuilder.RowCountFieldName, StringComparison.OrdinalIgnoreCase))
                {
                    metricSelects.Add($"COUNT(1) AS [{mKey}]");
                    continue;
                }

                if (!validColumns.TryGetValue(vs.FieldName, out var mCol))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون مقدار «{vs.FieldName}» در گزارش معتبر نیست.");

                var cleanTextExpr = $"NULLIF(NULLIF(TRIM(CAST([{mCol.FieldName}] AS TEXT)), ''), '-')";
                var numExpr = $"CASE WHEN [{mCol.FieldName}] IS NOT NULL AND TRIM(CAST([{mCol.FieldName}] AS TEXT)) <> '' AND TRIM(CAST([{mCol.FieldName}] AS TEXT)) <> '-' THEN CAST([{mCol.FieldName}] AS REAL) END";

                switch (agg)
                {
                    case "count":
                        metricSelects.Add($"COUNT({cleanTextExpr}) AS [{mKey}]");
                        break;
                    case "countdistinct":
                        hasCountDistinct = true;
                        metricSelects.Add($"COUNT(DISTINCT {cleanTextExpr}) AS [{mKey}]");
                        break;
                    case "sum":
                        metricSelects.Add($"TOTAL({numExpr}) AS [{mKey}]");
                        break;
                    case "average":
                        metricSelects.Add($"TOTAL({numExpr}) AS [{mKey}_sum]");
                        metricSelects.Add($"COUNT({numExpr}) AS [{mKey}_cnt]");
                        break;
                    case "min":
                        metricSelects.Add($"MIN({numExpr}) AS [{mKey}]");
                        break;
                    case "max":
                        metricSelects.Add($"MAX({numExpr}) AS [{mKey}]");
                        break;
                    default:
                        metricSelects.Add($"COUNT(1) AS [{mKey}]");
                        break;
                }
            }

            // 4. Execute Detail Grouped Query
            var allDimSelects = rowExprs.Select((r, idx) => $"{r.ExprSql} AS [r_{idx}]")
                .Concat(colExprs.Select((c, idx) => $"{c.ExprSql} AS [c_{idx}]"))
                .ToList();
            var groupByExprs = rowExprs.Select(r => r.ExprSql).Concat(colExprs.Select(c => c.ExprSql)).ToList();

            var detailSql = $@"
                SELECT {string.Join(", ", allDimSelects)}, COUNT(1) AS [_rec_cnt], {string.Join(", ", metricSelects)}
                FROM [{config.DatasetTableName}]
                WHERE {effectiveWhereSql}
                GROUP BY {string.Join(", ", groupByExprs)}
                LIMIT 25000;";

            var payload = new PivotGroupedDataPayloadDto { TotalSourceRowCount = totalSourceRows };

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = detailSql;
                foreach (var p in sqlParams) cmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));

                using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    int offset = 0;
                    var rKeys = new List<string>(rowExprs.Count);
                    for (int i = 0; i < rowExprs.Count; i++)
                    {
                        var raw = reader.IsDBNull(offset) ? null : reader.GetValue(offset);
                        rKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, rowExprs[i].Col.DataType, rowExprs[i].Granularity));
                        offset++;
                    }

                    var cKeys = new List<string>(colExprs.Count);
                    for (int i = 0; i < colExprs.Count; i++)
                    {
                        var raw = reader.IsDBNull(offset) ? null : reader.GetValue(offset);
                        cKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, colExprs[i].Col.DataType, colExprs[i].Granularity));
                        offset++;
                    }

                    var recCnt = reader.IsDBNull(offset) ? 0L : Convert.ToInt64(reader.GetValue(offset));
                    offset++;

                    var metrics = ReadSqlitePivotMetrics(reader, valSpecs, ref offset);
                    payload.DetailRows.Add(new PivotGroupedRowInputDto
                    {
                        RowKeys = rKeys,
                        ColumnKeys = cKeys,
                        RecordCount = recCnt,
                        Values = metrics
                    });
                }
            }

            // 5. Exact Rollups when CountDistinct is present
            if (hasCountDistinct)
            {
                using (var gCmd = connection.CreateCommand())
                {
                    gCmd.CommandText = $"SELECT COUNT(1) AS [_rec_cnt], {string.Join(", ", metricSelects)} FROM [{config.DatasetTableName}] WHERE {effectiveWhereSql};";
                    foreach (var p in sqlParams) gCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                    using var reader = await gCmd.ExecuteReaderAsync(ct);
                    if (await reader.ReadAsync(ct))
                    {
                        int offset = 1;
                        var mDict = ReadSqlitePivotMetrics(reader, valSpecs, ref offset);
                        foreach (var (k, v) in mDict)
                            payload.GrandTotalRollups[k] = v.Value;
                    }
                }

                if (colExprs.Count > 0 && rowExprs.Count > 0)
                {
                    var colSelects = colExprs.Select((c, idx) => $"{c.ExprSql} AS [c_{idx}]");
                    var colGroups = colExprs.Select(c => c.ExprSql);
                    using var cCmd = connection.CreateCommand();
                    cCmd.CommandText = $"SELECT {string.Join(", ", colSelects)}, COUNT(1) AS [_rec_cnt], {string.Join(", ", metricSelects)} FROM [{config.DatasetTableName}] WHERE {effectiveWhereSql} GROUP BY {string.Join(", ", colGroups)};";
                    foreach (var p in sqlParams) cCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                    using var reader = await cCmd.ExecuteReaderAsync(ct);
                    while (await reader.ReadAsync(ct))
                    {
                        int offset = 0;
                        var cKeys = new List<string>(colExprs.Count);
                        for (int i = 0; i < colExprs.Count; i++)
                        {
                            var raw = reader.IsDBNull(offset) ? null : reader.GetValue(offset);
                            cKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, colExprs[i].Col.DataType, colExprs[i].Granularity));
                            offset++;
                        }
                        offset++;
                        var mDict = ReadSqlitePivotMetrics(reader, valSpecs, ref offset);
                        payload.ColumnTotalRollups[string.Join(PivotMatrixBuilder.KeySeparator, cKeys)] =
                            mDict.ToDictionary(x => x.Key, x => x.Value.Value);
                    }
                }

                for (int lvl = 0; lvl < rowExprs.Count; lvl++)
                {
                    if (lvl == rowExprs.Count - 1 && colExprs.Count == 0)
                        continue;

                    var prefixExprs = rowExprs.Take(lvl + 1).ToList();
                    var pSelects = prefixExprs.Select((r, idx) => $"{r.ExprSql} AS [r_{idx}]");
                    var pGroups = prefixExprs.Select(r => r.ExprSql);

                    using var rCmd = connection.CreateCommand();
                    rCmd.CommandText = $"SELECT {string.Join(", ", pSelects)}, COUNT(1) AS [_rec_cnt], {string.Join(", ", metricSelects)} FROM [{config.DatasetTableName}] WHERE {effectiveWhereSql} GROUP BY {string.Join(", ", pGroups)};";
                    foreach (var p in sqlParams) rCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                    using var reader = await rCmd.ExecuteReaderAsync(ct);
                    while (await reader.ReadAsync(ct))
                    {
                        int offset = 0;
                        var pKeys = new List<string>(prefixExprs.Count);
                        for (int i = 0; i < prefixExprs.Count; i++)
                        {
                            var raw = reader.IsDBNull(offset) ? null : reader.GetValue(offset);
                            pKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, prefixExprs[i].Col.DataType, prefixExprs[i].Granularity));
                            offset++;
                        }
                        offset++;
                        var mDict = ReadSqlitePivotMetrics(reader, valSpecs, ref offset);
                        payload.RowSubtotalRollups[string.Join(PivotMatrixBuilder.KeySeparator, pKeys)] =
                            mDict.ToDictionary(x => x.Key, x => x.Value.Value);
                    }
                }
            }

            return Result.Success(payload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying pivot data for custom dataset '{ReportCode}'", reportCode);
            return Result.Failure<PivotGroupedDataPayloadDto>($"خطا در پردازش جدول محوری گزارش: {ex.Message}");
        }
    }

    public async Task<Result<List<string>>> GetCustomDatasetFieldDistinctValuesAsync(
        string reportCode,
        PivotFieldValuesRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<List<string>>($"گزارش با کد '{reportCode}' یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config == null || string.IsNullOrWhiteSpace(config.DatasetTableName))
                return Result.Failure<List<string>>("پیکربندی این مجموعه داده نامعتبر است.");

            var validColumns = config.Columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);
            if (!validColumns.TryGetValue(request.FieldName, out var col))
                return Result.Failure<List<string>>($"ستون «{request.FieldName}» در گزارش یافت نشد.");

            var connection = (SqliteConnection)_db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var (baseWhereSql, sqlParams) = BuildCustomDatasetWhereClause(config, validColumns, filterParams);
            var castExpr = $"TRIM(CAST([{col.FieldName}] AS TEXT))";
            var emptyCond = $"([{col.FieldName}] IS NULL OR {castExpr} = '' OR {castExpr} = '-')";
            var nonEmptyCond = $"([{col.FieldName}] IS NOT NULL AND {castExpr} <> '' AND {castExpr} <> '-')";
            var whereClauses = new List<string> { baseWhereSql, nonEmptyCond };
            var extraParams = new List<SqliteParameter>();

            var searchTrimmed = request.SearchTerm?.Trim() ?? string.Empty;
            var hasSearch = !string.IsNullOrEmpty(searchTrimmed);
            if (hasSearch)
            {
                var variants = SqlServerReportService.BuildSearchTermVariants(searchTrimmed);
                var likeClauses = new List<string>(variants.Count);
                for (var vi = 0; vi < variants.Count; vi++)
                {
                    var pName = $"@FieldSearchTerm_{vi}";
                    likeClauses.Add($"CAST([{col.FieldName}] AS TEXT) LIKE {pName}");
                    extraParams.Add(new SqliteParameter(pName, $"%{variants[vi]}%"));
                }
                whereClauses.Add($"({string.Join(" OR ", likeClauses)})");
            }

            var limit = Math.Clamp(request.Limit, 1, 500);
            var values = new List<string>();

            var emptyLabelMatchesSearch = !hasSearch || PivotMatrixBuilder.EmptyLabel.Contains(searchTrimmed, StringComparison.OrdinalIgnoreCase);
            if (emptyLabelMatchesSearch)
            {
                using var emptyCmd = connection.CreateCommand();
                emptyCmd.CommandText = $@"
                    SELECT EXISTS (
                        SELECT 1 FROM [{config.DatasetTableName}]
                        WHERE {baseWhereSql} AND {emptyCond}
                    );";
                foreach (var p in sqlParams) emptyCmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
                var hasEmptyObj = await emptyCmd.ExecuteScalarAsync(ct);
                if (hasEmptyObj != null && Convert.ToInt32(hasEmptyObj) == 1)
                {
                    values.Add(PivotMatrixBuilder.EmptyLabel);
                }
            }

            var remainingLimit = Math.Max(1, limit - values.Count);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT DISTINCT {castExpr} AS Val
                FROM [{config.DatasetTableName}]
                WHERE {string.Join(" AND ", whereClauses)}
                ORDER BY Val ASC
                LIMIT @Limit;";
            foreach (var p in sqlParams) cmd.Parameters.Add(new SqliteParameter(p.ParameterName, p.Value));
            foreach (var p in extraParams) cmd.Parameters.Add(p);
            cmd.Parameters.Add(new SqliteParameter("@Limit", remainingLimit));

            using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(0))
                {
                    var v = reader.GetValue(0)?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(v))
                        values.Add(v);
                }
            }

            return Result.Success(values);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching distinct values for custom dataset '{ReportCode}', field '{Field}'", reportCode, request.FieldName);
            return Result.Failure<List<string>>($"خطا در دریافت مقادیر یکتا: {ex.Message}");
        }
    }

    #region Private Helper Methods

    private static (string WhereSql, List<SqliteParameter> Parameters) BuildCustomDatasetWhereClause(
        CustomDatasetConfigJsonDto config,
        Dictionary<string, CustomDatasetColumnDto> validColumns,
        ReportFilterParametersDto parameters)
    {
        var whereClauses = new List<string> { "1=1" };
        var sqlParams = new List<SqliteParameter>();

        // 1. SearchTerm across ALL non-synthetic columns with Persian/Arabic normalization
        if (!string.IsNullOrWhiteSpace(parameters.SearchTerm))
        {
            var normalized = SqlServerReportService.NormalizeSearchTerm(parameters.SearchTerm);
            var term = $"%{normalized}%";
            var searchCols = config.Columns
                .Where(c => !c.FieldName.StartsWith("_", StringComparison.Ordinal))
                .Select(c =>
                    $"REPLACE(REPLACE(REPLACE(CAST([{c.FieldName}] AS TEXT), 'ي', 'ی'), 'ك', 'ک'), '\u200c', ' ') LIKE @SearchTerm")
                .ToList();

            if (searchCols.Count > 0)
            {
                whereClauses.Add($"({string.Join(" OR ", searchCols)})");
                sqlParams.Add(new SqliteParameter("@SearchTerm", term));
            }
        }

        // 2. Fiscal Year filter (if column exists)
        if (parameters.FiscalYear.HasValue)
        {
            var yearCol = config.Columns.FirstOrDefault(c => c.DataType == "year" || c.OriginalHeader.Contains("سال"));
            if (yearCol != null)
            {
                whereClauses.Add($"[{yearCol.FieldName}] = @FiscalYear");
                sqlParams.Add(new SqliteParameter("@FiscalYear", parameters.FiscalYear.Value));
            }
        }

        // 3. Department / Office Name filter (if column exists)
        if (!string.IsNullOrWhiteSpace(parameters.Department))
        {
            var deptCol = config.Columns.FirstOrDefault(c =>
                (c.OriginalHeader.Contains("نام اداره") || c.PersianLabel.Contains("نام اداره") ||
                 c.OriginalHeader.Contains("اداره امور") || c.PersianLabel.Contains("اداره امور") ||
                 c.OriginalHeader.Contains("نام واحد") || c.PersianLabel.Contains("نام واحد")) &&
                !c.OriginalHeader.Contains("اداره کل") && !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول") && !c.OriginalHeader.Contains("اعتراض"))
                ?? config.Columns.FirstOrDefault(c =>
                    (c.OriginalHeader.Contains("اداره") || c.PersianLabel.Contains("اداره")) &&
                    !c.OriginalHeader.Contains("اداره کل") && !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول") && !c.OriginalHeader.Contains("اعتراض"))
                ?? config.Columns.FirstOrDefault(c => c.FieldName.Contains("office") || c.FieldName.Contains("dept"));

            if (deptCol != null)
            {
                var rawDept = parameters.Department.Trim();
                var normalizedEn = CustomDatasetFieldHelper.ToEnglishDigits(rawDept);
                var normalizedFa = CustomDatasetFieldHelper.ToPersianDigits(rawDept);

                var match = Regex.Match(normalizedEn, @"\d{3,5}");
                if (match.Success)
                {
                    var code = match.Value;
                    whereClauses.Add($"([{deptCol.FieldName}] LIKE @DeptCode OR [{deptCol.FieldName}] LIKE @DeptNameEn OR [{deptCol.FieldName}] LIKE @DeptNameFa)");
                    sqlParams.Add(new SqliteParameter("@DeptCode", $"%{code}%"));
                    sqlParams.Add(new SqliteParameter("@DeptNameEn", $"%{normalizedEn}%"));
                    sqlParams.Add(new SqliteParameter("@DeptNameFa", $"%{normalizedFa}%"));
                }
                else
                {
                    whereClauses.Add($"([{deptCol.FieldName}] LIKE @DeptNameEn OR [{deptCol.FieldName}] LIKE @DeptNameFa)");
                    sqlParams.Add(new SqliteParameter("@DeptNameEn", $"%{normalizedEn}%"));
                    sqlParams.Add(new SqliteParameter("@DeptNameFa", $"%{normalizedFa}%"));
                }
            }
        }

        // 4. Status filter (if column exists)
        if (!string.IsNullOrWhiteSpace(parameters.CaseStatus))
        {
            var statusCol = config.Columns.FirstOrDefault(c => c.OriginalHeader.Contains("وضعیت") || c.DataType == "badge");
            if (statusCol != null)
            {
                whereClauses.Add($"[{statusCol.FieldName}] = @StatusVal");
                sqlParams.Add(new SqliteParameter("@StatusVal", parameters.CaseStatus.Trim()));
            }
        }

        // 5. Tax Source filter (if column exists)
        if (!string.IsNullOrWhiteSpace(parameters.TaxSourceCode))
        {
            var sourceCol = config.Columns.FirstOrDefault(c => c.OriginalHeader.Contains("منبع") || c.FieldName.Contains("source"));
            if (sourceCol != null)
            {
                whereClauses.Add($"[{sourceCol.FieldName}] LIKE @SourceVal");
                sqlParams.Add(new SqliteParameter("@SourceVal", $"%{parameters.TaxSourceCode.Trim()}%"));
            }
        }

        // 6. Auditor Name filter (if column exists or mapped)
        if (!string.IsNullOrWhiteSpace(parameters.AuditorName))
        {
            var mapper = SemanticAuditFieldMapper.FromColumns(config.Columns);
            var auditorCol = mapper.AuditorNameField ??
                config.Columns.FirstOrDefault(c => (c.OriginalHeader.Contains("حسابرس") || c.PersianLabel.Contains("حسابرس") || c.OriginalHeader.Contains("مجری قرار") || c.PersianLabel.Contains("مجری قرار") || c.OriginalHeader.Contains("سرپرست مجری")) && !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول"))?.FieldName;

            if (auditorCol != null)
            {
                whereClauses.Add($"[{auditorCol}] LIKE @AuditorVal");
                sqlParams.Add(new SqliteParameter("@AuditorVal", $"%{parameters.AuditorName.Trim()}%"));
            }
        }

        // 7. Shamsi Date Range (when ShamsiDateFrom / ShamsiDateTo are entered)
        if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateFrom) || !string.IsNullOrWhiteSpace(parameters.ShamsiDateTo))
        {
            var dateCol = config.Columns.FirstOrDefault(c => c.IsVisible && c.DataType == "date")
                ?? config.Columns.FirstOrDefault(c => c.DataType == "date")
                ?? config.Columns.FirstOrDefault(c => c.OriginalHeader.Contains("تاریخ"));

            if (dateCol != null)
            {
                var dateNormExpr = $"SUBSTR(REPLACE(TRIM(CAST([{dateCol.FieldName}] AS TEXT)), '-', '/'), 1, 10)";
                if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateFrom))
                {
                    whereClauses.Add($"{dateNormExpr} >= @DateFromStr");
                    sqlParams.Add(new SqliteParameter("@DateFromStr", CustomDatasetFieldHelper.ToEnglishDigits(parameters.ShamsiDateFrom).Replace('-', '/')));
                }
                if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateTo))
                {
                    whereClauses.Add($"{dateNormExpr} <= @DateToStr");
                    sqlParams.Add(new SqliteParameter("@DateToStr", CustomDatasetFieldHelper.ToEnglishDigits(parameters.ShamsiDateTo).Replace('-', '/')));
                }
            }
        }

        // 8. Dynamic Column Quick Filters & Drill-Through Exact/Empty/Date-Prefix Matches
        if (parameters.ColumnFilters != null && parameters.ColumnFilters.Count > 0)
        {
            int cfIdx = 0;
            foreach (var (fieldKey, rawVal) in parameters.ColumnFilters)
            {
                if (string.IsNullOrWhiteSpace(fieldKey) || string.IsNullOrWhiteSpace(rawVal)) continue;
                if (!validColumns.TryGetValue(fieldKey, out var col)) continue;

                var trimmed = rawVal.Trim();
                if (string.Equals(trimmed, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase))
                {
                    whereClauses.Add($"([{col.FieldName}] IS NULL OR TRIM(CAST([{col.FieldName}] AS TEXT)) = '' OR TRIM(CAST([{col.FieldName}] AS TEXT)) = '-')");
                }
                else if (col.DataType == "date" && Regex.IsMatch(CustomDatasetFieldHelper.ToEnglishDigits(trimmed), @"^\d{4}(/\d{2})?$"))
                {
                    var normVal = CustomDatasetFieldHelper.ToEnglishDigits(trimmed).Replace('-', '/');
                    var len = normVal.Length;
                    var pName = $"@cf_{cfIdx++}";
                    whereClauses.Add($"SUBSTR(REPLACE(TRIM(CAST([{col.FieldName}] AS TEXT)), '-', '/'), 1, {len}) = {pName}");
                    sqlParams.Add(new SqliteParameter(pName, normVal));
                }
                else
                {
                    var pName = $"@cf_{cfIdx++}";
                    whereClauses.Add($"TRIM(CAST([{col.FieldName}] AS TEXT)) = {pName}");
                    sqlParams.Add(new SqliteParameter(pName, trimmed));
                }
            }
        }

        // 9. Multi-Value Pivot Filters
        if (parameters.PivotFilters != null && parameters.PivotFilters.Count > 0)
        {
            AppendSqlitePivotFilters(parameters.PivotFilters, validColumns, whereClauses, sqlParams);
        }

        return (string.Join(" AND ", whereClauses), sqlParams);
    }

    private static void AppendSqlitePivotFilters(
        List<PivotFilterConditionDto> pivotFilters,
        Dictionary<string, CustomDatasetColumnDto> validColumns,
        List<string> whereClauses,
        List<SqliteParameter> sqlParams)
    {
        int pfIdx = 0;
        foreach (var pf in pivotFilters)
        {
            if (string.IsNullOrWhiteSpace(pf.FieldName) || !validColumns.TryGetValue(pf.FieldName, out var col))
                continue;

            var selected = (pf.SelectedValues ?? new List<string>())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var wantsEmpty = selected.Any(s => string.Equals(s, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase));
            var nonEmptySelected = selected
                .Where(s => !string.Equals(s, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (selected.Count == 0 && pf.IncludeNullOrEmpty)
                continue;

            var nullCond = $"([{col.FieldName}] IS NULL OR TRIM(CAST([{col.FieldName}] AS TEXT)) = '' OR TRIM(CAST([{col.FieldName}] AS TEXT)) = '-')";
            var notNullCond = $"([{col.FieldName}] IS NOT NULL AND TRIM(CAST([{col.FieldName}] AS TEXT)) <> '' AND TRIM(CAST([{col.FieldName}] AS TEXT)) <> '-')";

            if (nonEmptySelected.Count == 0)
            {
                whereClauses.Add(wantsEmpty ? nullCond : notNullCond);
                continue;
            }

            var gran = pf.DateGranularity?.Trim().ToLowerInvariant();
            string lhsExpr;
            List<string> normalizedValues;

            if (col.DataType == "date" && gran is "year" or "yearmonth")
            {
                var len = gran == "year" ? 4 : 7;
                lhsExpr = $"SUBSTR(REPLACE(TRIM(CAST([{col.FieldName}] AS TEXT)), '-', '/'), 1, {len})";
                normalizedValues = nonEmptySelected
                    .Select(v => CustomDatasetFieldHelper.ToEnglishDigits(v).Replace('-', '/'))
                    .ToList();
            }
            else
            {
                lhsExpr = $"TRIM(CAST([{col.FieldName}] AS TEXT))";
                normalizedValues = nonEmptySelected;
            }

            var pNames = new List<string>(normalizedValues.Count);
            foreach (var v in normalizedValues)
            {
                var pName = $"@pf_sl_{pfIdx++}";
                pNames.Add(pName);
                sqlParams.Add(new SqliteParameter(pName, v));
            }

            var matchCond = $"{lhsExpr} IN ({string.Join(", ", pNames)})";
            if (wantsEmpty)
                whereClauses.Add($"({matchCond} OR {nullCond})");
            else
                whereClauses.Add(matchCond);
        }
    }

    private static string BuildSqlitePivotDimensionExpr(CustomDatasetColumnDto col, string? dateGranularity)
    {
        var gran = dateGranularity?.Trim().ToLowerInvariant();
        if (gran == "year")
        {
            return $"COALESCE(NULLIF(SUBSTR(REPLACE(TRIM(CAST([{col.FieldName}] AS TEXT)), '-', '/'), 1, 4), ''), '{PivotMatrixBuilder.EmptyLabel}')";
        }
        if (gran == "yearmonth")
        {
            return $"COALESCE(NULLIF(SUBSTR(REPLACE(TRIM(CAST([{col.FieldName}] AS TEXT)), '-', '/'), 1, 7), ''), '{PivotMatrixBuilder.EmptyLabel}')";
        }
        return $"COALESCE(NULLIF(NULLIF(TRIM(CAST([{col.FieldName}] AS TEXT)), ''), '-'), '{PivotMatrixBuilder.EmptyLabel}')";
    }

    private static Dictionary<string, PivotMetricAggregateDto> ReadSqlitePivotMetrics(
        DbDataReader reader,
        List<PivotValueSpecDto> valSpecs,
        ref int offset)
    {
        var dict = new Dictionary<string, PivotMetricAggregateDto>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < valSpecs.Count; i++)
        {
            var mKey = PivotMatrixBuilder.GetMeasureKey(i);
            var agg = valSpecs[i].Aggregation.ToLowerInvariant();
            if (agg == "average")
            {
                var sum = reader.IsDBNull(offset) ? 0m : Convert.ToDecimal(reader.GetValue(offset));
                offset++;
                var cnt = reader.IsDBNull(offset) ? 0L : Convert.ToInt64(reader.GetValue(offset));
                offset++;
                dict[mKey] = new PivotMetricAggregateDto
                {
                    SumForAvg = sum,
                    CountForAvg = cnt,
                    Value = cnt > 0 ? Math.Round(sum / cnt, 2) : null
                };
            }
            else
            {
                decimal? val = reader.IsDBNull(offset) ? null : Convert.ToDecimal(reader.GetValue(offset));
                offset++;
                dict[mKey] = new PivotMetricAggregateDto { Value = val };
            }
        }
        return dict;
    }

    private async Task CreatePhysicalTableAsync(string tableName, List<CustomDatasetColumnDto> columns, CancellationToken ct)
    {
        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

        var colDefs = new List<string> { "_row_id INTEGER PRIMARY KEY AUTOINCREMENT" };
        foreach (var col in columns)
        {
            var sqliteType = col.DataType switch
            {
                "currency" => "NUMERIC",
                "number" => "NUMERIC",
                "year" => "INTEGER",
                _ => "TEXT"
            };

            colDefs.Add($"[{col.FieldName}] {sqliteType}");
        }

        var sql = $"CREATE TABLE IF NOT EXISTS [{tableName}] ({string.Join(", ", colDefs)});";
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private async Task<int> StreamAndInsertRowsAsync(
        Stream stream,
        string sheetName,
        string tableName,
        List<CustomDatasetColumnDto> columns,
        CancellationToken ct)
    {
        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

        // Pre-build parameterized INSERT command
        var colNames = string.Join(", ", columns.Select(c => $"[{c.FieldName}]"));
        var paramPlaceholders = string.Join(", ", columns.Select((_, idx) => $"@p{idx}"));
        var insertSql = $"INSERT INTO [{tableName}] ({colNames}) VALUES ({paramPlaceholders});";

        int totalInserted = 0;
        using var transaction = connection.BeginTransaction();
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;

            var cmdParams = new List<SqliteParameter>();
            for (int i = 0; i < columns.Count; i++)
            {
                var p = new SqliteParameter($"@p{i}", DBNull.Value);
                cmd.Parameters.Add(p);
                cmdParams.Add(p);
            }

            var queryEnumerable = stream.Query(sheetName: sheetName, useHeaderRow: true);
            foreach (var rowObj in queryEnumerable)
            {
                var dict = (IDictionary<string, object>)rowObj;

                for (int i = 0; i < columns.Count; i++)
                {
                    var col = columns[i];
                    object? cellVal = null;
                    if (dict.TryGetValue(col.OriginalHeader, out var val))
                    {
                        cellVal = val;
                    }

                    cmdParams[i].Value = NormalizeInsertValue(cellVal, col.DataType);
                }

                await cmd.ExecuteNonQueryAsync(ct);
                totalInserted++;
            }

            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return totalInserted;
    }

    private async Task CreateIndexesAsync(
        string tableName,
        List<string>? quickFilters,
        List<CustomDatasetColumnDto> columns,
        CancellationToken ct)
    {
        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await connection.OpenAsync(ct);

        var indexFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (quickFilters != null)
        {
            foreach (var f in quickFilters) indexFields.Add(f);
        }

        // Also index year and status columns automatically
        foreach (var c in columns.Where(c => c.DataType is "year" or "badge"))
        {
            indexFields.Add(c.FieldName);
        }

        foreach (var field in indexFields.Take(6))
        {
            var col = columns.FirstOrDefault(c => c.FieldName.Equals(field, StringComparison.OrdinalIgnoreCase));
            if (col != null)
            {
                var idxName = $"idx_{tableName}_{col.FieldName}";
                var sql = $"CREATE INDEX IF NOT EXISTS [{idxName}] ON [{tableName}] ([{col.FieldName}]);";
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                await cmd.ExecuteNonQueryAsync(ct);
            }
        }
    }

    private static object NormalizeInsertValue(object? rawVal, string dataType)
    {
        if (rawVal == null || rawVal == DBNull.Value) return DBNull.Value;
        var str = rawVal.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(str)) return DBNull.Value;

        switch (dataType.ToLowerInvariant())
        {
            case "currency":
            case "number":
                var cleanNumber = Regex.Replace(str, @"[,،٬\s]", "");
                if (decimal.TryParse(cleanNumber, out var decVal)) return decVal;
                return DBNull.Value;

            case "year":
                var cleanYear = Regex.Replace(str, @"[,،٬\s]", "");
                if (int.TryParse(cleanYear, out var yrVal)) return yrVal;
                return DBNull.Value;

            default:
                return str;
        }
    }

    #endregion
}
