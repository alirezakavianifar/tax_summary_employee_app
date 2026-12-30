using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Application.DTOs.TaxDebt;
using TaxSummary.Application.Services.Reporting;
using TaxSummary.Application.Services.TaxDebt;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Entities.Reporting;
using TaxSummary.Domain.Enums;
using TaxSummary.Domain.Interfaces;
using TaxSummary.Infrastructure.Data;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Service for managing external SQL Server connections, inspecting read-only tables/views/queries,
/// syncing schemas, computing live KPI/group summaries, and executing live paginated/filtered/sorted queries.
/// </summary>
public class SqlServerReportService : ISqlServerReportService
{
    private readonly TaxSummaryDbContext _db;
    private readonly IReportingRepository _reportingRepository;
    private readonly SqlConnectionCredentialProtector _protector;
    private readonly ILogger<SqlServerReportService> _logger;

    private static readonly PersianCalendar PersianCal = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly Regex ForbiddenSqlKeywordsRegex = new(
        @"\b(INSERT|UPDATE|DELETE|DROP|ALTER|CREATE|TRUNCATE|EXEC|EXECUTE|MERGE|GRANT|REVOKE|DENY|BACKUP|RESTORE|SHUTDOWN|DBCC|OPENROWSET|OPENDATASOURCE|OPENDATA|BULK|INTO|RECONFIGURE)\b|\bxp_|\bsp_",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public SqlServerReportService(
        TaxSummaryDbContext db,
        IReportingRepository reportingRepository,
        SqlConnectionCredentialProtector protector,
        ILogger<SqlServerReportService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _reportingRepository = reportingRepository ?? throw new ArgumentNullException(nameof(reportingRepository));
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<List<ExternalSqlConnectionDto>>> GetConnectionsAsync(CancellationToken ct = default)
    {
        try
        {
            var items = await _db.ExternalSqlConnections
                .AsNoTracking()
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ExternalSqlConnectionDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    ServerAddress = c.ServerAddress,
                    Port = c.Port,
                    DatabaseName = c.DatabaseName,
                    AuthType = c.AuthType,
                    Username = c.Username,
                    HasPassword = !string.IsNullOrEmpty(c.EncryptedPassword),
                    EncryptConnection = c.EncryptConnection,
                    TrustServerCertificate = c.TrustServerCertificate,
                    ConnectionTimeoutSeconds = c.ConnectionTimeoutSeconds,
                    IsActive = c.IsActive,
                    LastTestedAt = c.LastTestedAt,
                    LastTestSuccess = c.LastTestSuccess,
                    CreatedAt = c.CreatedAt,
                    UpdatedAt = c.UpdatedAt
                })
                .ToListAsync(ct);

            return Result.Success(items);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading external SQL Server connections");
            return Result.Failure<List<ExternalSqlConnectionDto>>($"خطا در دریافت فهرست اتصالات SQL Server: {ex.Message}");
        }
    }

    public async Task<Result<ExternalSqlConnectionDto>> CreateConnectionAsync(
        SaveSqlConnectionRequestDto request,
        Guid? createdByUserId,
        CancellationToken ct = default)
    {
        try
        {
            var trimmedName = request.Name.Trim();
            var duplicate = await _db.ExternalSqlConnections
                .AnyAsync(c => c.Name.ToLower() == trimmedName.ToLower(), ct);
            if (duplicate)
                return Result.Failure<ExternalSqlConnectionDto>($"اتصالی با نام «{trimmedName}» قبلاً ثبت شده است.");

            var encryptedPassword = string.Equals(request.AuthType, "WindowsAuth", StringComparison.OrdinalIgnoreCase)
                ? null
                : _protector.Protect(request.Password);

            var entity = ExternalSqlConnection.Create(
                name: trimmedName,
                serverAddress: request.ServerAddress,
                port: request.Port,
                databaseName: request.DatabaseName,
                authType: request.AuthType,
                username: request.Username,
                encryptedPassword: encryptedPassword,
                encryptConnection: request.EncryptConnection,
                trustServerCertificate: request.TrustServerCertificate,
                connectionTimeoutSeconds: request.ConnectionTimeoutSeconds,
                createdByUserId: createdByUserId);

            await _db.ExternalSqlConnections.AddAsync(entity, ct);
            await _db.SaveChangesAsync(ct);

            return Result.Success(MapToDto(entity));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating external SQL Server connection '{Name}'", request.Name);
            return Result.Failure<ExternalSqlConnectionDto>($"خطا در ذخیره اتصال SQL Server: {ex.Message}");
        }
    }

    public async Task<Result<ExternalSqlConnectionDto>> UpdateConnectionAsync(
        Guid id,
        SaveSqlConnectionRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            var entity = await _db.ExternalSqlConnections.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (entity == null)
                return Result.Failure<ExternalSqlConnectionDto>("اتصال SQL Server مورد نظر یافت نشد.");

            var trimmedName = request.Name.Trim();
            var duplicate = await _db.ExternalSqlConnections
                .AnyAsync(c => c.Id != id && c.Name.ToLower() == trimmedName.ToLower(), ct);
            if (duplicate)
                return Result.Failure<ExternalSqlConnectionDto>($"اتصال دیگری با نام «{trimmedName}» وجود دارد.");

            var replacePassword = !string.IsNullOrEmpty(request.Password);
            var encryptedPassword = replacePassword ? _protector.Protect(request.Password) : null;

            entity.Update(
                name: trimmedName,
                serverAddress: request.ServerAddress,
                port: request.Port,
                databaseName: request.DatabaseName,
                authType: request.AuthType,
                username: request.Username,
                encryptedPassword: encryptedPassword,
                encryptConnection: request.EncryptConnection,
                trustServerCertificate: request.TrustServerCertificate,
                connectionTimeoutSeconds: request.ConnectionTimeoutSeconds,
                replacePassword: replacePassword);

            await _db.SaveChangesAsync(ct);
            return Result.Success(MapToDto(entity));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating external SQL Server connection '{Id}'", id);
            return Result.Failure<ExternalSqlConnectionDto>($"خطا در به‌روزرسانی اتصال SQL Server: {ex.Message}");
        }
    }

    public async Task<Result<bool>> DeleteConnectionAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var entity = await _db.ExternalSqlConnections.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (entity == null)
                return Result.Failure<bool>("اتصال SQL Server مورد نظر یافت نشد.");

            var allReports = await _db.ReportDefinitions.AsNoTracking().ToListAsync(ct);
            var dependentCodes = new List<string>();
            foreach (var r in allReports)
            {
                if (string.IsNullOrWhiteSpace(r.ConfigurationJson)) continue;
                try
                {
                    var cfg = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(r.ConfigurationJson, JsonOptions);
                    if (cfg?.SqlSource != null && cfg.SqlSource.ConnectionId == id)
                    {
                        dependentCodes.Add(r.Code);
                    }
                }
                catch
                {
                    // Ignore non-custom report configs
                }
            }

            if (dependentCodes.Count > 0)
            {
                return Result.Failure<bool>(
                    $"این اتصال توسط گزارش‌های زیر استفاده می‌شود و قابل حذف نیست ({string.Join("، ", dependentCodes)}). ابتدا گزارش‌های وابسته را حذف نمایید.");
            }

            _db.ExternalSqlConnections.Remove(entity);
            await _db.SaveChangesAsync(ct);
            return Result.Success(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting external SQL Server connection '{Id}'", id);
            return Result.Failure<bool>($"خطا در حذف اتصال SQL Server: {ex.Message}");
        }
    }

    public async Task<Result<TestSqlConnectionResultDto>> TestConnectionAsync(
        TestSqlConnectionRequestDto request,
        CancellationToken ct = default)
    {
        ExternalSqlConnection? savedEntity = null;
        string connectionString;

        try
        {
            if (request.ConnectionId.HasValue)
            {
                savedEntity = await _db.ExternalSqlConnections
                    .FirstOrDefaultAsync(c => c.Id == request.ConnectionId.Value, ct);
                if (savedEntity == null)
                    return Result.Failure<TestSqlConnectionResultDto>("اتصال SQL Server مورد نظر یافت نشد.");

                var passwordOverride = !string.IsNullOrEmpty(request.Password)
                    ? request.Password
                    : UnprotectSafely(savedEntity.EncryptedPassword);

                connectionString = BuildConnectionString(
                    string.IsNullOrWhiteSpace(request.ServerAddress) ? savedEntity.ServerAddress : request.ServerAddress,
                    request.Port ?? savedEntity.Port,
                    string.IsNullOrWhiteSpace(request.DatabaseName) ? savedEntity.DatabaseName : request.DatabaseName,
                    string.IsNullOrWhiteSpace(request.ServerAddress) ? savedEntity.AuthType : request.AuthType,
                    string.IsNullOrWhiteSpace(request.Username) ? savedEntity.Username : request.Username,
                    passwordOverride,
                    string.IsNullOrWhiteSpace(request.ServerAddress) ? savedEntity.EncryptConnection : request.EncryptConnection,
                    string.IsNullOrWhiteSpace(request.ServerAddress) ? savedEntity.TrustServerCertificate : request.TrustServerCertificate,
                    Math.Min(request.ConnectionTimeoutSeconds > 0 ? request.ConnectionTimeoutSeconds : savedEntity.ConnectionTimeoutSeconds, 15));
            }
            else
            {
                if (string.IsNullOrWhiteSpace(request.ServerAddress) || string.IsNullOrWhiteSpace(request.DatabaseName))
                    return Result.Failure<TestSqlConnectionResultDto>("آدرس سرور و نام پایگاه داده برای تست اتصال الزامی است.");

                connectionString = BuildConnectionString(
                    request.ServerAddress,
                    request.Port,
                    request.DatabaseName,
                    request.AuthType,
                    request.Username,
                    request.Password,
                    request.EncryptConnection,
                    request.TrustServerCertificate,
                    Math.Clamp(request.ConnectionTimeoutSeconds, 5, 30));
            }
        }
        catch (Exception ex)
        {
            return Result.Failure<TestSqlConnectionResultDto>($"خطا در آماده‌سازی رشته اتصال: {ex.Message}");
        }

        var sw = Stopwatch.StartNew();
        try
        {
            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync(ct);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT @@VERSION;";
            cmd.CommandTimeout = 10;
            var versionObj = await cmd.ExecuteScalarAsync(ct);
            sw.Stop();

            var versionLine = versionObj?.ToString()?.Split('\n').FirstOrDefault()?.Trim();

            if (savedEntity != null)
            {
                savedEntity.RecordTestResult(true);
                await _db.SaveChangesAsync(ct);
            }

            return Result.Success(new TestSqlConnectionResultDto
            {
                Success = true,
                Message = "اتصال به پایگاه داده SQL Server با موفقیت برقرار شد.",
                ServerVersion = versionLine,
                LatencyMs = sw.ElapsedMilliseconds
            });
        }
        catch (Exception ex)
        {
            sw.Stop();
            if (savedEntity != null)
            {
                try
                {
                    savedEntity.RecordTestResult(false);
                    await _db.SaveChangesAsync(ct);
                }
                catch
                {
                    // Ignore secondary persistence failure
                }
            }

            return Result.Success(new TestSqlConnectionResultDto
            {
                Success = false,
                Message = TranslateSqlExceptionMessage(ex),
                LatencyMs = sw.ElapsedMilliseconds
            });
        }
    }

    public async Task<Result<List<SqlDatabaseObjectDto>>> ListObjectsAsync(
        Guid connectionId,
        CancellationToken ct = default)
    {
        try
        {
            var connResult = await OpenValidatedConnectionAsync(connectionId, ct);
            if (connResult.IsFailure)
                return Result.Failure<List<SqlDatabaseObjectDto>>(connResult.Error);

            await using var conn = connResult.Value!;
            var objects = new List<SqlDatabaseObjectDto>();

            const string richSql = @"
                SELECT
                    t.TABLE_SCHEMA AS SchemaName,
                    t.TABLE_NAME AS ObjectName,
                    CASE WHEN t.TABLE_TYPE = 'VIEW' THEN 'VIEW' ELSE 'TABLE' END AS ObjectType,
                    ps.RowCountEst AS EstimatedRowCount
                FROM INFORMATION_SCHEMA.TABLES t
                LEFT JOIN sys.schemas s ON s.name = t.TABLE_SCHEMA
                LEFT JOIN sys.objects o ON o.schema_id = s.schema_id AND o.name = t.TABLE_NAME AND o.type IN ('U', 'V')
                LEFT JOIN (
                    SELECT object_id, SUM(rows) AS RowCountEst
                    FROM sys.partitions
                    WHERE index_id IN (0, 1)
                    GROUP BY object_id
                ) ps ON ps.object_id = o.object_id
                WHERE t.TABLE_TYPE IN ('BASE TABLE', 'VIEW')
                ORDER BY t.TABLE_TYPE, t.TABLE_SCHEMA, t.TABLE_NAME;";

            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = richSql;
                cmd.CommandTimeout = 20;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var schema = reader.GetString(0);
                    var name = reader.GetString(1);
                    var objType = reader.GetString(2);
                    long? estRows = reader.IsDBNull(3) ? null : Convert.ToInt64(reader.GetValue(3));

                    objects.Add(new SqlDatabaseObjectDto
                    {
                        SchemaName = schema,
                        ObjectName = name,
                        FullName = $"[{schema}].[{name}]",
                        ObjectType = objType,
                        EstimatedRowCount = estRows
                    });
                }
            }
            catch (SqlException)
            {
                objects.Clear();
                const string fallbackSql = @"
                    SELECT
                        TABLE_SCHEMA,
                        TABLE_NAME,
                        CASE WHEN TABLE_TYPE = 'VIEW' THEN 'VIEW' ELSE 'TABLE' END AS ObjectType
                    FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_TYPE IN ('BASE TABLE', 'VIEW')
                    ORDER BY TABLE_TYPE, TABLE_SCHEMA, TABLE_NAME;";

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = fallbackSql;
                cmd.CommandTimeout = 20;
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var schema = reader.GetString(0);
                    var name = reader.GetString(1);
                    var objType = reader.GetString(2);
                    objects.Add(new SqlDatabaseObjectDto
                    {
                        SchemaName = schema,
                        ObjectName = name,
                        FullName = $"[{schema}].[{name}]",
                        ObjectType = objType,
                        EstimatedRowCount = null
                    });
                }
            }

            return Result.Success(objects);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing SQL Server objects for connection '{ConnectionId}'", connectionId);
            return Result.Failure<List<SqlDatabaseObjectDto>>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlTableInspectionResultDto>> InspectObjectAsync(
        SqlTableInspectionRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            var connEntity = await _db.ExternalSqlConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ConnectionId, ct);

            if (connEntity == null)
                return Result.Failure<SqlTableInspectionResultDto>("اتصال SQL Server انتخاب شده یافت نشد.");

            var connResult = await OpenConnectionFromEntityAsync(connEntity, ct);
            if (connResult.IsFailure)
                return Result.Failure<SqlTableInspectionResultDto>(connResult.Error);

            await using var conn = connResult.Value!;

            var isCustomQuery = string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);
            string sourceExpr;
            string objectType;
            List<(string ColumnName, string DataType)> sqlColumns;
            List<SqlDetailedColumnInfo>? detailedColumns = null;
            string? sanitizedCustomQuery = null;

            if (isCustomQuery)
            {
                var queryValidation = ValidateReadOnlySelectQuery(request.CustomSqlQuery);
                if (queryValidation.IsFailure)
                    return Result.Failure<SqlTableInspectionResultDto>(queryValidation.Error);

                sanitizedCustomQuery = queryValidation.Value!;
                sourceExpr = WrapCustomQueryAsSubquery(sanitizedCustomQuery);
                objectType = "QUERY";
                sqlColumns = await GetCustomQueryColumnsAsync(conn, sourceExpr, ct);
                if (sqlColumns.Count == 0)
                    return Result.Failure<SqlTableInspectionResultDto>("کوئری وارد شده هیچ ستونی برنگرداند.");
            }
            else
            {
                var validatedType = await ValidateObjectExistsAsync(conn, request.SchemaName, request.ObjectName, ct);
                if (validatedType == null)
                    return Result.Failure<SqlTableInspectionResultDto>($"جدول یا نمای [{request.SchemaName}].[{request.ObjectName}] در پایگاه داده یافت نشد.");

                objectType = validatedType;
                sourceExpr = $"{QuoteIdentifier(request.SchemaName)}.{QuoteIdentifier(request.ObjectName)}";
                detailedColumns = await GetDetailedTableMetadataAsync(conn, request.SchemaName, request.ObjectName, ct);
                sqlColumns = detailedColumns.Select(c => (c.ColumnName, c.DataType)).ToList();
                if (sqlColumns.Count == 0)
                    return Result.Failure<SqlTableInspectionResultDto>("هیچ ستونی برای جدول یا نمای انتخاب شده یافت نشد.");
            }

            var sampleLimit = Math.Clamp(request.SampleRowsCount, 1, 50);
            var rawRows = new List<Dictionary<string, object?>>();
            await using (var sampleCmd = conn.CreateCommand())
            {
                sampleCmd.CommandText = $"SELECT TOP ({sampleLimit}) * FROM {sourceExpr};";
                sampleCmd.CommandTimeout = 30;

                await using var reader = await sampleCmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        var colName = reader.GetName(i);
                        row[colName] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }
                    rawRows.Add(row);
                }
            }

            long estimatedRows = isCustomQuery
                ? rawRows.Count
                : await EstimateObjectRowCountAsync(conn, request.SchemaName, request.ObjectName, rawRows.Count, ct);

            var columns = BuildInferredColumns(sqlColumns, rawRows, detailedColumns);
            var pkColumns = detailedColumns?.Where(c => c.IsPrimaryKey).Select(c => c.ColumnName).ToList() ?? new List<string>();
            var canConfigureRowEditing = !isCustomQuery &&
                                         string.Equals(objectType, "TABLE", StringComparison.OrdinalIgnoreCase) &&
                                         pkColumns.Count > 0;

            var sampleRows = new List<Dictionary<string, object?>>();
            foreach (var r in rawRows)
            {
                var mapped = new Dictionary<string, object?>();
                foreach (var col in columns)
                {
                    r.TryGetValue(col.OriginalHeader, out var cellVal);
                    mapped[col.FieldName] = CustomDatasetFieldHelper.FormatSampleCellValue(cellVal, col.DataType);
                }
                sampleRows.Add(mapped);
            }

            var baseName = isCustomQuery ? "CUSTOM_SQL" : request.ObjectName;
            return Result.Success(new SqlTableInspectionResultDto
            {
                ConnectionId = connEntity.Id,
                ConnectionName = connEntity.Name,
                QueryMode = isCustomQuery ? "CustomSelect" : "TableOrView",
                SchemaName = isCustomQuery ? string.Empty : request.SchemaName,
                ObjectName = isCustomQuery ? "CUSTOM_QUERY" : request.ObjectName,
                ObjectType = objectType,
                CustomSqlQuery = sanitizedCustomQuery,
                TotalEstimatedRows = estimatedRows,
                SuggestedReportCode = CustomDatasetFieldHelper.GenerateSafeReportCode(baseName, "REP_SQL_"),
                SuggestedReportTitle = isCustomQuery ? $"گزارش کوئری {connEntity.Name}" : $"گزارش {request.ObjectName}",
                PrimaryKeyColumns = pkColumns,
                CanConfigureRowEditing = canConfigureRowEditing,
                Columns = columns,
                SampleRows = sampleRows
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inspecting SQL Server object '{Schema}.{Object}'", request.SchemaName, request.ObjectName);
            return Result.Failure<SqlTableInspectionResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<ReportDefinitionDto>> CreateSqlServerReportAsync(
        CreateSqlServerReportRequestDto request,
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

            var cleanCode = CustomDatasetFieldHelper.GenerateSafeReportCode(request.ReportCode, "REP_SQL_");
            var existing = await _reportingRepository.GetReportDefinitionByCodeAsync(cleanCode, ct);
            if (existing != null)
                return Result.Failure<ReportDefinitionDto>($"گزارشی با کد «{cleanCode}» قبلاً در سامانه ثبت شده است.");

            if (request.DomainSource <= 0 || !await _db.ReportCategories.AnyAsync(c => c.Id == request.DomainSource && c.IsActive, ct))
                return Result.Failure<ReportDefinitionDto>("انتخاب دسته‌بندی موضوعی معتبر و فعال برای گزارش الزامی است.");

            var connEntity = await _db.ExternalSqlConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ConnectionId, ct);
            if (connEntity == null)
                return Result.Failure<ReportDefinitionDto>("اتصال SQL Server انتخاب شده یافت نشد.");

            var connResult = await OpenConnectionFromEntityAsync(connEntity, ct);
            if (connResult.IsFailure)
                return Result.Failure<ReportDefinitionDto>(connResult.Error);

            await using var conn = connResult.Value!;

            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
            var isCustomQuery = string.Equals(request.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);
            string objectType;
            HashSet<string> realColumns;
            List<SqlDetailedColumnInfo>? detailedColumns = null;
            string? sanitizedCustomQuery = null;

            if (isCustomQuery)
            {
                var queryValidation = ValidateReadOnlySelectQuery(request.CustomSqlQuery);
                if (queryValidation.IsFailure)
                    return Result.Failure<ReportDefinitionDto>(queryValidation.Error);

                sanitizedCustomQuery = queryValidation.Value!;
                objectType = "QUERY";
                var cols = await GetCustomQueryColumnsAsync(conn, WrapCustomQueryAsSubquery(sanitizedCustomQuery), ct);
                realColumns = cols.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                var validatedType = await ValidateObjectExistsAsync(conn, request.SchemaName, request.ObjectName, ct);
                if (validatedType == null)
                    return Result.Failure<ReportDefinitionDto>($"جدول یا نمای [{request.SchemaName}].[{request.ObjectName}] در SQL Server یافت نشد.");

                objectType = validatedType;
                detailedColumns = await GetDetailedTableMetadataAsync(conn, request.SchemaName, request.ObjectName, ct);
                realColumns = detailedColumns.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            foreach (var col in request.Columns)
            {
                if (!realColumns.Contains(col.OriginalHeader))
                    return Result.Failure<ReportDefinitionDto>($"ستون «{col.OriginalHeader}» در منبع SQL انتخاب‌شده یافت نشد.");
            }

            if (!string.IsNullOrWhiteSpace(request.OfficeScopeColumnName) &&
                !realColumns.Contains(request.OfficeScopeColumnName) &&
                !request.Columns.Any(c => c.FieldName.Equals(request.OfficeScopeColumnName, StringComparison.OrdinalIgnoreCase)))
            {
                return Result.Failure<ReportDefinitionDto>("ستون انتخاب‌شده برای محدودسازی دسترسی ادارات معتبر نیست.");
            }

            if (request.RowEditPolicy?.Enabled == true && !isAdmin)
            {
                return Result.Failure<ReportDefinitionDto>("تنظیم و اعطای دسترسی تغییر سطرهای SQL Server صرفاً برای مدیر ارشد سامانه (Admin) مجاز است.");
            }

            var detailByName = detailedColumns?.ToDictionary(d => d.ColumnName, d => d, StringComparer.OrdinalIgnoreCase)
                               ?? new Dictionary<string, SqlDetailedColumnInfo>(StringComparer.OrdinalIgnoreCase);

            foreach (var col in request.Columns)
            {
                if (detailByName.TryGetValue(col.OriginalHeader, out var meta))
                {
                    col.IsPrimaryKey = meta.IsPrimaryKey;
                    col.IsIdentity = meta.IsIdentity;
                    col.IsComputed = meta.IsComputed;
                    col.IsNullable = meta.IsNullable;
                    col.SqlDataType = meta.DataType;
                    col.MaxLength = meta.MaxLength;
                    if (!isAdmin || meta.IsIdentity || meta.IsComputed || IsReadOnlySqlType(meta.DataType))
                    {
                        col.IsEditable = false;
                    }
                }
                else
                {
                    col.IsEditable = false;
                }
            }

            SqlRowEditPolicyDto? sanitizedPolicy = null;
            if (request.RowEditPolicy?.Enabled == true)
            {
                if (isCustomQuery || !string.Equals(objectType, "TABLE", StringComparison.OrdinalIgnoreCase))
                    return Result.Failure<ReportDefinitionDto>("امکان تغییر سطرها فقط برای جداول مستقیم (Table) پشتیبانی می‌شود.");

                var realPks = detailedColumns?.Where(d => d.IsPrimaryKey).Select(d => d.ColumnName).ToList() ?? new List<string>();
                if (realPks.Count == 0)
                    return Result.Failure<ReportDefinitionDto>("جدول انتخاب‌شده فاقد کلید اصلی (Primary Key) است و امکان ویرایش امن سطرها وجود ندارد.");

                foreach (var pkName in realPks)
                {
                    if (!request.Columns.Any(c => string.Equals(c.OriginalHeader, pkName, StringComparison.OrdinalIgnoreCase)))
                        return Result.Failure<ReportDefinitionDto>($"ستون کلید اصلی «{pkName}» باید در فهرست ستون‌های گزارش وجود داشته باشد.");
                }

                if (!request.RowEditPolicy.AllowUpdate && !request.RowEditPolicy.AllowInsert && !request.RowEditPolicy.AllowDelete)
                    return Result.Failure<ReportDefinitionDto>("حداقل یکی از مجوزهای ویرایش، افزودن یا حذف سطر باید فعال باشد.");

                sanitizedPolicy = new SqlRowEditPolicyDto
                {
                    Enabled = true,
                    AllowUpdate = request.RowEditPolicy.AllowUpdate,
                    AllowInsert = request.RowEditPolicy.AllowInsert,
                    AllowDelete = request.RowEditPolicy.AllowDelete,
                    PrimaryKeyColumns = realPks,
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

            var configDto = new CustomDatasetConfigJsonDto
            {
                SourceType = "SqlServer",
                SqlSource = new SqlServerReportSourceConfigDto
                {
                    ConnectionId = connEntity.Id,
                    ConnectionName = connEntity.Name,
                    QueryMode = isCustomQuery ? "CustomSelect" : "TableOrView",
                    SchemaName = isCustomQuery ? string.Empty : request.SchemaName,
                    ObjectName = isCustomQuery ? "CUSTOM_QUERY" : request.ObjectName,
                    ObjectType = objectType,
                    CustomSqlQuery = sanitizedCustomQuery,
                    BaseFilters = request.BaseFilters ?? new List<DynamicFilterConditionDto>(),
                    OfficeScopeColumnName = string.IsNullOrWhiteSpace(request.OfficeScopeColumnName) ? null : request.OfficeScopeColumnName.Trim(),
                    CommandTimeoutSeconds = 30,
                    RowEditPolicy = sanitizedPolicy
                },
                DatasetTableName = string.Empty,
                OriginalFileName = isCustomQuery
                    ? $"{connEntity.Name} (کوئری سفارشی)"
                    : $"{connEntity.Name} ({request.SchemaName}.{request.ObjectName})",
                UploadedSheetName = isCustomQuery ? "QUERY" : request.SchemaName,
                TotalRowCount = 0,
                DefaultSortField = request.DefaultSortField ?? request.Columns.FirstOrDefault(c => c.IsVisible)?.FieldName,
                DefaultSortDescending = request.DefaultSortDescending,
                QuickFilterColumns = request.QuickFilterColumns ?? new List<string>(),
                Columns = request.Columns,
                ViewSettings = request.ViewSettings == null
                    ? null
                    : await ExecutiveReportingService.ResolveAuthorizedViewSettingsAsync(_db, request.ViewSettings, null, userRole, ct)
            };

            var configJson = JsonSerializer.Serialize(configDto, JsonOptions);

            DateTime? calculatedExpiresAt = request.ExpiresAt;
            if (request.ValidityDays.HasValue && request.ValidityDays.Value > 0)
            {
                calculatedExpiresAt = DateTime.UtcNow.AddDays(request.ValidityDays.Value);
            }

            var defaultDesc = isCustomQuery
                ? $"گزارش زنده از کوئری سفارشی SELECT در پایگاه داده {connEntity.DatabaseName}"
                : $"گزارش زنده متصل به جدول [{request.SchemaName}].[{request.ObjectName}] در پایگاه داده {connEntity.DatabaseName}";

            var report = ReportDefinition.Create(
                code: cleanCode,
                title: request.Title,
                description: string.IsNullOrWhiteSpace(request.Description) ? defaultDesc : request.Description,
                source: (ReportDomainSource)request.DomainSource,
                category: ReportCategory.Operational,
                type: ReportType.Tabular,
                configurationJson: configJson,
                isSystemReport: false,
                requiredRole: string.IsNullOrWhiteSpace(request.RequiredRole) || string.Equals(request.RequiredRole, "ALL", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : request.RequiredRole.Trim(),
                createdByUserId: createdByUserId,
                expiresAt: calculatedExpiresAt);

            await _reportingRepository.AddReportDefinitionAsync(report, ct);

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
            _logger.LogError(ex, "Error creating SQL Server report '{ReportCode}'", request.ReportCode);
            return Result.Failure<ReportDefinitionDto>($"خطا در ایجاد گزارش SQL Server: {ex.Message}");
        }
    }

    public async Task<Result<(List<Dictionary<string, object?>> Rows, Dictionary<string, object?> Summary, int TotalCount)>> QuerySqlServerReportAsync(
        string reportCode,
        ReportFilterParametersDto parameters,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, parameters, userAssignedOfficeIds, includeUserFilters: true, ct);
            if (prepResult.IsFailure)
                return Result.Failure<(List<Dictionary<string, object?>>, Dictionary<string, object?>, int)>(prepResult.Error);

            using var ctx = prepResult.Value!;

            // A. Count Query
            int totalCount;
            await using (var countCmd = ctx.Connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT_BIG(1) FROM {ctx.SourceExpression} WHERE {ctx.WhereSql};";
                countCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(countCmd, ctx.Parameters);
                var countRes = await countCmd.ExecuteScalarAsync(ct);
                var countLong = Convert.ToInt64(countRes);
                totalCount = countLong > int.MaxValue ? int.MaxValue : (int)countLong;
            }

            // B. Aggregates Query
            var summaryAggregates = new Dictionary<string, object?>();
            var aggCols = ctx.ActiveColumns.Where(c => c.HasAggregateSum || c.Aggregate == "Sum" || c.Aggregate == "Average" || c.Aggregate == "Count").ToList();
            if (aggCols.Count > 0)
            {
                try
                {
                    var aggSelects = aggCols.Select(c =>
                    {
                        var qCol = QuoteIdentifier(c.OriginalHeader);
                        if (c.Aggregate == "Count")
                            return $"COUNT({qCol}) AS {QuoteIdentifier(c.FieldName + "_agg")}";
                        var func = c.Aggregate == "Average" ? "AVG" : "SUM";
                        return $"{func}(TRY_CAST({qCol} AS DECIMAL(38,4))) AS {QuoteIdentifier(c.FieldName + "_agg")}";
                    });

                    await using var aggCmd = ctx.Connection.CreateCommand();
                    aggCmd.CommandText = $"SELECT {string.Join(", ", aggSelects)} FROM {ctx.SourceExpression} WHERE {ctx.WhereSql};";
                    aggCmd.CommandTimeout = ctx.CommandTimeout;
                    AddParameters(aggCmd, ctx.Parameters);

                    await using var aggReader = await aggCmd.ExecuteReaderAsync(ct);
                    if (await aggReader.ReadAsync(ct))
                    {
                        for (int i = 0; i < aggCols.Count; i++)
                        {
                            var col = aggCols[i];
                            summaryAggregates[col.FieldName] = aggReader.IsDBNull(i) ? 0m : aggReader.GetValue(i);
                        }
                    }
                }
                catch (Exception aggEx)
                {
                    _logger.LogWarning(aggEx, "Could not compute SQL Server aggregates for report '{ReportCode}'", reportCode);
                }
            }

            // C. Paged Data Query
            var page = Math.Max(1, parameters.PageNumber);
            var pageSize = Math.Max(1, Math.Min(parameters.PageSize, 100000));
            var offset = (long)(page - 1) * pageSize;

            string sortSql = "(SELECT NULL)";
            if (!string.IsNullOrWhiteSpace(parameters.SortBy) && ctx.ValidByField.TryGetValue(parameters.SortBy, out var sortCol))
            {
                var dir = parameters.SortDescending ? "DESC" : "ASC";
                sortSql = $"{QuoteIdentifier(sortCol.OriginalHeader)} {dir}";
            }
            else if (!string.IsNullOrWhiteSpace(ctx.Config.DefaultSortField) && ctx.ValidByField.TryGetValue(ctx.Config.DefaultSortField, out var defSortCol))
            {
                var dir = ctx.Config.DefaultSortDescending ? "DESC" : "ASC";
                sortSql = $"{QuoteIdentifier(defSortCol.OriginalHeader)} {dir}";
            }

            var selectCols = string.Join(", ", ctx.ActiveColumns.Select(c => $"{QuoteIdentifier(c.OriginalHeader)} AS {QuoteIdentifier(c.FieldName)}"));
            var dataSql = $@"
                SELECT {selectCols}
                FROM {ctx.SourceExpression}
                WHERE {ctx.WhereSql}
                ORDER BY {sortSql}
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

            var rows = new List<Dictionary<string, object?>>();
            await using (var dataCmd = ctx.Connection.CreateCommand())
            {
                dataCmd.CommandText = dataSql;
                dataCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(dataCmd, ctx.Parameters);
                dataCmd.Parameters.Add(new SqlParameter("@Offset", offset));
                dataCmd.Parameters.Add(new SqlParameter("@PageSize", pageSize));

                await using var reader = await dataCmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < ctx.ActiveColumns.Count; i++)
                    {
                        var col = ctx.ActiveColumns[i];
                        if (reader.IsDBNull(i))
                        {
                            row[col.FieldName] = null;
                        }
                        else
                        {
                            var rawVal = reader.GetValue(i);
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
            _logger.LogError(ex, "Error executing SQL Server report '{ReportCode}'", reportCode);
            return Result.Failure<(List<Dictionary<string, object?>>, Dictionary<string, object?>, int)>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<List<QuickFilterOptionDto>>> GetQuickFilterOptionsAsync(
        string reportCode,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var prepResult = await PrepareLiveQueryContextAsync(
                reportCode,
                new ReportFilterParametersDto(),
                userAssignedOfficeIds,
                includeUserFilters: false,
                ct);
            if (prepResult.IsFailure)
                return Result.Failure<List<QuickFilterOptionDto>>(prepResult.Error);

            using var ctx = prepResult.Value!;

            var quickFields = (ctx.Config.QuickFilterColumns ?? new List<string>())
                .Where(f => ctx.ValidByField.ContainsKey(f))
                .Take(6)
                .ToList();

            var options = new List<QuickFilterOptionDto>();
            foreach (var field in quickFields)
            {
                var col = ctx.ValidByField[field];
                var qCol = QuoteIdentifier(col.OriginalHeader);
                var values = new List<string>();

                await using var cmd = ctx.Connection.CreateCommand();
                cmd.CommandText = $@"
                    SELECT DISTINCT TOP (100) LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(300)))) AS Val
                    FROM {ctx.SourceExpression}
                    WHERE {ctx.WhereSql}
                      AND {qCol} IS NOT NULL
                      AND LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(300)))) <> N''
                    ORDER BY Val ASC;";
                cmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(cmd, ctx.Parameters);

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    if (!reader.IsDBNull(0))
                    {
                        var val = reader.GetString(0);
                        if (!string.IsNullOrWhiteSpace(val))
                            values.Add(val);
                    }
                }

                options.Add(new QuickFilterOptionDto
                {
                    FieldName = col.FieldName,
                    PersianLabel = col.PersianLabel,
                    Values = values
                });
            }

            return Result.Success(options);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching quick filter options for report '{ReportCode}'", reportCode);
            return Result.Failure<List<QuickFilterOptionDto>>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlSchemaSyncResultDto>> SyncSchemaAsync(
        string reportCode,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<SqlSchemaSyncResultDto>($"گزارش با کد «{reportCode}» یافت نشد.");

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config?.SqlSource == null)
                return Result.Failure<SqlSchemaSyncResultDto>("این گزارش به SQL Server متصل نیست.");

            var connEntity = await _db.ExternalSqlConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == config.SqlSource.ConnectionId, ct);
            if (connEntity == null || !connEntity.IsActive)
                return Result.Failure<SqlSchemaSyncResultDto>("اتصال SQL Server مرتبط با این گزارش یافت نشد یا غیرفعال است.");

            var connResult = await OpenConnectionFromEntityAsync(connEntity, ct);
            if (connResult.IsFailure)
                return Result.Failure<SqlSchemaSyncResultDto>(connResult.Error);

            await using var conn = connResult.Value!;
            List<(string ColumnName, string DataType)> sqlColumns;
            List<SqlDetailedColumnInfo>? detailedColumns = null;

            if (string.Equals(config.SqlSource.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            {
                var qv = ValidateReadOnlySelectQuery(config.SqlSource.CustomSqlQuery);
                if (qv.IsFailure)
                    return Result.Failure<SqlSchemaSyncResultDto>(qv.Error);
                sqlColumns = await GetCustomQueryColumnsAsync(conn, WrapCustomQueryAsSubquery(qv.Value!), ct);
            }
            else
            {
                var objType = await ValidateObjectExistsAsync(conn, config.SqlSource.SchemaName, config.SqlSource.ObjectName, ct);
                if (objType == null)
                    return Result.Failure<SqlSchemaSyncResultDto>($"جدول یا نمای [{config.SqlSource.SchemaName}].[{config.SqlSource.ObjectName}] در SQL Server یافت نشد.");
                config.SqlSource.ObjectType = objType;
                detailedColumns = await GetDetailedTableMetadataAsync(conn, config.SqlSource.SchemaName, config.SqlSource.ObjectName, ct);
                sqlColumns = detailedColumns.Select(c => (c.ColumnName, c.DataType)).ToList();
            }

            if (sqlColumns.Count == 0)
                return Result.Failure<SqlSchemaSyncResultDto>("هیچ ستونی از منبع SQL Server بازگردانده نشد.");

            var detailByName = detailedColumns?.ToDictionary(d => d.ColumnName, d => d, StringComparer.OrdinalIgnoreCase)
                               ?? new Dictionary<string, SqlDetailedColumnInfo>(StringComparer.OrdinalIgnoreCase);

            var existingByHeader = config.Columns
                .Where(c => !string.IsNullOrWhiteSpace(c.OriginalHeader))
                .ToDictionary(c => c.OriginalHeader, c => c, StringComparer.OrdinalIgnoreCase);

            var sqlColNames = sqlColumns.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Preserve existing order first, keeping columns that still exist
            var syncedColumns = new List<CustomDatasetColumnDto>();
            var removedColumns = new List<string>();
            foreach (var existingCol in config.Columns.OrderBy(c => c.DisplayOrder))
            {
                if (sqlColNames.Contains(existingCol.OriginalHeader))
                {
                    if (detailByName.TryGetValue(existingCol.OriginalHeader, out var meta))
                    {
                        existingCol.IsPrimaryKey = meta.IsPrimaryKey;
                        existingCol.IsIdentity = meta.IsIdentity;
                        existingCol.IsComputed = meta.IsComputed;
                        existingCol.IsNullable = meta.IsNullable;
                        existingCol.SqlDataType = meta.DataType;
                        existingCol.MaxLength = meta.MaxLength;
                        if (meta.IsIdentity || meta.IsComputed || IsReadOnlySqlType(meta.DataType))
                        {
                            existingCol.IsEditable = false;
                        }
                    }
                    syncedColumns.Add(existingCol);
                }
                else
                {
                    removedColumns.Add(existingCol.OriginalHeader);
                }
            }

            // Compute next safe fieldName index c_XX
            int nextIndex = 1;
            foreach (var c in syncedColumns)
            {
                if (c.FieldName.StartsWith("c_", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(c.FieldName[2..], out var num) &&
                    num >= nextIndex)
                {
                    nextIndex = num + 1;
                }
            }

            var addedColumns = new List<string>();
            foreach (var (colName, sqlType) in sqlColumns)
            {
                if (existingByHeader.ContainsKey(colName))
                    continue;

                var dataType = CustomDatasetFieldHelper.InferDataType(colName, new List<string>(), sqlType);
                var isCurrency = dataType == "currency";
                var isIdOrYear = dataType is "id" or "year";
                detailByName.TryGetValue(colName, out var meta);

                syncedColumns.Add(new CustomDatasetColumnDto
                {
                    FieldName = $"c_{nextIndex:00}",
                    OriginalHeader = colName,
                    PersianLabel = colName,
                    DataType = dataType,
                    IsVisible = true,
                    IsSortable = true,
                    HasAggregateSum = isCurrency,
                    Aggregate = isCurrency ? "Sum" : null,
                    Alignment = isCurrency ? "left" : (isIdOrYear || dataType == "date" ? "center" : "right"),
                    DisplayOrder = syncedColumns.Count + 1,
                    SampleValues = new List<string>(),
                    IsPrimaryKey = meta?.IsPrimaryKey ?? false,
                    IsIdentity = meta?.IsIdentity ?? false,
                    IsComputed = meta?.IsComputed ?? false,
                    IsNullable = meta?.IsNullable ?? true,
                    IsEditable = false,
                    SqlDataType = meta?.DataType ?? sqlType,
                    MaxLength = meta?.MaxLength
                });

                addedColumns.Add(colName);
                nextIndex++;
            }

            if (config.SqlSource.RowEditPolicy != null && detailedColumns != null)
            {
                var livePks = detailedColumns.Where(d => d.IsPrimaryKey).Select(d => d.ColumnName).ToList();
                config.SqlSource.RowEditPolicy.PrimaryKeyColumns = livePks;
                if (livePks.Count == 0 || !string.Equals(config.SqlSource.ObjectType, "TABLE", StringComparison.OrdinalIgnoreCase))
                {
                    config.SqlSource.RowEditPolicy.Enabled = false;
                }
            }

            for (int i = 0; i < syncedColumns.Count; i++)
            {
                syncedColumns[i].DisplayOrder = i + 1;
            }

            var validFieldSet = syncedColumns.Select(c => c.FieldName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            config.Columns = syncedColumns;
            config.QuickFilterColumns = (config.QuickFilterColumns ?? new List<string>())
                .Where(f => validFieldSet.Contains(f))
                .ToList();

            if (!string.IsNullOrWhiteSpace(config.DefaultSortField) && !validFieldSet.Contains(config.DefaultSortField))
            {
                config.DefaultSortField = syncedColumns.FirstOrDefault(c => c.IsVisible)?.FieldName;
            }

            var updatedJson = JsonSerializer.Serialize(config, JsonOptions);
            report.Update(report.Title, report.Description, updatedJson, report.RequiredRole, report.ExpiresAt);
            report.MarkDataRefreshed();
            await _reportingRepository.UpdateReportDefinitionAsync(report, ct);

            return Result.Success(new SqlSchemaSyncResultDto
            {
                AddedCount = addedColumns.Count,
                RemovedCount = removedColumns.Count,
                AddedColumns = addedColumns,
                RemovedColumns = removedColumns,
                Columns = syncedColumns
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing schema for SQL Server report '{ReportCode}'", reportCode);
            return Result.Failure<SqlSchemaSyncResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlServerReportSummaryResultDto>> GetReportSummaryAsync(
        string reportCode,
        SqlServerReportSummaryRequestDto request,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, filterParams, userAssignedOfficeIds, includeUserFilters: true, ct);
            if (prepResult.IsFailure)
                return Result.Failure<SqlServerReportSummaryResultDto>(prepResult.Error);

            using var ctx = prepResult.Value!;

            // 1. Total rows
            int totalCount;
            await using (var countCmd = ctx.Connection.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT_BIG(1) FROM {ctx.SourceExpression} WHERE {ctx.WhereSql};";
                countCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(countCmd, ctx.Parameters);
                var countLong = Convert.ToInt64(await countCmd.ExecuteScalarAsync(ct));
                totalCount = countLong > int.MaxValue ? int.MaxValue : (int)countLong;
            }

            // 2. Numeric / Currency summary KPI cards (up to 6 visible numeric/currency columns)
            var numericCols = ctx.ActiveColumns
                .Where(c => c.IsVisible && c.DataType is "currency" or "number")
                .OrderByDescending(c => c.HasAggregateSum)
                .ThenBy(c => c.DisplayOrder)
                .Take(6)
                .ToList();

            var kpiMetrics = new List<SqlNumericSummaryMetricDto>();
            if (numericCols.Count > 0)
            {
                var selects = new List<string>();
                foreach (var col in numericCols)
                {
                    var expr = $"TRY_CAST({QuoteIdentifier(col.OriginalHeader)} AS DECIMAL(38,4))";
                    selects.Add($"COALESCE(SUM({expr}), 0)");
                    selects.Add($"COALESCE(AVG({expr}), 0)");
                    selects.Add($"COALESCE(MIN({expr}), 0)");
                    selects.Add($"COALESCE(MAX({expr}), 0)");
                }

                await using var kpiCmd = ctx.Connection.CreateCommand();
                kpiCmd.CommandText = $"SELECT {string.Join(", ", selects)} FROM {ctx.SourceExpression} WHERE {ctx.WhereSql};";
                kpiCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(kpiCmd, ctx.Parameters);

                await using var reader = await kpiCmd.ExecuteReaderAsync(ct);
                if (await reader.ReadAsync(ct))
                {
                    for (int i = 0; i < numericCols.Count; i++)
                    {
                        var col = numericCols[i];
                        int baseIdx = i * 4;
                        kpiMetrics.Add(new SqlNumericSummaryMetricDto
                        {
                            FieldName = col.FieldName,
                            PersianLabel = col.PersianLabel,
                            DataType = col.DataType,
                            Sum = reader.IsDBNull(baseIdx) ? 0m : Convert.ToDecimal(reader.GetValue(baseIdx)),
                            Average = reader.IsDBNull(baseIdx + 1) ? 0m : Convert.ToDecimal(reader.GetValue(baseIdx + 1)),
                            Min = reader.IsDBNull(baseIdx + 2) ? 0m : Convert.ToDecimal(reader.GetValue(baseIdx + 2)),
                            Max = reader.IsDBNull(baseIdx + 3) ? 0m : Convert.ToDecimal(reader.GetValue(baseIdx + 3)),
                        });
                    }
                }
            }

            // 3. Categorical GROUP BY breakdown
            CustomDatasetColumnDto? groupCol = null;
            if (!string.IsNullOrWhiteSpace(request.GroupByField) && ctx.ValidByField.TryGetValue(request.GroupByField, out var explicitGroup))
            {
                groupCol = explicitGroup;
            }
            else
            {
                var firstQuick = (ctx.Config.QuickFilterColumns ?? new List<string>())
                    .Select(f => ctx.ValidByField.TryGetValue(f, out var q) ? q : null)
                    .FirstOrDefault(c => c != null);

                groupCol = firstQuick
                    ?? ctx.ActiveColumns.FirstOrDefault(c => c.IsVisible && c.DataType is "badge" or "year")
                    ?? ctx.ActiveColumns.FirstOrDefault(c => c.IsVisible && c.DataType == "string");
            }

            var primaryMetric = numericCols.FirstOrDefault();
            var groups = new List<SqlGroupBreakdownItemDto>();
            if (groupCol != null)
            {
                var qGroup = QuoteIdentifier(groupCol.OriginalHeader);
                var groupExpr = $"COALESCE(NULLIF(LTRIM(RTRIM(CAST({qGroup} AS NVARCHAR(250)))), N''), N'نامشخص')";
                var metricSelect = primaryMetric != null
                    ? $", COALESCE(SUM(TRY_CAST({QuoteIdentifier(primaryMetric.OriginalHeader)} AS DECIMAL(38,4))), 0) AS MetricSum"
                    : string.Empty;

                await using var grpCmd = ctx.Connection.CreateCommand();
                grpCmd.CommandText = $@"
                    SELECT TOP (10)
                        {groupExpr} AS GroupVal,
                        COUNT_BIG(1) AS Cnt
                        {metricSelect}
                    FROM {ctx.SourceExpression}
                    WHERE {ctx.WhereSql}
                    GROUP BY {groupExpr}
                    ORDER BY Cnt DESC;";
                grpCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(grpCmd, ctx.Parameters);

                await using var reader = await grpCmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var label = reader.IsDBNull(0) ? "نامشخص" : reader.GetString(0);
                    var cnt = Convert.ToInt64(reader.GetValue(1));
                    decimal? metricSum = primaryMetric != null && !reader.IsDBNull(2)
                        ? Convert.ToDecimal(reader.GetValue(2))
                        : null;

                    groups.Add(new SqlGroupBreakdownItemDto
                    {
                        GroupValue = label,
                        RowCount = cnt,
                        Percentage = totalCount > 0 ? Math.Round((double)cnt / totalCount * 100, 1) : 0,
                        PrimaryMetricSum = metricSum
                    });
                }
            }

            return Result.Success(new SqlServerReportSummaryResultDto
            {
                TotalRowCount = totalCount,
                KpiMetrics = kpiMetrics,
                GroupByField = groupCol?.FieldName,
                GroupByPersianLabel = groupCol?.PersianLabel,
                PrimaryMetricLabel = primaryMetric?.PersianLabel,
                Groups = groups
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error computing SQL Server report summary for '{ReportCode}'", reportCode);
            return Result.Failure<SqlServerReportSummaryResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<PivotGroupedDataPayloadDto>> QuerySqlServerPivotAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<ReportColumnMetadataDto> columns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, filterParams, userAssignedOfficeIds, includeUserFilters: true, ct);
            if (prepResult.IsFailure)
                return Result.Failure<PivotGroupedDataPayloadDto>(prepResult.Error);

            using var ctx = prepResult.Value!;

            var extraWhereClauses = new List<string> { ctx.WhereSql };
            var extraParams = new List<(string Name, object Value)>(ctx.Parameters);

            if (request.PivotFilters != null && request.PivotFilters.Count > 0)
            {
                ApplySqlPivotFilters(request.PivotFilters, ctx.ValidByField, ctx.SqlTypesByColumn, extraWhereClauses, extraParams);
            }

            var effectiveWhereSql = string.Join(" AND ", extraWhereClauses);

            // 1. Total matching source rows
            long totalSourceRows;
            await using (var cntCmd = ctx.Connection.CreateCommand())
            {
                cntCmd.CommandText = $"SELECT COUNT_BIG(1) FROM {ctx.SourceExpression} WHERE {effectiveWhereSql};";
                cntCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(cntCmd, extraParams);
                totalSourceRows = Convert.ToInt64(await cntCmd.ExecuteScalarAsync(ct));
            }

            if (totalSourceRows == 0)
            {
                return Result.Success(new PivotGroupedDataPayloadDto { TotalSourceRowCount = 0 });
            }

            // 2. Resolve Dimension Expressions
            var rowDims = request.RowFields ?? new List<PivotDimensionSpecDto>();
            var colDims = request.ColumnFields ?? new List<PivotDimensionSpecDto>();
            var valSpecs = request.ValueFields ?? new List<PivotValueSpecDto>();

            var rowExprs = new List<(string ExprSql, CustomDatasetColumnDto Col, string? Granularity, bool IsNativeDate)>();
            foreach (var rd in rowDims)
            {
                if (!ctx.ValidByField.TryGetValue(rd.FieldName, out var col))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون سطر «{rd.FieldName}» در گزارش معتبر نیست.");
                var (exprSql, isNativeDate) = BuildSqlPivotDimensionExpr(col, rd.DateGranularity, ctx.SqlTypesByColumn);
                rowExprs.Add((exprSql, col, rd.DateGranularity, isNativeDate));
            }

            var colExprs = new List<(string ExprSql, CustomDatasetColumnDto Col, string? Granularity, bool IsNativeDate)>();
            foreach (var cd in colDims)
            {
                if (!ctx.ValidByField.TryGetValue(cd.FieldName, out var col))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون ماتریس «{cd.FieldName}» در گزارش معتبر نیست.");
                var (exprSql, isNativeDate) = BuildSqlPivotDimensionExpr(col, cd.DateGranularity, ctx.SqlTypesByColumn);
                colExprs.Add((exprSql, col, cd.DateGranularity, isNativeDate));
            }

            // 3. Build Measure Select Expressions
            var metricSelects = new List<string>();
            var hasCountDistinct = false;
            var hasNativeDateBucketing = rowExprs.Any(r => r.IsNativeDate) || colExprs.Any(c => c.IsNativeDate);

            for (int i = 0; i < valSpecs.Count; i++)
            {
                var vs = valSpecs[i];
                var mKey = PivotMatrixBuilder.GetMeasureKey(i);
                var agg = vs.Aggregation.ToLowerInvariant();

                if (vs.FieldName.Equals(PivotMatrixBuilder.RowCountFieldName, StringComparison.OrdinalIgnoreCase))
                {
                    metricSelects.Add($"COUNT_BIG(1) AS {QuoteIdentifier(mKey)}");
                    continue;
                }

                if (!ctx.ValidByField.TryGetValue(vs.FieldName, out var mCol))
                    return Result.Failure<PivotGroupedDataPayloadDto>($"ستون مقدار «{vs.FieldName}» در گزارش معتبر نیست.");

                var qM = QuoteIdentifier(mCol.OriginalHeader);
                switch (agg)
                {
                    case "count":
                        metricSelects.Add($"COUNT(NULLIF(LTRIM(RTRIM(CAST({qM} AS NVARCHAR(500)))), N'')) AS {QuoteIdentifier(mKey)}");
                        break;
                    case "countdistinct":
                        hasCountDistinct = true;
                        metricSelects.Add($"COUNT(DISTINCT NULLIF(LTRIM(RTRIM(CAST({qM} AS NVARCHAR(500)))), N'')) AS {QuoteIdentifier(mKey)}");
                        break;
                    case "sum":
                        metricSelects.Add($"COALESCE(SUM(TRY_CAST({qM} AS DECIMAL(38,4))), 0) AS {QuoteIdentifier(mKey)}");
                        break;
                    case "average":
                        metricSelects.Add($"COALESCE(SUM(TRY_CAST({qM} AS DECIMAL(38,4))), 0) AS {QuoteIdentifier(mKey + "_sum")}");
                        metricSelects.Add($"COUNT(TRY_CAST({qM} AS DECIMAL(38,4))) AS {QuoteIdentifier(mKey + "_cnt")}");
                        break;
                    case "min":
                        metricSelects.Add($"MIN(TRY_CAST({qM} AS DECIMAL(38,4))) AS {QuoteIdentifier(mKey)}");
                        break;
                    case "max":
                        metricSelects.Add($"MAX(TRY_CAST({qM} AS DECIMAL(38,4))) AS {QuoteIdentifier(mKey)}");
                        break;
                    default:
                        metricSelects.Add($"COUNT_BIG(1) AS {QuoteIdentifier(mKey)}");
                        break;
                }
            }

            // 4. Execute Main Detail Grouped Query
            var allDimExprs = rowExprs.Select((r, idx) => $"{r.ExprSql} AS r_{idx}")
                .Concat(colExprs.Select((c, idx) => $"{c.ExprSql} AS c_{idx}"))
                .ToList();
            var groupByList = rowExprs.Select(r => r.ExprSql).Concat(colExprs.Select(c => c.ExprSql)).ToList();

            var detailSql = $@"
                SELECT TOP (25000)
                    {string.Join(", ", allDimExprs)},
                    COUNT_BIG(1) AS _rec_cnt,
                    {string.Join(", ", metricSelects)}
                FROM {ctx.SourceExpression}
                WHERE {effectiveWhereSql}
                GROUP BY {string.Join(", ", groupByList)};";

            var payload = new PivotGroupedDataPayloadDto
            {
                TotalSourceRowCount = totalSourceRows
            };

            await using (var cmd = ctx.Connection.CreateCommand())
            {
                cmd.CommandText = detailSql;
                cmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(cmd, extraParams);

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    int colOffset = 0;
                    var rKeys = new List<string>(rowExprs.Count);
                    for (int i = 0; i < rowExprs.Count; i++)
                    {
                        var raw = reader.IsDBNull(colOffset) ? null : reader.GetValue(colOffset);
                        rKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, rowExprs[i].Col.DataType, rowExprs[i].Granularity));
                        colOffset++;
                    }

                    var cKeys = new List<string>(colExprs.Count);
                    for (int i = 0; i < colExprs.Count; i++)
                    {
                        var raw = reader.IsDBNull(colOffset) ? null : reader.GetValue(colOffset);
                        cKeys.Add(PivotMatrixBuilder.NormalizeDimensionKey(raw, colExprs[i].Col.DataType, colExprs[i].Granularity));
                        colOffset++;
                    }

                    var recCount = reader.IsDBNull(colOffset) ? 0L : Convert.ToInt64(reader.GetValue(colOffset));
                    colOffset++;

                    var metrics = ReadSqlPivotMetrics(reader, valSpecs, ref colOffset);
                    payload.DetailRows.Add(new PivotGroupedRowInputDto
                    {
                        RowKeys = rKeys,
                        ColumnKeys = cKeys,
                        RecordCount = recCount,
                        Values = metrics
                    });
                }
            }

            // 5. Exact Rollups when CountDistinct is present (and dimensions aren't native SQL DateTime buckets)
            if (hasCountDistinct && !hasNativeDateBucketing)
            {
                // Grand Total Rollup
                await using (var gCmd = ctx.Connection.CreateCommand())
                {
                    gCmd.CommandText = $"SELECT COUNT_BIG(1) AS _rec_cnt, {string.Join(", ", metricSelects)} FROM {ctx.SourceExpression} WHERE {effectiveWhereSql};";
                    gCmd.CommandTimeout = ctx.CommandTimeout;
                    AddParameters(gCmd, extraParams);
                    await using var reader = await gCmd.ExecuteReaderAsync(ct);
                    if (await reader.ReadAsync(ct))
                    {
                        int offset = 1;
                        var mDict = ReadSqlPivotMetrics(reader, valSpecs, ref offset);
                        foreach (var (k, v) in mDict)
                            payload.GrandTotalRollups[k] = v.Value;
                    }
                }

                // Column Total Rollups
                if (colExprs.Count > 0 && rowExprs.Count > 0)
                {
                    var colSelects = colExprs.Select((c, idx) => $"{c.ExprSql} AS c_{idx}");
                    var colGroups = colExprs.Select(c => c.ExprSql);
                    await using (var cCmd = ctx.Connection.CreateCommand())
                    {
                        cCmd.CommandText = $"SELECT {string.Join(", ", colSelects)}, COUNT_BIG(1) AS _rec_cnt, {string.Join(", ", metricSelects)} FROM {ctx.SourceExpression} WHERE {effectiveWhereSql} GROUP BY {string.Join(", ", colGroups)};";
                        cCmd.CommandTimeout = ctx.CommandTimeout;
                        AddParameters(cCmd, extraParams);
                        await using var reader = await cCmd.ExecuteReaderAsync(ct);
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
                            offset++; // skip _rec_cnt
                            var mDict = ReadSqlPivotMetrics(reader, valSpecs, ref offset);
                            payload.ColumnTotalRollups[string.Join(PivotMatrixBuilder.KeySeparator, cKeys)] =
                                mDict.ToDictionary(x => x.Key, x => x.Value.Value);
                        }
                    }
                }

                // Row Subtotal & Row Total Rollups
                for (int lvl = 0; lvl < rowExprs.Count; lvl++)
                {
                    if (lvl == rowExprs.Count - 1 && colExprs.Count == 0)
                        continue; // already exact in detail rows

                    var prefixExprs = rowExprs.Take(lvl + 1).ToList();
                    var pSelects = prefixExprs.Select((r, idx) => $"{r.ExprSql} AS r_{idx}");
                    var pGroups = prefixExprs.Select(r => r.ExprSql);

                    await using var rCmd = ctx.Connection.CreateCommand();
                    rCmd.CommandText = $"SELECT {string.Join(", ", pSelects)}, COUNT_BIG(1) AS _rec_cnt, {string.Join(", ", metricSelects)} FROM {ctx.SourceExpression} WHERE {effectiveWhereSql} GROUP BY {string.Join(", ", pGroups)};";
                    rCmd.CommandTimeout = ctx.CommandTimeout;
                    AddParameters(rCmd, extraParams);
                    await using var reader = await rCmd.ExecuteReaderAsync(ct);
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
                        offset++; // skip _rec_cnt
                        var mDict = ReadSqlPivotMetrics(reader, valSpecs, ref offset);
                        payload.RowSubtotalRollups[string.Join(PivotMatrixBuilder.KeySeparator, pKeys)] =
                            mDict.ToDictionary(x => x.Key, x => x.Value.Value);
                    }
                }
            }

            return Result.Success(payload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing SQL Server pivot query for '{ReportCode}'", reportCode);
            return Result.Failure<PivotGroupedDataPayloadDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<List<string>>> GetSqlServerFieldDistinctValuesAsync(
        string reportCode,
        PivotFieldValuesRequestDto request,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var filterParams = request.FilterParameters ?? new ReportFilterParametersDto();
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, filterParams, userAssignedOfficeIds, includeUserFilters: true, ct);
            if (prepResult.IsFailure)
                return Result.Failure<List<string>>(prepResult.Error);

            using var ctx = prepResult.Value!;

            if (!ctx.ValidByField.TryGetValue(request.FieldName, out var col))
                return Result.Failure<List<string>>($"ستون «{request.FieldName}» در گزارش یافت نشد.");

            var qCol = QuoteIdentifier(col.OriginalHeader);
            var limit = Math.Clamp(request.Limit, 1, 500);
            var castExpr = $"LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500))))";
            var emptyCond = $"({qCol} IS NULL OR {castExpr} = N'' OR {castExpr} = N'-')";
            var nonEmptyCond = $"({qCol} IS NOT NULL AND {castExpr} <> N'' AND {castExpr} <> N'-')";
            var extraWhere = new List<string> { ctx.WhereSql, nonEmptyCond };
            var extraParams = new List<(string Name, object Value)>(ctx.Parameters);

            var searchTrimmed = request.SearchTerm?.Trim() ?? string.Empty;
            var hasSearch = !string.IsNullOrEmpty(searchTrimmed);
            if (hasSearch)
            {
                var variants = BuildSearchTermVariants(searchTrimmed);
                var likeClauses = new List<string>(variants.Count);
                for (var vi = 0; vi < variants.Count; vi++)
                {
                    var pName = $"@FieldSearchTerm_{vi}";
                    likeClauses.Add($"CAST({qCol} AS NVARCHAR(500)) LIKE {pName}");
                    extraParams.Add((pName, $"%{variants[vi]}%"));
                }
                extraWhere.Add($"({string.Join(" OR ", likeClauses)})");
            }

            var values = new List<string>();

            // Include (خالی) when NULL/empty/'-' rows exist in the scoped dataset
            var emptyLabelMatchesSearch = !hasSearch || PivotMatrixBuilder.EmptyLabel.Contains(searchTrimmed, StringComparison.OrdinalIgnoreCase);
            if (emptyLabelMatchesSearch)
            {
                await using var emptyCmd = ctx.Connection.CreateCommand();
                emptyCmd.CommandText = $@"
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM {ctx.SourceExpression}
                        WHERE {ctx.WhereSql} AND {emptyCond}
                    ) THEN 1 ELSE 0 END;";
                emptyCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(emptyCmd, ctx.Parameters);
                var hasEmptyObj = await emptyCmd.ExecuteScalarAsync(ct);
                if (hasEmptyObj != null && Convert.ToInt32(hasEmptyObj) == 1)
                {
                    values.Add(PivotMatrixBuilder.EmptyLabel);
                }
            }

            var remainingLimit = Math.Max(1, limit - values.Count);
            await using var cmd = ctx.Connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT DISTINCT TOP ({remainingLimit}) {castExpr} AS Val
                FROM {ctx.SourceExpression}
                WHERE {string.Join(" AND ", extraWhere)}
                ORDER BY Val ASC;";
            cmd.CommandTimeout = ctx.CommandTimeout;
            AddParameters(cmd, extraParams);

            await using var reader = await cmd.ExecuteReaderAsync(ct);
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
            _logger.LogError(ex, "Error fetching distinct field values for SQL Server report '{ReportCode}', field '{Field}'", reportCode, request.FieldName);
            return Result.Failure<List<string>>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<TaxpayerDirectoryResultDto>> QuerySqlServerDrilldownDirectoryAsync(
        string reportCode,
        TaxpayerDirectoryQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, new ReportFilterParametersDto(), userAssignedOfficeIds, includeUserFilters: false, ct);
            if (prepResult.IsFailure)
                return Result.Failure<TaxpayerDirectoryResultDto>(prepResult.Error);

            using var ctx = prepResult.Value!;
            var colByField = ctx.ActiveColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            string? ColHeader(string? fieldName) =>
                !string.IsNullOrWhiteSpace(fieldName) && colByField.TryGetValue(fieldName, out var col)
                    ? col.OriginalHeader
                    : null;

            var tinCol = ColHeader(resolvedConfig.TinField);
            var nameCol = ColHeader(resolvedConfig.TaxpayerNameField);
            var officeCol = ColHeader(resolvedConfig.OfficeField);
            var statusCol = ColHeader(resolvedConfig.StatusField);
            var principalCol = ColHeader(resolvedConfig.PrincipalBalanceField);
            var totalBalCol = ColHeader(resolvedConfig.TotalBalanceField);

            var tinExpr = tinCol != null ? BuildSqlServerNormExpr(tinCol, "بدون-تین") : "N'بدون-تین'";
            var nameExpr = nameCol != null ? BuildSqlServerNormExpr(nameCol, "بدون نام") : "N'بدون نام'";
            var officeExpr = officeCol != null ? BuildSqlServerNormExpr(officeCol, "-") : "N'-'";
            var principalExpr = principalCol != null ? $"TRY_CAST({QuoteIdentifier(principalCol)} AS DECIMAL(38,4))" : "CAST(0 AS DECIMAL(38,4))";
            var totalBalExpr = totalBalCol != null ? $"TRY_CAST({QuoteIdentifier(totalBalCol)} AS DECIMAL(38,4))" : "CAST(0 AS DECIMAL(38,4))";

            var (groupACond, kwParams) = BuildSqlServerGroupAPredicate(statusCol, resolvedConfig.GroupAStatusKeywords, "kw_dir");

            // 1. Overall stats across base-filtered + office-scoped dataset
            var stats = new TaxpayerDrilldownStatsDto
            {
                GroupALabel = resolvedConfig.GroupALabel,
                GroupBLabel = resolvedConfig.GroupBLabel
            };

            await using (var statsCmd = ctx.Connection.CreateCommand())
            {
                statsCmd.CommandText = $@"
                    SELECT
                        COUNT_BIG(1),
                        COUNT(DISTINCT NULLIF({tinExpr}, N'بدون-تین')),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END),
                        COALESCE(SUM({principalExpr}), 0),
                        COALESCE(SUM({totalBalExpr}), 0)
                    FROM {ctx.SourceExpression}
                    WHERE {ctx.WhereSql};";
                statsCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(statsCmd, ctx.Parameters);
                AddParameters(statsCmd, kwParams);

                await using var rdr = await statsCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    stats.TotalCases = Convert.ToInt32(rdr.GetValue(0));
                    stats.UniqueTaxpayers = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                    stats.GroupACount = rdr.IsDBNull(2) ? 0 : Convert.ToInt32(rdr.GetValue(2));
                    stats.GroupBCount = Math.Max(0, stats.TotalCases - stats.GroupACount);
                    stats.TotalPrincipalBalance = rdr.IsDBNull(3) ? 0m : Convert.ToDecimal(rdr.GetValue(3));
                    stats.TotalBalanceWithOrder = rdr.IsDBNull(4) ? 0m : Convert.ToDecimal(rdr.GetValue(4));
                }
            }

            // 2. Available offices
            var availableOffices = officeCol != null
                ? await GetSqlServerDistinctColumnValuesAsync(ctx, officeCol, ct)
                : new List<string>();

            // 3. Directory WHERE filters
            var dirWhereParts = new List<string> { ctx.WhereSql };
            var dirParams = new List<(string Name, object Value)>(ctx.Parameters);
            dirParams.AddRange(kwParams);

            if (!string.IsNullOrWhiteSpace(request.OfficeFilter) && officeCol != null)
            {
                dirWhereParts.Add($"{officeExpr} = @DirOffice");
                dirParams.Add(("@DirOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter)));
            }

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var q = $"%{TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm)}%";
                dirWhereParts.Add($"({officeExpr} LIKE @DirSearch OR {nameExpr} LIKE @DirSearch OR {tinExpr} LIKE @DirSearch)");
                dirParams.Add(("@DirSearch", q));
            }

            var dirWhereSql = string.Join(" AND ", dirWhereParts);

            // 4. Grouped total count
            int totalGroupedCount;
            await using (var cntCmd = ctx.Connection.CreateCommand())
            {
                cntCmd.CommandText = $@"
                    SELECT COUNT_BIG(1)
                    FROM (
                        SELECT 1 AS X
                        FROM {ctx.SourceExpression}
                        WHERE {dirWhereSql}
                        GROUP BY {tinExpr}, {officeExpr}
                    ) AS G;";
                cntCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(cntCmd, dirParams);
                totalGroupedCount = Convert.ToInt32(await cntCmd.ExecuteScalarAsync(ct));
            }

            // 5. Paged grouped rows
            var page = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, 500);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalGroupedCount / (double)pageSize));
            if (page > totalPages) page = totalPages;
            var offset = (page - 1) * pageSize;

            var dirSortSql = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => $"TaxpayerName {(request.SortDescending ? "DESC" : "ASC")}",
                "office" => $"Office {(request.SortDescending ? "DESC" : "ASC")}",
                "tin" => $"Tin {(request.SortDescending ? "DESC" : "ASC")}",
                "groupa" => $"GroupACount {(request.SortDescending ? "DESC" : "ASC")}",
                "groupb" => $"(COUNT_BIG(1) - SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END)) {(request.SortDescending ? "DESC" : "ASC")}",
                _ => $"TotalCount {(request.SortDescending ? "DESC" : "ASC")}, TaxpayerName ASC"
            };

            var items = new List<TaxpayerDirectoryItemDto>();
            await using (var dataCmd = ctx.Connection.CreateCommand())
            {
                dataCmd.CommandText = $@"
                    SELECT
                        {officeExpr} AS Office,
                        MAX({nameExpr}) AS TaxpayerName,
                        {tinExpr} AS Tin,
                        COUNT_BIG(1) AS TotalCount,
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END) AS GroupACount,
                        COALESCE(SUM({principalExpr}), 0) AS PrincipalBalanceSum,
                        COALESCE(SUM({totalBalExpr}), 0) AS TotalBalanceSum
                    FROM {ctx.SourceExpression}
                    WHERE {dirWhereSql}
                    GROUP BY {tinExpr}, {officeExpr}
                    ORDER BY {dirSortSql}
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";
                dataCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(dataCmd, dirParams);
                dataCmd.Parameters.Add(new SqlParameter("@Offset", offset));
                dataCmd.Parameters.Add(new SqlParameter("@PageSize", pageSize));

                await using var rdr = await dataCmd.ExecuteReaderAsync(ct);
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
                ResolvedConfig = resolvedConfig
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQL Server drill-down directory for '{ReportCode}'", reportCode);
            return Result.Failure<TaxpayerDirectoryResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<TaxpayerSummaryResultDto>> QuerySqlServerDrilldownSummaryAsync(
        string reportCode,
        TaxpayerSummaryQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, new ReportFilterParametersDto(), userAssignedOfficeIds, includeUserFilters: false, ct);
            if (prepResult.IsFailure)
                return Result.Failure<TaxpayerSummaryResultDto>(prepResult.Error);

            using var ctx = prepResult.Value!;
            var colByField = ctx.ActiveColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            string? ColHeader(string? fieldName) =>
                !string.IsNullOrWhiteSpace(fieldName) && colByField.TryGetValue(fieldName, out var col)
                    ? col.OriginalHeader
                    : null;

            var tinCol = ColHeader(resolvedConfig.TinField);
            var nameCol = ColHeader(resolvedConfig.TaxpayerNameField);
            var officeCol = ColHeader(resolvedConfig.OfficeField);
            var sourceCol = ColHeader(resolvedConfig.TaxSourceField);
            var yearCol = ColHeader(resolvedConfig.FiscalYearField);
            var statusCol = ColHeader(resolvedConfig.StatusField);
            var principalCol = ColHeader(resolvedConfig.PrincipalBalanceField);
            var totalBalCol = ColHeader(resolvedConfig.TotalBalanceField);

            var tinExpr = tinCol != null ? BuildSqlServerNormExpr(tinCol, "بدون-تین") : "N'بدون-تین'";
            var nameExpr = nameCol != null ? BuildSqlServerNormExpr(nameCol, "بدون نام") : "N'بدون نام'";
            var officeExpr = officeCol != null ? BuildSqlServerNormExpr(officeCol, "-") : "N'-'";
            var sourceExpr = sourceCol != null ? BuildSqlServerNormExpr(sourceCol, "") : "N''";
            var yearExpr = yearCol != null ? BuildSqlServerNormExpr(yearCol, "") : "N''";
            var statusExpr = statusCol != null ? BuildSqlServerNormExpr(statusCol, "") : "N''";
            var principalExpr = principalCol != null ? $"TRY_CAST({QuoteIdentifier(principalCol)} AS DECIMAL(38,4))" : "CAST(0 AS DECIMAL(38,4))";
            var totalBalExpr = totalBalCol != null ? $"TRY_CAST({QuoteIdentifier(totalBalCol)} AS DECIMAL(38,4))" : "CAST(0 AS DECIMAL(38,4))";

            var (groupACond, kwParams) = BuildSqlServerGroupAPredicate(statusCol, resolvedConfig.GroupAStatusKeywords, "kw_sum");

            // 1. Taxpayer banner if scoped to SelectedTin
            TaxpayerBannerDto? banner = null;
            if (!string.IsNullOrWhiteSpace(request.SelectedTin) && tinCol != null)
            {
                await using var bCmd = ctx.Connection.CreateCommand();
                bCmd.CommandText = $@"
                    SELECT
                        MAX({nameExpr}),
                        MAX({officeExpr}),
                        COUNT_BIG(1),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END)
                    FROM {ctx.SourceExpression}
                    WHERE {ctx.WhereSql} AND {tinExpr} = @BannerTin;";
                bCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(bCmd, ctx.Parameters);
                AddParameters(bCmd, kwParams);
                bCmd.Parameters.Add(new SqlParameter("@BannerTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin)));

                await using var rdr = await bCmd.ExecuteReaderAsync(ct);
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
                Offices = officeCol != null ? await GetSqlServerDistinctColumnValuesAsync(ctx, officeCol, ct) : new List<string>(),
                TaxSources = sourceCol != null ? await GetSqlServerDistinctColumnValuesAsync(ctx, sourceCol, ct) : new List<string>(),
                FiscalYears = (yearCol != null ? await GetSqlServerDistinctColumnValuesAsync(ctx, yearCol, ct) : new List<string>()).OrderByDescending(y => y).ToList(),
                Statuses = statusCol != null ? await GetSqlServerDistinctColumnValuesAsync(ctx, statusCol, ct) : new List<string>()
            };

            // 3. Summary WHERE clause
            var sumWhereParts = new List<string> { ctx.WhereSql };
            var sumParams = new List<(string Name, object Value)>(ctx.Parameters);
            sumParams.AddRange(kwParams);

            if (!string.IsNullOrWhiteSpace(request.SelectedTin) && tinCol != null)
            {
                sumWhereParts.Add($"{tinExpr} = @SelTin");
                sumParams.Add(("@SelTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.SelectedTin)));
            }
            if (!string.IsNullOrWhiteSpace(request.OfficeFilter) && officeCol != null)
            {
                sumWhereParts.Add($"{officeExpr} = @SumOffice");
                sumParams.Add(("@SumOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.OfficeFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.TaxSourceFilter) && sourceCol != null)
            {
                sumWhereParts.Add($"{sourceExpr} = @SumSource");
                sumParams.Add(("@SumSource", TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSourceFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.FiscalYearFilter) && yearCol != null)
            {
                sumWhereParts.Add($"{yearExpr} = @SumYear");
                sumParams.Add(("@SumYear", TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYearFilter)));
            }
            if (!string.IsNullOrWhiteSpace(request.StatusFilter) && statusCol != null)
            {
                if (request.StatusFilter == "__GROUP_A__")
                {
                    sumWhereParts.Add($"({groupACond})");
                }
                else if (request.StatusFilter == "__GROUP_B__")
                {
                    sumWhereParts.Add($"NOT ({groupACond})");
                }
                else
                {
                    sumWhereParts.Add($"{statusExpr} = @SumStatus");
                    sumParams.Add(("@SumStatus", TaxpayerDrilldownFieldResolver.NormalizePersian(request.StatusFilter)));
                }
            }

            var summaryColumnObjects = resolvedConfig.SummaryColumns
                .Where(f => colByField.ContainsKey(f))
                .Select(f => colByField[f])
                .ToList();
            if (summaryColumnObjects.Count == 0)
                summaryColumnObjects = ctx.ActiveColumns.Where(c => c.IsVisible).Take(10).ToList();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var q = $"%{TaxpayerDrilldownFieldResolver.NormalizePersian(request.SearchTerm)}%";
                var searchExprs = summaryColumnObjects
                    .Take(12)
                    .Select(c => $"{BuildSqlServerNormExpr(c.OriginalHeader, "")} LIKE @SumSearch")
                    .ToList();
                if (searchExprs.Count > 0)
                {
                    sumWhereParts.Add($"({string.Join(" OR ", searchExprs)})");
                    sumParams.Add(("@SumSearch", q));
                }
            }

            var sumWhereSql = string.Join(" AND ", sumWhereParts);

            // 4. Stats for filtered summary
            var stats = new TaxpayerDrilldownStatsDto
            {
                GroupALabel = resolvedConfig.GroupALabel,
                GroupBLabel = resolvedConfig.GroupBLabel
            };

            await using (var sCmd = ctx.Connection.CreateCommand())
            {
                sCmd.CommandText = $@"
                    SELECT
                        COUNT_BIG(1),
                        COUNT(DISTINCT NULLIF({tinExpr}, N'بدون-تین')),
                        SUM(CASE WHEN {groupACond} THEN 1 ELSE 0 END),
                        COALESCE(SUM({principalExpr}), 0),
                        COALESCE(SUM({totalBalExpr}), 0)
                    FROM {ctx.SourceExpression}
                    WHERE {sumWhereSql};";
                sCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(sCmd, sumParams);

                await using var rdr = await sCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    stats.TotalCases = Convert.ToInt32(rdr.GetValue(0));
                    stats.UniqueTaxpayers = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                    stats.GroupACount = rdr.IsDBNull(2) ? 0 : Convert.ToInt32(rdr.GetValue(2));
                    stats.GroupBCount = Math.Max(0, stats.TotalCases - stats.GroupACount);
                    stats.TotalPrincipalBalance = rdr.IsDBNull(3) ? 0m : Convert.ToDecimal(rdr.GetValue(3));
                    stats.TotalBalanceWithOrder = rdr.IsDBNull(4) ? 0m : Convert.ToDecimal(rdr.GetValue(4));
                }
            }

            // 5. Paged rows
            var page = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, 500);
            var totalPages = Math.Max(1, (int)Math.Ceiling(stats.TotalCases / (double)pageSize));
            if (page > totalPages) page = totalPages;
            var offset = (page - 1) * pageSize;

            string sortSql = "(SELECT NULL)";
            if (!string.IsNullOrWhiteSpace(request.SortBy) && ctx.ValidByField.TryGetValue(request.SortBy, out var sortCol))
            {
                sortSql = $"{QuoteIdentifier(sortCol.OriginalHeader)} {(request.SortDescending ? "DESC" : "ASC")}";
            }
            else if (!string.IsNullOrWhiteSpace(ctx.Config.DefaultSortField) && ctx.ValidByField.TryGetValue(ctx.Config.DefaultSortField, out var defSortCol))
            {
                sortSql = $"{QuoteIdentifier(defSortCol.OriginalHeader)} {(ctx.Config.DefaultSortDescending ? "DESC" : "ASC")}";
            }

            var selectCols = string.Join(", ", summaryColumnObjects.Select(c => $"{QuoteIdentifier(c.OriginalHeader)} AS {QuoteIdentifier(c.FieldName)}"));
            var rows = new List<Dictionary<string, object?>>();

            await using (var dCmd = ctx.Connection.CreateCommand())
            {
                dCmd.CommandText = $@"
                    SELECT {selectCols}
                    FROM {ctx.SourceExpression}
                    WHERE {sumWhereSql}
                    ORDER BY {sortSql}
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";
                dCmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(dCmd, sumParams);
                dCmd.Parameters.Add(new SqlParameter("@Offset", offset));
                dCmd.Parameters.Add(new SqlParameter("@PageSize", pageSize));

                await using var rdr = await dCmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < summaryColumnObjects.Count; i++)
                    {
                        var col = summaryColumnObjects[i];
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
                Columns = TaxpayerDrilldownFieldResolver.ToColumnMetadataList(ctx.ActiveColumns, summaryColumnObjects.Select(c => c.FieldName).ToList()),
                Rows = rows,
                TotalCount = stats.TotalCases,
                PageNumber = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                FilterOptions = filterOptions,
                ResolvedConfig = resolvedConfig
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQL Server drill-down summary for '{ReportCode}'", reportCode);
            return Result.Failure<TaxpayerSummaryResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<TaxpayerDetailResultDto>> QuerySqlServerDrilldownDetailsAsync(
        string reportCode,
        TaxpayerDetailQueryRequestDto request,
        TaxpayerDrilldownConfigDto resolvedConfig,
        List<CustomDatasetColumnDto> allColumns,
        List<Guid>? userAssignedOfficeIds = null,
        CancellationToken ct = default)
    {
        try
        {
            var prepResult = await PrepareLiveQueryContextAsync(reportCode, new ReportFilterParametersDto(), userAssignedOfficeIds, includeUserFilters: false, ct);
            if (prepResult.IsFailure)
                return Result.Failure<TaxpayerDetailResultDto>(prepResult.Error);

            using var ctx = prepResult.Value!;
            var colByField = ctx.ActiveColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            string? ColHeader(string? fieldName) =>
                !string.IsNullOrWhiteSpace(fieldName) && colByField.TryGetValue(fieldName, out var col)
                    ? col.OriginalHeader
                    : null;

            var tinCol = ColHeader(resolvedConfig.TinField);
            var sourceCol = ColHeader(resolvedConfig.TaxSourceField);
            var yearCol = ColHeader(resolvedConfig.FiscalYearField);
            var officeCol = ColHeader(resolvedConfig.OfficeField);

            var whereParts = new List<string> { ctx.WhereSql };
            var sqlParams = new List<(string Name, object Value)>(ctx.Parameters);

            if (tinCol != null)
            {
                whereParts.Add($"{BuildSqlServerNormExpr(tinCol, "بدون-تین")} = @DetTin");
                sqlParams.Add(("@DetTin", TaxpayerDrilldownFieldResolver.NormalizePersian(request.Tin)));
            }
            if (sourceCol != null && request.TaxSource != null)
            {
                whereParts.Add($"{BuildSqlServerNormExpr(sourceCol, "")} = @DetSource");
                sqlParams.Add(("@DetSource", TaxpayerDrilldownFieldResolver.NormalizePersian(request.TaxSource)));
            }
            if (yearCol != null && request.FiscalYear != null)
            {
                whereParts.Add($"{BuildSqlServerNormExpr(yearCol, "")} = @DetYear");
                sqlParams.Add(("@DetYear", TaxpayerDrilldownFieldResolver.NormalizePersian(request.FiscalYear)));
            }
            if (officeCol != null && !string.IsNullOrWhiteSpace(request.Office) && string.IsNullOrWhiteSpace(request.TaxSource) && string.IsNullOrWhiteSpace(request.FiscalYear))
            {
                whereParts.Add($"{BuildSqlServerNormExpr(officeCol, "-")} = @DetOffice");
                sqlParams.Add(("@DetOffice", TaxpayerDrilldownFieldResolver.NormalizePersian(request.Office)));
            }

            var detailCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in resolvedConfig.GroupAColumns.Concat(resolvedConfig.GroupBColumns))
                if (colByField.ContainsKey(f)) detailCols.Add(f);
            foreach (var f in new[] { resolvedConfig.TinField, resolvedConfig.TaxpayerNameField, resolvedConfig.OfficeField, resolvedConfig.TaxSourceField, resolvedConfig.FiscalYearField, resolvedConfig.StatusField, resolvedConfig.PrincipalBalanceField, resolvedConfig.TotalBalanceField })
                if (!string.IsNullOrWhiteSpace(f) && colByField.ContainsKey(f)) detailCols.Add(f);

            var selectedColObjects = detailCols.Select(f => colByField[f]).ToList();
            if (selectedColObjects.Count == 0)
                selectedColObjects = ctx.ActiveColumns.ToList();

            var selectSql = string.Join(", ", selectedColObjects.Select(c => $"{QuoteIdentifier(c.OriginalHeader)} AS {QuoteIdentifier(c.FieldName)}"));
            var matchedRows = new List<Dictionary<string, object?>>();

            await using (var cmd = ctx.Connection.CreateCommand())
            {
                cmd.CommandText = $@"
                    SELECT TOP (5000) {selectSql}
                    FROM {ctx.SourceExpression}
                    WHERE {string.Join(" AND ", whereParts)};";
                cmd.CommandTimeout = ctx.CommandTimeout;
                AddParameters(cmd, sqlParams);

                await using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < selectedColObjects.Count; i++)
                    {
                        var col = selectedColObjects[i];
                        row[col.FieldName] = rdr.IsDBNull(i)
                            ? null
                            : CustomDatasetFieldHelper.FormatTypedValue(rdr.GetValue(i), col.DataType);
                    }
                    matchedRows.Add(row);
                }
            }

            return Result.Success(TaxpayerDrilldownService.BuildDetailResultFromRows(
                matchedRows,
                ctx.ActiveColumns,
                resolvedConfig,
                request));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQL Server drill-down details for '{ReportCode}'", reportCode);
            return Result.Failure<TaxpayerDetailResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    private static string BuildSqlServerNormExpr(string originalHeader, string defaultVal)
    {
        var q = QuoteIdentifier(originalHeader);
        var clean = $"REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(COALESCE(CAST({q} AS NVARCHAR(400)), N''))), NCHAR(8204), N' '), N'ي', N'ی'), N'ك', N'ک')";
        if (string.IsNullOrEmpty(defaultVal))
            return clean;
        var escapedDef = defaultVal.Replace("'", "''");
        return $"COALESCE(NULLIF({clean}, N''), N'{escapedDef}')";
    }

    private static (string ConditionSql, List<(string Name, object Value)> Params) BuildSqlServerGroupAPredicate(
        string? statusOriginalHeader,
        IReadOnlyList<string> keywords,
        string prefix)
    {
        if (string.IsNullOrWhiteSpace(statusOriginalHeader))
            return ("1=0", new List<(string, object)>());

        var normExpr = BuildSqlServerNormExpr(statusOriginalHeader, "");
        var kwList = (keywords != null && keywords.Count > 0 ? keywords : TaxpayerDrilldownFieldResolver.DefaultGroupAKeywords)
            .Select(TaxpayerDrilldownFieldResolver.NormalizePersian)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (kwList.Count == 0)
            return ("1=0", new List<(string, object)>());

        var parts = new List<string>(kwList.Count);
        var pList = new List<(string, object)>(kwList.Count);
        for (int i = 0; i < kwList.Count; i++)
        {
            var pName = $"@{prefix}_{i}";
            parts.Add($"{normExpr} LIKE {pName}");
            pList.Add((pName, $"%{kwList[i]}%"));
        }
        return ($"({string.Join(" OR ", parts)})", pList);
    }

    private static async Task<List<string>> GetSqlServerDistinctColumnValuesAsync(
        LiveQueryContext ctx,
        string originalHeader,
        CancellationToken ct)
    {
        var normExpr = BuildSqlServerNormExpr(originalHeader, "");
        var list = new List<string>();
        await using var cmd = ctx.Connection.CreateCommand();
        cmd.CommandText = $@"
            SELECT DISTINCT TOP (1000) {normExpr} AS Val
            FROM {ctx.SourceExpression}
            WHERE {ctx.WhereSql} AND {normExpr} <> N''
            ORDER BY Val ASC;";
        cmd.CommandTimeout = ctx.CommandTimeout;
        AddParameters(cmd, ctx.Parameters);

        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            if (!rdr.IsDBNull(0))
            {
                var v = rdr.GetString(0)?.Trim();
                if (!string.IsNullOrWhiteSpace(v))
                    list.Add(v);
            }
        }
        return list;
    }

    #region Row Modification (CRUD) & Permission Evaluation

    public async Task<Result<SqlRowEditCapabilitiesDto>> GetRowEditCapabilitiesAsync(
        string reportCode,
        Guid userId,
        string? userRole,
        CancellationToken ct = default)
    {
        try
        {
            var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
            if (report == null)
                return Result.Failure<SqlRowEditCapabilitiesDto>($"گزارش با کد '{reportCode}' یافت نشد.");

            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
            if (!isAdmin && (!report.IsActive || report.IsExpired || !report.IsRoleAllowed(userRole)))
                return Result.Success(new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = "شما مجوز دسترسی به این گزارش را ندارید." });

            var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
            if (config?.SqlSource == null)
                return Result.Success(new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = "این گزارش از نوع اتصال زنده SQL Server نیست." });

            return Result.Success(EvaluateRowEditPermissions(config, userId, userRole));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error evaluating SQL Server row edit capabilities for '{ReportCode}'", reportCode);
            return Result.Failure<SqlRowEditCapabilitiesDto>($"خطا در بررسی مجوزهای ویرایش سطر: {ex.Message}");
        }
    }

    public async Task<Result<SqlRowMutationResultDto>> UpdateRowAsync(
        string reportCode,
        UpdateSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default)
    {
        try
        {
            var ctxResult = await PrepareWriteContextAsync(reportCode, userId, userRole, userAssignedOfficeIds, "update", ct);
            if (ctxResult.IsFailure)
                return Result.Failure<SqlRowMutationResultDto>(ctxResult.Error);

            using var ctx = ctxResult.Value!;

            var pkWhere = BuildPrimaryKeyWhereClause(request.KeyValues, ctx);
            if (pkWhere.IsFailure)
                return Result.Failure<SqlRowMutationResultDto>(pkWhere.Error);

            var setClauses = new List<string>();
            var writeParams = new List<(string Name, object Value)>();
            var updatedFieldsRaw = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            var affectedColumns = new List<string>();

            int setIdx = 0;
            foreach (var (fieldOrCol, rawVal) in request.Changes)
            {
                var col = ResolveColumn(fieldOrCol, ctx.Config.Columns);
                if (col == null)
                    return Result.Failure<SqlRowMutationResultDto>($"ستون «{fieldOrCol}» در پیکربندی گزارش یافت نشد.");

                if (!col.IsEditable || col.IsIdentity || col.IsComputed || col.IsPrimaryKey || IsReadOnlySqlType(col.SqlDataType))
                    return Result.Failure<SqlRowMutationResultDto>($"ستون «{col.PersianLabel}» قابل ویرایش نیست.");

                if (!ctx.DetailedByColumn.TryGetValue(col.OriginalHeader, out var meta))
                    return Result.Failure<SqlRowMutationResultDto>($"ستون «{col.OriginalHeader}» در جدول پایگاه داده یافت نشد.");

                if (meta.IsIdentity || meta.IsComputed || meta.IsPrimaryKey || IsReadOnlySqlType(meta.DataType))
                    return Result.Failure<SqlRowMutationResultDto>($"ستون «{col.PersianLabel}» در ساختار جدول قفل (Read-Only) است.");

                var converted = ConvertInputToSqlValue(rawVal, meta, col);
                if (converted.IsFailure)
                    return Result.Failure<SqlRowMutationResultDto>(converted.Error);

                if (ctx.OfficeScopeColumn != null &&
                    string.Equals(col.OriginalHeader, ctx.OfficeScopeColumn.OriginalHeader, StringComparison.OrdinalIgnoreCase) &&
                    userAssignedOfficeIds != null)
                {
                    var officeAllowed = await IsOfficeValueAllowedAsync(converted.Value, userAssignedOfficeIds, ct);
                    if (!officeAllowed)
                        return Result.Failure<SqlRowMutationResultDto>("شما مجوز انتقال یا ثبت رکورد برای اداره انتخاب‌شده را ندارید.");
                }

                var pName = $"@set_{setIdx++}";
                setClauses.Add($"{QuoteIdentifier(col.OriginalHeader)} = {pName}");
                writeParams.Add((pName, converted.Value!));
                updatedFieldsRaw[col.OriginalHeader] = converted.Value == DBNull.Value ? null : converted.Value;
                affectedColumns.Add(col.OriginalHeader);
            }

            if (setClauses.Count == 0)
                return Result.Failure<SqlRowMutationResultDto>("هیچ ستون قابل ویرایشی برای تغییر ارسال نشده است.");

            var allWhereClauses = new List<string>(ctx.ScopeWhereClauses);
            allWhereClauses.AddRange(pkWhere.Value.Clauses);
            var combinedWhere = string.Join(" AND ", allWhereClauses);

            var whereParams = new List<(string Name, object Value)>(ctx.ScopeParameters);
            whereParams.AddRange(pkWhere.Value.Params);

            await using var tx = (SqlTransaction)await ctx.Connection.BeginTransactionAsync(ct);
            Dictionary<string, object?> oldRowRaw;
            Dictionary<string, object?> updatedFormattedRow;

            try
            {
                var existingRes = await ReadSingleRowByWhereAsync(ctx, combinedWhere, whereParams, tx, ct);
                if (existingRes.IsFailure)
                {
                    await tx.RollbackAsync(ct);
                    return Result.Failure<SqlRowMutationResultDto>(existingRes.Error);
                }
                oldRowRaw = existingRes.Value.RawRow;

                await using (var updateCmd = ctx.Connection.CreateCommand())
                {
                    updateCmd.Transaction = tx;
                    updateCmd.CommandTimeout = ctx.CommandTimeout;
                    updateCmd.CommandText = $"UPDATE {ctx.TableExpression} SET {string.Join(", ", setClauses)} WHERE {combinedWhere};";
                    AddParameters(updateCmd, writeParams);
                    AddParameters(updateCmd, whereParams);

                    var affected = await updateCmd.ExecuteNonQueryAsync(ct);
                    if (affected != 1)
                    {
                        await tx.RollbackAsync(ct);
                        return Result.Failure<SqlRowMutationResultDto>(
                            affected == 0
                                ? "رکورد مورد نظر یافت نشد یا خارج از محدوده دسترسی شماست."
                                : "به دلیل مطابقت بیش از یک سطر، عملیات لغو شد.");
                    }
                }

                var reloadedRes = await ReadSingleRowByWhereAsync(ctx, combinedWhere, whereParams, tx, ct);
                updatedFormattedRow = reloadedRes.IsSuccess ? reloadedRes.Value.FormattedRow : new Dictionary<string, object?>();

                await tx.CommitAsync(ct);
            }
            catch
            {
                try { await tx.RollbackAsync(ct); } catch { /* ignore rollback error */ }
                throw;
            }

            await RecordSqlRowAuditLogAsync(
                ctx,
                userId,
                username,
                "SqlRowUpdated",
                pkWhere.Value.KeySummary,
                oldRowRaw,
                updatedFieldsRaw,
                string.Join(", ", affectedColumns),
                ipAddress,
                userAgent,
                ct);

            return Result.Success(new SqlRowMutationResultDto
            {
                Success = true,
                Message = "تغییرات سطر با موفقیت در پایگاه داده SQL Server ذخیره شد.",
                Row = updatedFormattedRow,
                AffectedRows = 1
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating SQL Server row for report '{ReportCode}'", reportCode);
            return Result.Failure<SqlRowMutationResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlRowMutationResultDto>> InsertRowAsync(
        string reportCode,
        InsertSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default)
    {
        try
        {
            var ctxResult = await PrepareWriteContextAsync(reportCode, userId, userRole, userAssignedOfficeIds, "insert", ct);
            if (ctxResult.IsFailure)
                return Result.Failure<SqlRowMutationResultDto>(ctxResult.Error);

            using var ctx = ctxResult.Value!;

            var insertCols = new List<string>();
            var insertParamNames = new List<string>();
            var insertParams = new List<(string Name, object Value)>();
            var insertedRaw = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

            int idx = 0;
            foreach (var col in ctx.Config.Columns)
            {
                if (!ctx.DetailedByColumn.TryGetValue(col.OriginalHeader, out var meta))
                    continue;

                if (meta.IsIdentity || meta.IsComputed || IsReadOnlySqlType(meta.DataType))
                    continue;

                var canProvideOnInsert = col.IsEditable || (col.IsPrimaryKey && !meta.IsIdentity);
                var hasSubmitted = TryGetDictionaryValue(request.Values, col.FieldName, col.OriginalHeader, out var rawVal);

                if (!canProvideOnInsert)
                    continue;

                if (!hasSubmitted || IsNullOrBlankInput(rawVal))
                {
                    if (!meta.IsNullable)
                        return Result.Failure<SqlRowMutationResultDto>($"وارد کردن مقدار برای فیلد الزامی «{col.PersianLabel}» ضروری است.");
                    continue;
                }

                var converted = ConvertInputToSqlValue(rawVal, meta, col);
                if (converted.IsFailure)
                    return Result.Failure<SqlRowMutationResultDto>(converted.Error);

                if (ctx.OfficeScopeColumn != null &&
                    string.Equals(col.OriginalHeader, ctx.OfficeScopeColumn.OriginalHeader, StringComparison.OrdinalIgnoreCase) &&
                    userAssignedOfficeIds != null)
                {
                    var officeAllowed = await IsOfficeValueAllowedAsync(converted.Value, userAssignedOfficeIds, ct);
                    if (!officeAllowed)
                        return Result.Failure<SqlRowMutationResultDto>("شما فقط مجاز به ثبت رکورد برای ادارات اختصاص‌یافته به خود هستید.");
                }

                var pName = $"@ins_{idx++}";
                insertCols.Add(QuoteIdentifier(col.OriginalHeader));
                insertParamNames.Add(pName);
                insertParams.Add((pName, converted.Value!));
                insertedRaw[col.OriginalHeader] = converted.Value == DBNull.Value ? null : converted.Value;
            }

            if (ctx.OfficeScopeColumn != null && userAssignedOfficeIds != null &&
                !insertedRaw.ContainsKey(ctx.OfficeScopeColumn.OriginalHeader))
            {
                return Result.Failure<SqlRowMutationResultDto>($"برای ثبت رکورد جدید، مشخص کردن ستون اداره «{ctx.OfficeScopeColumn.PersianLabel}» الزامی است.");
            }

            if (insertCols.Count == 0)
                return Result.Failure<SqlRowMutationResultDto>("هیچ فیلد معتبری برای درج سطر جدید ارسال نشده است.");

            var selectInsertedCols = string.Join(", ", ctx.ActiveColumns.Select(c => $"INSERTED.{QuoteIdentifier(c.OriginalHeader)} AS {QuoteIdentifier(c.FieldName)}"));
            Dictionary<string, object?> formattedRow = new();
            string entityKeyId = "NEW_ROW";

            await using var tx = (SqlTransaction)await ctx.Connection.BeginTransactionAsync(ct);
            try
            {
                await using var cmd = ctx.Connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandTimeout = ctx.CommandTimeout;
                cmd.CommandText = $@"
                    INSERT INTO {ctx.TableExpression} ({string.Join(", ", insertCols)})
                    OUTPUT {selectInsertedCols}
                    VALUES ({string.Join(", ", insertParamNames)});";
                AddParameters(cmd, insertParams);

                await using (var reader = await cmd.ExecuteReaderAsync(ct))
                {
                    if (await reader.ReadAsync(ct))
                    {
                        var pkParts = new List<string>();
                        for (int i = 0; i < ctx.ActiveColumns.Count; i++)
                        {
                            var col = ctx.ActiveColumns[i];
                            var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                            formattedRow[col.FieldName] = val == null ? null : CustomDatasetFieldHelper.FormatTypedValue(val, col.DataType);
                            if (col.IsPrimaryKey)
                                pkParts.Add($"{col.OriginalHeader}={val}");
                        }
                        if (pkParts.Count > 0)
                            entityKeyId = string.Join(";", pkParts);
                    }
                }

                await tx.CommitAsync(ct);
            }
            catch
            {
                try { await tx.RollbackAsync(ct); } catch { /* ignore */ }
                throw;
            }

            await RecordSqlRowAuditLogAsync(
                ctx,
                userId,
                username,
                "SqlRowInserted",
                entityKeyId,
                null,
                insertedRaw,
                string.Join(", ", insertedRaw.Keys),
                ipAddress,
                userAgent,
                ct);

            return Result.Success(new SqlRowMutationResultDto
            {
                Success = true,
                Message = "سطر جدید با موفقیت در جدول SQL Server ثبت گردید.",
                Row = formattedRow,
                AffectedRows = 1
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting SQL Server row for report '{ReportCode}'", reportCode);
            return Result.Failure<SqlRowMutationResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlRowMutationResultDto>> DeleteRowAsync(
        string reportCode,
        DeleteSqlRowRequestDto request,
        Guid userId,
        string username,
        string? userRole,
        List<Guid>? userAssignedOfficeIds = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken ct = default)
    {
        try
        {
            var ctxResult = await PrepareWriteContextAsync(reportCode, userId, userRole, userAssignedOfficeIds, "delete", ct);
            if (ctxResult.IsFailure)
                return Result.Failure<SqlRowMutationResultDto>(ctxResult.Error);

            using var ctx = ctxResult.Value!;

            var pkWhere = BuildPrimaryKeyWhereClause(request.KeyValues, ctx);
            if (pkWhere.IsFailure)
                return Result.Failure<SqlRowMutationResultDto>(pkWhere.Error);

            var allWhereClauses = new List<string>(ctx.ScopeWhereClauses);
            allWhereClauses.AddRange(pkWhere.Value.Clauses);
            var combinedWhere = string.Join(" AND ", allWhereClauses);

            var whereParams = new List<(string Name, object Value)>(ctx.ScopeParameters);
            whereParams.AddRange(pkWhere.Value.Params);

            Dictionary<string, object?> oldRowRaw;
            await using var tx = (SqlTransaction)await ctx.Connection.BeginTransactionAsync(ct);
            try
            {
                var existingRes = await ReadSingleRowByWhereAsync(ctx, combinedWhere, whereParams, tx, ct);
                if (existingRes.IsFailure)
                {
                    await tx.RollbackAsync(ct);
                    return Result.Failure<SqlRowMutationResultDto>(existingRes.Error);
                }
                oldRowRaw = existingRes.Value.RawRow;

                await using var delCmd = ctx.Connection.CreateCommand();
                delCmd.Transaction = tx;
                delCmd.CommandTimeout = ctx.CommandTimeout;
                delCmd.CommandText = $"DELETE FROM {ctx.TableExpression} WHERE {combinedWhere};";
                AddParameters(delCmd, whereParams);

                var affected = await delCmd.ExecuteNonQueryAsync(ct);
                if (affected != 1)
                {
                    await tx.RollbackAsync(ct);
                    return Result.Failure<SqlRowMutationResultDto>(
                        affected == 0
                            ? "رکورد مورد نظر یافت نشد یا خارج از محدوده دسترسی شماست."
                            : "به دلیل مطابقت بیش از یک سطر، عملیات حذف لغو شد.");
                }

                await tx.CommitAsync(ct);
            }
            catch
            {
                try { await tx.RollbackAsync(ct); } catch { /* ignore */ }
                throw;
            }

            await RecordSqlRowAuditLogAsync(
                ctx,
                userId,
                username,
                "SqlRowDeleted",
                pkWhere.Value.KeySummary,
                oldRowRaw,
                null,
                string.Join(", ", ctx.PrimaryKeyColumns.Select(p => p.OriginalHeader)),
                ipAddress,
                userAgent,
                ct);

            return Result.Success(new SqlRowMutationResultDto
            {
                Success = true,
                Message = "سطر مورد نظر با موفقیت از پایگاه داده SQL Server حذف شد.",
                AffectedRows = 1
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting SQL Server row for report '{ReportCode}'", reportCode);
            return Result.Failure<SqlRowMutationResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<(List<string> Columns, List<Dictionary<string, object?>> Rows)>> ExecuteReadOnlyRawQueryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        string? filterColumn,
        string? filterValue,
        int maxRows = 10000,
        CancellationToken ct = default)
    {
        try
        {
            var connResult = await OpenValidatedConnectionAsync(connectionId, ct);
            if (connResult.IsFailure)
                return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(connResult.Error);

            await using var conn = connResult.Value!;
            var isCustomQuery = string.Equals(queryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);

            string sourceExpr;
            List<string> availableCols;

            if (isCustomQuery)
            {
                var queryValidation = ValidateReadOnlySelectQuery(customSqlQuery);
                if (queryValidation.IsFailure)
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(queryValidation.Error);

                sourceExpr = WrapCustomQueryAsSubquery(queryValidation.Value!);
                var sqlCols = await GetCustomQueryColumnsAsync(conn, sourceExpr, ct);
                availableCols = sqlCols.Select(c => c.ColumnName).ToList();
            }
            else
            {
                var validatedType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
                if (validatedType == null)
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>($"جدول یا نمای [{schemaName}].[{objectName}] در پایگاه داده یافت نشد.");

                sourceExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
                var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
                availableCols = detailedCols.Select(c => c.ColumnName).ToList();
            }

            if (availableCols.Count == 0)
                return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>("هیچ ستونی در منبع SQL Server انتخاب‌شده یافت نشد.");

            const int SafetyCeiling = 1_000_000;
            var hasExplicitLimit = maxRows > 0;
            var limit = hasExplicitLimit ? Math.Clamp(maxRows, 1, 500_000) : SafetyCeiling;
            var whereSql = string.Empty;
            var matchedFilterCol = !string.IsNullOrWhiteSpace(filterColumn)
                ? availableCols.FirstOrDefault(c => string.Equals(c, filterColumn.Trim(), StringComparison.OrdinalIgnoreCase))
                : null;

            if (!string.IsNullOrWhiteSpace(filterColumn) && matchedFilterCol == null)
                return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>($"ستون فیلتر «{filterColumn}» در جدول یا کوئری یافت نشد.");

            if (matchedFilterCol != null && !string.IsNullOrWhiteSpace(filterValue))
            {
                whereSql = $" WHERE LTRIM(RTRIM(CAST({QuoteIdentifier(matchedFilterCol)} AS NVARCHAR(500)))) = @filterVal";
            }

            var rows = new List<Dictionary<string, object?>>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = hasExplicitLimit
                ? $"SELECT TOP ({limit}) * FROM {sourceExpr}{whereSql};"
                : $"SELECT * FROM {sourceExpr}{whereSql};";
            cmd.CommandTimeout = 180;
            if (!string.IsNullOrEmpty(whereSql))
            {
                cmd.Parameters.AddWithValue("@filterVal", filterValue!.Trim());
            }

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (rows.Count >= limit) break;
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }
                rows.Add(row);
            }

            return Result.Success((availableCols, rows));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing read-only SQL Server raw query for connection '{ConnectionId}'", connectionId);
            return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<(List<string> Columns, List<Dictionary<string, object?>> Rows)>> ExecuteReadOnlyMultiFilterQueryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        string? filterColumn,
        List<string>? filterValues,
        int maxRows = 50000,
        CancellationToken ct = default)
    {
        try
        {
            var connResult = await OpenValidatedConnectionAsync(connectionId, ct);
            if (connResult.IsFailure)
                return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(connResult.Error);

            await using var conn = connResult.Value!;
            var isCustomQuery = string.Equals(queryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);

            string sourceExpr;
            List<string> availableCols;

            if (isCustomQuery)
            {
                var queryValidation = ValidateReadOnlySelectQuery(customSqlQuery);
                if (queryValidation.IsFailure)
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(queryValidation.Error);

                sourceExpr = WrapCustomQueryAsSubquery(queryValidation.Value!);
                var sqlCols = await GetCustomQueryColumnsAsync(conn, sourceExpr, ct);
                availableCols = sqlCols.Select(c => c.ColumnName).ToList();
            }
            else
            {
                var validatedType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
                if (validatedType == null)
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>($"جدول یا نمای [{schemaName}].[{objectName}] در پایگاه داده یافت نشد.");

                sourceExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
                var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
                availableCols = detailedCols.Select(c => c.ColumnName).ToList();
            }

            if (availableCols.Count == 0)
                return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>("هیچ ستونی در منبع SQL Server انتخاب‌شده یافت نشد.");

            const int SafetyCeiling = 1_000_000;
            var hasExplicitLimit = maxRows > 0;
            var limit = hasExplicitLimit ? Math.Clamp(maxRows, 1, 500_000) : SafetyCeiling;
            var cleanVals = (filterValues ?? new List<string>())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var rows = new List<Dictionary<string, object?>>();

            if (cleanVals.Count == 0)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = hasExplicitLimit
                    ? $"SELECT TOP ({limit}) * FROM {sourceExpr};"
                    : $"SELECT * FROM {sourceExpr};";
                cmd.CommandTimeout = 180;

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    if (rows.Count >= limit) break;
                    var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }
                    rows.Add(row);
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(filterColumn))
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>("ستون فیلتر برای دریافت شناسه‌های ملی انتخاب‌شده مشخص نشده است.");

                var matchedCol = availableCols.FirstOrDefault(c => string.Equals(c, filterColumn.Trim(), StringComparison.OrdinalIgnoreCase));
                if (matchedCol == null)
                    return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>($"ستون فیلتر «{filterColumn}» در جدول یا کوئری یافت نشد.");

                // Chunk filter values into batches of 400 (well under SQL Server's 2,100 parameter limit)
                // so no selected NationalID is ever silently dropped.
                const int ChunkSize = 400;
                for (int offset = 0; offset < cleanVals.Count && rows.Count < limit; offset += ChunkSize)
                {
                    var chunk = cleanVals.Skip(offset).Take(ChunkSize).ToList();
                    var pNames = new List<string>(chunk.Count);
                    var sqlParams = new List<(string Name, object Value)>(chunk.Count);
                    for (int i = 0; i < chunk.Count; i++)
                    {
                        var pName = $"@fv_{i}";
                        pNames.Add(pName);
                        sqlParams.Add((pName, chunk[i]));
                    }

                    var remaining = limit - rows.Count;
                    var whereSql = $" WHERE LTRIM(RTRIM(CAST({QuoteIdentifier(matchedCol)} AS NVARCHAR(500)))) IN ({string.Join(", ", pNames)})";

                    await using var cmd = conn.CreateCommand();
                    cmd.CommandText = hasExplicitLimit
                        ? $"SELECT TOP ({remaining}) * FROM {sourceExpr}{whereSql};"
                        : $"SELECT * FROM {sourceExpr}{whereSql};";
                    cmd.CommandTimeout = 180;
                    AddParameters(cmd, sqlParams);

                    await using var reader = await cmd.ExecuteReaderAsync(ct);
                    while (await reader.ReadAsync(ct))
                    {
                        if (rows.Count >= limit) break;
                        var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        }
                        rows.Add(row);
                    }
                }
            }

            return Result.Success((availableCols, rows));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing multi-filter SQL Server query for connection '{ConnectionId}'", connectionId);
            return Result.Failure<(List<string> Columns, List<Dictionary<string, object?>> Rows)>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlTaxStatementDirectoryResultDto>> QueryTaxStatementDirectoryAsync(
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        string? customSqlQuery,
        Dictionary<string, string> columnMapping,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        try
        {
            if (!columnMapping.TryGetValue("nationalId", out var nidCol) || string.IsNullOrWhiteSpace(nidCol))
                return Result.Failure<SqlTaxStatementDirectoryResultDto>("برای نمایش دایرکتوری مؤدیان، نگاشت ستون «شناسه ملی» الزامی است.");

            var connResult = await OpenValidatedConnectionAsync(connectionId, ct);
            if (connResult.IsFailure)
                return Result.Failure<SqlTaxStatementDirectoryResultDto>(connResult.Error);

            await using var conn = connResult.Value!;
            var isCustomQuery = string.Equals(queryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);

            string sourceExpr;
            List<string> availableCols;

            if (isCustomQuery)
            {
                var queryValidation = ValidateReadOnlySelectQuery(customSqlQuery);
                if (queryValidation.IsFailure)
                    return Result.Failure<SqlTaxStatementDirectoryResultDto>(queryValidation.Error);

                sourceExpr = WrapCustomQueryAsSubquery(queryValidation.Value!);
                var sqlCols = await GetCustomQueryColumnsAsync(conn, sourceExpr, ct);
                availableCols = sqlCols.Select(c => c.ColumnName).ToList();
            }
            else
            {
                var validatedType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
                if (validatedType == null)
                    return Result.Failure<SqlTaxStatementDirectoryResultDto>($"جدول یا نمای [{schemaName}].[{objectName}] در پایگاه داده یافت نشد.");

                sourceExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
                var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
                availableCols = detailedCols.Select(c => c.ColumnName).ToList();
            }

            string? ResolveCol(string key)
            {
                if (!columnMapping.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw)) return null;
                return availableCols.FirstOrDefault(c => string.Equals(c, raw.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            var resolvedNid = ResolveCol("nationalId");
            if (resolvedNid == null)
                return Result.Failure<SqlTaxStatementDirectoryResultDto>($"ستون «{nidCol}» در جدول یا کوئری یافت نشد.");

            var resolvedName = ResolveCol("taxpayerName");
            var resolvedSource = ResolveCol("taxSource");
            var resolvedAmount = ResolveCol("amount");
            var resolvedDebit = ResolveCol("debit");
            var resolvedCredit = ResolveCol("credit");
            var resolvedDir = ResolveCol("dir");

            var nidExpr = $"NULLIF(LTRIM(RTRIM(CAST({QuoteIdentifier(resolvedNid)} AS NVARCHAR(100)))), N'')";
            var nameExpr = resolvedName != null
                ? $"COALESCE(NULLIF(LTRIM(RTRIM(CAST({QuoteIdentifier(resolvedName)} AS NVARCHAR(300)))), N''), N'پرونده مؤدی')"
                : "N'پرونده مؤدی'";
            var srcExpr = resolvedSource != null
                ? $"NULLIF(LTRIM(RTRIM(CAST({QuoteIdentifier(resolvedSource)} AS NVARCHAR(300)))), N'')"
                : "CAST(NULL AS NVARCHAR(300))";

            string debitSumExpr;
            string creditSumExpr;
            if (resolvedAmount != null)
            {
                var amtExpr = $"COALESCE(TRY_CAST({QuoteIdentifier(resolvedAmount)} AS DECIMAL(38,2)), 0)";
                if (resolvedDir != null)
                {
                    var dirStr = $"LTRIM(RTRIM(CAST({QuoteIdentifier(resolvedDir)} AS NVARCHAR(100))))";
                    debitSumExpr = $"SUM(CASE WHEN ({dirStr} LIKE N'%بدهکار%' OR LOWER({dirStr}) IN ('debit','dr')) THEN ABS({amtExpr}) WHEN ({dirStr} NOT LIKE N'%بستانکار%' AND LOWER({dirStr}) NOT IN ('credit','cr') AND {amtExpr} > 0) THEN {amtExpr} ELSE 0 END)";
                    creditSumExpr = $"SUM(CASE WHEN ({dirStr} LIKE N'%بستانکار%' OR LOWER({dirStr}) IN ('credit','cr')) THEN ABS({amtExpr}) WHEN ({dirStr} NOT LIKE N'%بدهکار%' AND LOWER({dirStr}) NOT IN ('debit','dr') AND {amtExpr} < 0) THEN ABS({amtExpr}) ELSE 0 END)";
                }
                else
                {
                    debitSumExpr = $"SUM(CASE WHEN {amtExpr} > 0 THEN {amtExpr} ELSE 0 END)";
                    creditSumExpr = $"SUM(CASE WHEN {amtExpr} < 0 THEN ABS({amtExpr}) ELSE 0 END)";
                }
            }
            else
            {
                debitSumExpr = resolvedDebit != null
                    ? $"SUM(COALESCE(TRY_CAST({QuoteIdentifier(resolvedDebit)} AS DECIMAL(38,2)), 0))"
                    : "CAST(0 AS DECIMAL(38,2))";
                creditSumExpr = resolvedCredit != null
                    ? $"SUM(COALESCE(TRY_CAST({QuoteIdentifier(resolvedCredit)} AS DECIMAL(38,2)), 0))"
                    : "CAST(0 AS DECIMAL(38,2))";
            }

            var whereParts = new List<string> { $"{nidExpr} IS NOT NULL" };
            var sqlParams = new List<(string Name, object Value)>();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = $"%{search.Trim()}%";
                if (resolvedName != null)
                {
                    whereParts.Add($"({nidExpr} LIKE @q OR {nameExpr} LIKE @q)");
                }
                else
                {
                    whereParts.Add($"{nidExpr} LIKE @q");
                }
                sqlParams.Add(("@q", q));
            }

            var whereSql = string.Join(" AND ", whereParts);

            int totalTaxpayers;
            await using (var cntCmd = conn.CreateCommand())
            {
                cntCmd.CommandText = $@"
                    SELECT COUNT_BIG(1)
                    FROM (
                        SELECT 1 AS X
                        FROM {sourceExpr}
                        WHERE {whereSql}
                        GROUP BY {nidExpr}
                    ) AS D;";
                cntCmd.CommandTimeout = 45;
                AddParameters(cntCmd, sqlParams);
                totalTaxpayers = Convert.ToInt32(await cntCmd.ExecuteScalarAsync(ct));
            }

            var safePageSize = Math.Clamp(pageSize, 1, 200);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalTaxpayers / (double)safePageSize));
            var safePage = Math.Clamp(pageNumber, 1, totalPages);
            var offset = (safePage - 1) * safePageSize;

            var items = new List<SqlTaxStatementDirectoryItemDto>();
            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $@"
                    SELECT
                        {nidExpr} AS NationalId,
                        MAX({nameExpr}) AS TaxpayerName,
                        MAX({srcExpr}) AS TaxSource,
                        COUNT_BIG(1) AS RowCount,
                        COALESCE({debitSumExpr}, 0) AS TotalDebit,
                        COALESCE({creditSumExpr}, 0) AS TotalCredit
                    FROM {sourceExpr}
                    WHERE {whereSql}
                    GROUP BY {nidExpr}
                    ORDER BY MAX({nameExpr}) ASC, {nidExpr} ASC
                    OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY;";
                cmd.CommandTimeout = 45;
                AddParameters(cmd, sqlParams);
                cmd.Parameters.AddWithValue("@offset", offset);
                cmd.Parameters.AddWithValue("@take", safePageSize);

                await using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var nid = rdr.IsDBNull(0) ? string.Empty : rdr.GetValue(0)?.ToString()?.Trim() ?? string.Empty;
                    var name = rdr.IsDBNull(1) ? $"پرونده مؤدی ({nid})" : rdr.GetValue(1)?.ToString()?.Trim() ?? $"پرونده مؤدی ({nid})";
                    var src = rdr.IsDBNull(2) ? null : rdr.GetValue(2)?.ToString()?.Trim();
                    var cnt = rdr.IsDBNull(3) ? 0 : Convert.ToInt32(rdr.GetValue(3));
                    var dr = rdr.IsDBNull(4) ? 0m : Convert.ToDecimal(rdr.GetValue(4));
                    var cr = rdr.IsDBNull(5) ? 0m : Convert.ToDecimal(rdr.GetValue(5));

                    items.Add(new SqlTaxStatementDirectoryItemDto
                    {
                        NationalId = nid,
                        TaxpayerName = name == "پرونده مؤدی" && !string.IsNullOrEmpty(nid) ? $"پرونده مؤدی ({nid})" : name,
                        TaxSource = src,
                        RowCount = cnt,
                        TotalDebit = dr,
                        TotalCredit = cr,
                        NetBalance = dr - cr
                    });
                }
            }

            return Result.Success(new SqlTaxStatementDirectoryResultDto
            {
                TotalTaxpayers = totalTaxpayers,
                PageNumber = safePage,
                PageSize = safePageSize,
                TotalPages = totalPages,
                Items = items
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying SQL Server tax statement directory for connection '{ConnectionId}'", connectionId);
            return Result.Failure<SqlTaxStatementDirectoryResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<SqlSyncFromExcelPreviewDto>> PreviewTaxStatementSqlSyncAsync(
        Guid sqlSourceId,
        string sqlSourceTitle,
        Guid connectionId,
        string queryMode,
        string schemaName,
        string objectName,
        Dictionary<string, string> columnMapping,
        string scopeMode,
        List<TaxStatementEntryDto> parsedEntries,
        CancellationToken ct = default)
    {
        try
        {
            if (string.Equals(queryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
                return Result.Failure<SqlSyncFromExcelPreviewDto>("بروزرسانی جدول صرفاً برای جداول واقعی SQL Server (نه کوئری سفارشی) امکان‌پذیر است.");

            if (!columnMapping.TryGetValue("nationalId", out var nidColName) || string.IsNullOrWhiteSpace(nidColName))
                return Result.Failure<SqlSyncFromExcelPreviewDto>("منبع SQL انتخاب‌شده فاقد نگاشت ستون «شناسه ملی» است.");

            var connResult = await OpenValidatedConnectionAsync(connectionId, ct);
            if (connResult.IsFailure)
                return Result.Failure<SqlSyncFromExcelPreviewDto>(connResult.Error);

            await using var conn = connResult.Value!;
            var objType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
            if (!string.Equals(objType, "TABLE", StringComparison.OrdinalIgnoreCase))
                return Result.Failure<SqlSyncFromExcelPreviewDto>($"هدف بروزرسانی [{schemaName}].[{objectName}] یک جدول (TABLE) قابل ویرایش نیست.");

            var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
            var colLookup = detailedCols.ToDictionary(c => c.ColumnName, c => c, StringComparer.OrdinalIgnoreCase);
            if (!colLookup.TryGetValue(nidColName.Trim(), out var nidMeta))
                return Result.Failure<SqlSyncFromExcelPreviewDto>($"ستون شناسه ملی «{nidColName}» در جدول یافت نشد.");

            var writableCols = new List<string>();
            foreach (var (canonical, sqlCol) in columnMapping)
            {
                if (string.IsNullOrWhiteSpace(sqlCol)) continue;
                if (colLookup.TryGetValue(sqlCol.Trim(), out var meta) && !meta.IsIdentity && !meta.IsComputed)
                {
                    writableCols.Add(meta.ColumnName);
                }
            }

            var groupedByNid = parsedEntries
                .Where(e => !string.IsNullOrWhiteSpace(e.RowNationalId))
                .GroupBy(e => e.RowNationalId!.Trim(), StringComparer.Ordinal)
                .ToList();

            if (groupedByNid.Count == 0)
                return Result.Failure<SqlSyncFromExcelPreviewDto>("هیچ شناسه ملی (۱۰ یا ۱۱ رقمی) در فایل اکسل بارگذاری‌شده شناسایی نشد.");

            var warnings = new List<string>();
            var unassignedCount = parsedEntries.Count(e => string.IsNullOrWhiteSpace(e.RowNationalId));
            if (unassignedCount > 0)
                warnings.Add($"{unassignedCount} ردیف در اکسل فاقد شناسه ملی بودند و در بروزرسانی شرکت داده نمی‌شوند.");

            var tableExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
            var qNid = QuoteIdentifier(nidMeta.ColumnName);
            var nidExpr = $"LTRIM(RTRIM(CAST({qNid} AS NVARCHAR(100))))";

            colLookup.TryGetValue(columnMapping.GetValueOrDefault("amount", string.Empty) ?? string.Empty, out var amtMeta);
            colLookup.TryGetValue(columnMapping.GetValueOrDefault("debit", string.Empty) ?? string.Empty, out var drMeta);
            colLookup.TryGetValue(columnMapping.GetValueOrDefault("credit", string.Empty) ?? string.Empty, out var crMeta);
            colLookup.TryGetValue(columnMapping.GetValueOrDefault("dir", string.Empty) ?? string.Empty, out var dirMeta);

            string drSumSql = drMeta != null
                ? $"SUM(COALESCE(TRY_CAST({QuoteIdentifier(drMeta.ColumnName)} AS DECIMAL(38,2)), 0))"
                : (amtMeta != null && dirMeta != null
                    ? $"SUM(CASE WHEN LTRIM(RTRIM(CAST({QuoteIdentifier(dirMeta.ColumnName)} AS NVARCHAR(50)))) LIKE N'%بدهکار%' THEN ABS(COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0)) ELSE 0 END)"
                    : (amtMeta != null
                        ? $"SUM(CASE WHEN COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0) > 0 THEN COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0) ELSE 0 END)"
                        : "CAST(0 AS DECIMAL(38,2))"));

            string crSumSql = crMeta != null
                ? $"SUM(COALESCE(TRY_CAST({QuoteIdentifier(crMeta.ColumnName)} AS DECIMAL(38,2)), 0))"
                : (amtMeta != null && dirMeta != null
                    ? $"SUM(CASE WHEN LTRIM(RTRIM(CAST({QuoteIdentifier(dirMeta.ColumnName)} AS NVARCHAR(50)))) LIKE N'%بستانکار%' THEN ABS(COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0)) ELSE 0 END)"
                    : (amtMeta != null
                        ? $"SUM(CASE WHEN COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0) < 0 THEN ABS(COALESCE(TRY_CAST({QuoteIdentifier(amtMeta.ColumnName)} AS DECIMAL(38,2)), 0)) ELSE 0 END)"
                        : "CAST(0 AS DECIMAL(38,2))"));

            var incomingNids = groupedByNid.Select(g => g.Key).ToList();
            var existingMap = new Dictionary<string, (int Count, decimal Dr, decimal Cr)>(StringComparer.Ordinal);
            var inParams = new List<(string Name, object Value)>(incomingNids.Count);
            var pNames = new List<string>(incomingNids.Count);
            for (int i = 0; i < incomingNids.Count; i++)
            {
                var p = $"@nid_{i}";
                pNames.Add(p);
                inParams.Add((p, incomingNids[i]));
            }

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $@"
                    SELECT {nidExpr} AS Nid, COUNT_BIG(1), COALESCE({drSumSql}, 0), COALESCE({crSumSql}, 0)
                    FROM {tableExpr}
                    WHERE {nidExpr} IN ({string.Join(", ", pNames)})
                    GROUP BY {nidExpr};";
                cmd.CommandTimeout = 45;
                AddParameters(cmd, inParams);

                await using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    var nid = rdr.IsDBNull(0) ? string.Empty : rdr.GetString(0);
                    existingMap[nid] = (
                        Convert.ToInt32(rdr.GetValue(1)),
                        Convert.ToDecimal(rdr.GetValue(2)),
                        Convert.ToDecimal(rdr.GetValue(3)));
                }
            }

            int unaffectedNids = 0, unaffectedRows = 0;
            await using (var unCmd = conn.CreateCommand())
            {
                unCmd.CommandText = $@"
                    SELECT COUNT(DISTINCT {nidExpr}), COUNT_BIG(1)
                    FROM {tableExpr}
                    WHERE ({nidExpr} IS NULL OR {nidExpr} NOT IN ({string.Join(", ", pNames)}));";
                unCmd.CommandTimeout = 45;
                AddParameters(unCmd, inParams);

                await using var rdr = await unCmd.ExecuteReaderAsync(ct);
                if (await rdr.ReadAsync(ct))
                {
                    unaffectedNids = rdr.IsDBNull(0) ? 0 : Convert.ToInt32(rdr.GetValue(0));
                    unaffectedRows = rdr.IsDBNull(1) ? 0 : Convert.ToInt32(rdr.GetValue(1));
                }
            }

            var previewItems = new List<SqlSyncFromExcelPreviewItemDto>(groupedByNid.Count);
            foreach (var grp in groupedByNid)
            {
                existingMap.TryGetValue(grp.Key, out var exInfo);
                var name = grp.Select(e => e.RowTaxpayerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                           ?? $"پرونده مؤدی ({grp.Key})";
                var src = grp.Select(e => e.RowTaxSource).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

                previewItems.Add(new SqlSyncFromExcelPreviewItemDto
                {
                    NationalId = grp.Key,
                    TaxpayerName = name,
                    TaxSource = src,
                    ExistingSqlRowCount = exInfo.Count,
                    ExistingSqlDebit = exInfo.Dr,
                    ExistingSqlCredit = exInfo.Cr,
                    IncomingExcelRowCount = grp.Count(),
                    IncomingExcelDebit = grp.Sum(e => e.Debit),
                    IncomingExcelCredit = grp.Sum(e => e.Credit)
                });
            }

            return Result.Success(new SqlSyncFromExcelPreviewDto
            {
                SqlSourceId = sqlSourceId,
                SqlSourceTitle = sqlSourceTitle,
                TargetTable = $"[{schemaName}].[{objectName}]",
                ScopeMode = scopeMode,
                TotalExcelRows = parsedEntries.Count,
                UnaffectedSqlNationalIdsCount = unaffectedNids,
                UnaffectedSqlRowCount = unaffectedRows,
                WritableColumns = writableCols.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Warnings = warnings,
                Items = previewItems,
                ParsedEntries = parsedEntries.Where(e => !string.IsNullOrWhiteSpace(e.RowNationalId)).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error previewing SQL sync from Excel on [{Schema}].[{Object}]", schemaName, objectName);
            return Result.Failure<SqlSyncFromExcelPreviewDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    public async Task<Result<ExecuteSqlSyncFromExcelResultDto>> ExecuteTaxStatementSqlSyncAsync(
        Guid connectionId,
        string schemaName,
        string objectName,
        Dictionary<string, string> columnMapping,
        string scopeMode,
        List<string> confirmedNationalIds,
        List<TaxStatementEntryDto> entries,
        Guid? userId,
        string username,
        string? ipAddress,
        CancellationToken ct = default)
    {
        try
        {
            if (!columnMapping.TryGetValue("nationalId", out var nidColName) || string.IsNullOrWhiteSpace(nidColName))
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>("نگاشت ستون «شناسه ملی» برای بروزرسانی جدول SQL Server الزامی است.");

            var connEntity = await _db.ExternalSqlConnections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == connectionId, ct);
            if (connEntity == null || !connEntity.IsActive)
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>("اتصال SQL Server انتخاب‌شده یافت نشد یا غیرفعال است.");

            var connResult = await OpenConnectionFromEntityAsync(connEntity, ct, readOnly: false);
            if (connResult.IsFailure)
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>(connResult.Error);

            await using var conn = connResult.Value!;
            var objType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
            if (!string.Equals(objType, "TABLE", StringComparison.OrdinalIgnoreCase))
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>($"هدف بروزرسانی [{schemaName}].[{objectName}] یک جدول معتبر نیست.");

            var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
            var colMetaByName = detailedCols.ToDictionary(c => c.ColumnName, c => c, StringComparer.OrdinalIgnoreCase);

            if (!colMetaByName.TryGetValue(nidColName.Trim(), out var nidMeta))
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>($"ستون «{nidColName}» در جدول یافت نشد.");

            // Build deduplicated writable (CanonicalKey -> SqlDetailedColumnInfo) pairs
            var insertColMappings = new List<(string CanonicalKey, SqlDetailedColumnInfo Meta)>();
            var usedSqlCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (canonical, sqlCol) in columnMapping)
            {
                if (string.IsNullOrWhiteSpace(sqlCol)) continue;
                if (colMetaByName.TryGetValue(sqlCol.Trim(), out var meta) &&
                    !meta.IsIdentity && !meta.IsComputed &&
                    usedSqlCols.Add(meta.ColumnName))
                {
                    insertColMappings.Add((canonical, meta));
                }
            }

            if (insertColMappings.Count == 0)
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>("هیچ ستون قابل نوشتنی در نگاشت جدول یافت نشد.");

            var cleanNids = confirmedNationalIds
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var targetEntries = entries
                .Where(e => !string.IsNullOrWhiteSpace(e.RowNationalId) && cleanNids.Contains(e.RowNationalId!.Trim(), StringComparer.Ordinal))
                .ToList();

            if (targetEntries.Count == 0)
                return Result.Failure<ExecuteSqlSyncFromExcelResultDto>("هیچ ردیفی منطبق با شناسه‌های ملی تاییدشده یافت نشد.");

            var tableExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
            var nidExpr = $"LTRIM(RTRIM(CAST({QuoteIdentifier(nidMeta.ColumnName)} AS NVARCHAR(100))))";
            int deletedCount = 0;
            int insertedCount = 0;

            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);
            try
            {
                string? tsColName = null;
                SqlDetailedColumnInfo? tsMeta = null;
                var useTaxSourceScope = string.Equals(scopeMode, "NationalIdAndTaxSource", StringComparison.OrdinalIgnoreCase) &&
                                        columnMapping.TryGetValue("taxSource", out tsColName) &&
                                        !string.IsNullOrWhiteSpace(tsColName) &&
                                        colMetaByName.TryGetValue(tsColName.Trim(), out tsMeta);

                if (useTaxSourceScope && tsMeta != null)
                {
                    var pairs = targetEntries
                        .Select(e => (Nid: e.RowNationalId!.Trim(), Src: e.RowTaxSource?.Trim() ?? string.Empty))
                        .Distinct()
                        .ToList();

                    var tsExpr = $"LTRIM(RTRIM(CAST({QuoteIdentifier(tsMeta.ColumnName)} AS NVARCHAR(300))))";
                    foreach (var pair in pairs)
                    {
                        await using var delCmd = conn.CreateCommand();
                        delCmd.Transaction = tx;
                        delCmd.CommandTimeout = 60;
                        if (string.IsNullOrEmpty(pair.Src))
                        {
                            delCmd.CommandText = $"DELETE FROM {tableExpr} WHERE {nidExpr} = @nid;";
                            delCmd.Parameters.AddWithValue("@nid", pair.Nid);
                        }
                        else
                        {
                            delCmd.CommandText = $"DELETE FROM {tableExpr} WHERE {nidExpr} = @nid AND {tsExpr} = @src;";
                            delCmd.Parameters.AddWithValue("@nid", pair.Nid);
                            delCmd.Parameters.AddWithValue("@src", pair.Src);
                        }
                        deletedCount += await delCmd.ExecuteNonQueryAsync(ct);
                    }
                }
                else
                {
                    var pNames = new List<string>(cleanNids.Count);
                    await using var delCmd = conn.CreateCommand();
                    delCmd.Transaction = tx;
                    delCmd.CommandTimeout = 60;
                    for (int i = 0; i < cleanNids.Count; i++)
                    {
                        var pn = $"@dn_{i}";
                        pNames.Add(pn);
                        delCmd.Parameters.AddWithValue(pn, cleanNids[i]);
                    }
                    delCmd.CommandText = $"DELETE FROM {tableExpr} WHERE {nidExpr} IN ({string.Join(", ", pNames)});";
                    deletedCount = await delCmd.ExecuteNonQueryAsync(ct);
                }

                var colListSql = string.Join(", ", insertColMappings.Select(m => QuoteIdentifier(m.Meta.ColumnName)));
                var valParamPlaceholders = string.Join(", ", insertColMappings.Select((_, idx) => $"@p_{idx}"));
                var insertSql = $"INSERT INTO {tableExpr} ({colListSql}) VALUES ({valParamPlaceholders});";

                foreach (var entry in targetEntries)
                {
                    await using var insCmd = conn.CreateCommand();
                    insCmd.Transaction = tx;
                    insCmd.CommandText = insertSql;
                    insCmd.CommandTimeout = 30;

                    for (int idx = 0; idx < insertColMappings.Count; idx++)
                    {
                        var (canonical, meta) = insertColMappings[idx];
                        var rawVal = ExtractCanonicalFieldForSqlInsert(entry, canonical);
                        var typedVal = ConvertToSqlColumnParameterValue(rawVal, meta);
                        insCmd.Parameters.AddWithValue($"@p_{idx}", typedVal ?? DBNull.Value);
                    }

                    insertedCount += await insCmd.ExecuteNonQueryAsync(ct);
                }

                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }

            try
            {
                var log = AuditLog.Create(
                    userId: userId,
                    username: username,
                    action: "SqlStatementSyncFromExcel",
                    entityName: "ExternalSqlConnection",
                    entityId: connectionId.ToString(),
                    oldValues: JsonSerializer.Serialize(new { Table = tableExpr, NationalIds = cleanNids, DeletedRows = deletedCount }, JsonOptions),
                    newValues: JsonSerializer.Serialize(new { Table = tableExpr, NationalIds = cleanNids, InsertedRows = insertedCount, ScopeMode = scopeMode }, JsonOptions),
                    affectedColumns: string.Join(", ", insertColMappings.Select(m => m.Meta.ColumnName)),
                    ipAddress: ipAddress,
                    userAgent: null);
                await _db.AuditLogs.AddAsync(log, ct);
                await _db.SaveChangesAsync(ct);
            }
            catch (Exception auditEx)
            {
                _logger.LogWarning(auditEx, "Failed to persist AuditLog for TaxDebt Excel->SQL sync");
            }

            return Result.Success(new ExecuteSqlSyncFromExcelResultDto
            {
                Success = true,
                Message = $"جدول [{schemaName}].[{objectName}] برای {cleanNids.Count} شناسه ملی با موفقیت بروزرسانی شد ({deletedCount} ردیف قبلی حذف و {insertedCount} ردیف جدید ثبت گردید).",
                AffectedNationalIdsCount = cleanNids.Count,
                DeletedSqlRows = deletedCount,
                InsertedSqlRows = insertedCount
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing SQL sync from Excel on [{Schema}].[{Object}]", schemaName, objectName);
            return Result.Failure<ExecuteSqlSyncFromExcelResultDto>(TranslateSqlExceptionMessage(ex));
        }
    }

    private static object? ExtractCanonicalFieldForSqlInsert(TaxStatementEntryDto e, string canonical) => canonical switch
    {
        "debtType" => e.DebtType == "-" ? null : e.DebtType,
        "txnType" => e.TxnType == "-" ? null : e.TxnType,
        "year" => e.Year == "-" ? null : e.Year,
        "period" => e.Period == "-" ? null : e.Period,
        "amount" => e.Amount,
        "debit" => e.Debit,
        "credit" => e.Credit,
        "dir" => e.Dir == "credit" ? "بستانکاری" : "بدهکاری",
        "valueDate" => e.ValueDate == "-" ? null : e.ValueDate,
        "applyDate" => e.ApplyDate == "-" ? null : e.ApplyDate,
        "settleMark" => e.SettleMark == "-" ? null : e.SettleMark,
        "settleDate" => e.SettleDate == "-" ? null : e.SettleDate,
        "desc" => e.Desc == "-" ? null : e.Desc,
        "entity" => e.Entity == "-" ? null : e.Entity,
        "txnId" => e.TxnId == "-" ? null : e.TxnId,
        "nationalId" => e.RowNationalId,
        "taxpayerName" => e.RowTaxpayerName,
        "taxSource" => e.RowTaxSource,
        _ => null
    };

    private static object? ConvertToSqlColumnParameterValue(object? rawVal, SqlDetailedColumnInfo meta)
    {
        if (rawVal == null) return meta.IsNullable ? null : string.Empty;

        var sqlType = meta.DataType.ToLowerInvariant();
        if (sqlType is "decimal" or "numeric" or "money" or "smallmoney")
        {
            return rawVal is decimal d ? d : TaxDebtCalculationEngine.ParseNum(rawVal);
        }
        if (sqlType is "float" or "real")
        {
            return rawVal is decimal d ? Convert.ToDouble(d) : Convert.ToDouble(TaxDebtCalculationEngine.ParseNum(rawVal));
        }
        if (sqlType is "bigint")
        {
            return rawVal is decimal d ? Convert.ToInt64(d) : Convert.ToInt64(TaxDebtCalculationEngine.ParseNum(rawVal));
        }
        if (sqlType is "int" or "smallint" or "tinyint")
        {
            return rawVal is decimal d ? Convert.ToInt32(d) : Convert.ToInt32(TaxDebtCalculationEngine.ParseNum(rawVal));
        }
        if (sqlType is "date" or "datetime" or "datetime2" or "smalldatetime")
        {
            if (rawVal is DateTime dt) return dt;
            if (TryParseShamsiToGregorian(rawVal.ToString(), out var parsedDt)) return parsedDt;
            return meta.IsNullable ? null : DateTime.UtcNow;
        }
        if (sqlType == "bit")
        {
            var s = TaxDebtCalculationEngine.Norm(rawVal.ToString());
            return s is "1" or "true" or "بلی" or "بله";
        }

        var str = rawVal.ToString() ?? string.Empty;
        if (meta.MaxLength.HasValue && meta.MaxLength.Value > 0 && str.Length > meta.MaxLength.Value)
            str = str[..meta.MaxLength.Value];
        return str;
    }

    public static SqlRowEditCapabilitiesDto EvaluateRowEditPermissions(
        CustomDatasetConfigJsonDto config,
        Guid userId,
        string? userRole)
    {
        if (config.SqlSource == null)
            return new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = "گزارش متصل به SQL Server نیست." };

        var isTable = string.Equals(config.SqlSource.QueryMode, "TableOrView", StringComparison.OrdinalIgnoreCase) &&
                      string.Equals(config.SqlSource.ObjectType, "TABLE", StringComparison.OrdinalIgnoreCase);

        if (!isTable)
            return new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = "ویرایش سطر فقط برای جداول (Table) پشتیبانی می‌شود." };

        var policy = config.SqlSource.RowEditPolicy;
        var pkNames = (policy?.PrimaryKeyColumns?.Count > 0)
            ? policy.PrimaryKeyColumns
            : config.Columns.Where(c => c.IsPrimaryKey).Select(c => c.OriginalHeader).ToList();

        if (pkNames.Count == 0)
            return new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = "این جدول فاقد کلید اصلی (Primary Key) است." };

        var pkFields = new List<string>();
        foreach (var pk in pkNames)
        {
            var matchedCol = config.Columns.FirstOrDefault(c => string.Equals(c.OriginalHeader, pk, StringComparison.OrdinalIgnoreCase));
            if (matchedCol == null)
                return new SqlRowEditCapabilitiesDto { IsSupported = false, DisabledReason = $"ستون کلید اصلی «{pk}» در ستون‌های گزارش موجود نیست." };
            pkFields.Add(matchedCol.FieldName);
        }

        if (policy == null || !policy.Enabled)
        {
            return new SqlRowEditCapabilitiesDto
            {
                IsSupported = true,
                Enabled = false,
                PrimaryKeyFields = pkFields
            };
        }

        var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
        var roleAuthorized = !string.IsNullOrWhiteSpace(userRole) &&
                             (policy.AllowedRoles ?? new List<string>()).Any(r => string.Equals(r, userRole, StringComparison.OrdinalIgnoreCase));
        var userAuthorized = userId != Guid.Empty &&
                             (policy.AllowedUserIds ?? new List<Guid>()).Contains(userId);

        if (!isAdmin && !roleAuthorized && !userAuthorized)
        {
            return new SqlRowEditCapabilitiesDto
            {
                IsSupported = true,
                Enabled = true,
                CanUpdate = false,
                CanInsert = false,
                CanDelete = false,
                PrimaryKeyFields = pkFields,
                DisabledReason = "مجوز تغییر سطرهای این گزارش به شما اعطا نشده است."
            };
        }

        return new SqlRowEditCapabilitiesDto
        {
            IsSupported = true,
            Enabled = true,
            CanUpdate = policy.AllowUpdate,
            CanInsert = policy.AllowInsert,
            CanDelete = policy.AllowDelete,
            PrimaryKeyFields = pkFields
        };
    }

    #endregion

    private static (string ExprSql, bool IsNativeSqlDate) BuildSqlPivotDimensionExpr(
        CustomDatasetColumnDto col,
        string? dateGranularity,
        Dictionary<string, string> sqlTypesByCol)
    {
        var qCol = QuoteIdentifier(col.OriginalHeader);
        sqlTypesByCol.TryGetValue(col.OriginalHeader, out var sqlType);
        var isNativeSqlDate = sqlType?.ToLowerInvariant() is "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset";
        var gran = dateGranularity?.Trim().ToLowerInvariant();

        if (isNativeSqlDate && gran is "year" or "yearmonth")
        {
            return ($"CAST({qCol} AS DATE)", true);
        }

        if (gran == "year")
        {
            return ($"COALESCE(NULLIF(LEFT(REPLACE(LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(50)))), N'-', N'/'), 4), N''), N'{PivotMatrixBuilder.EmptyLabel}')", false);
        }

        if (gran == "yearmonth")
        {
            return ($"COALESCE(NULLIF(LEFT(REPLACE(LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(50)))), N'-', N'/'), 7), N''), N'{PivotMatrixBuilder.EmptyLabel}')", false);
        }

        return ($"COALESCE(NULLIF(LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(300)))), N''), N'{PivotMatrixBuilder.EmptyLabel}')", false);
    }

    private static Dictionary<string, PivotMetricAggregateDto> ReadSqlPivotMetrics(
        SqlDataReader reader,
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

    #region Shared Query Preparation & Validation Helpers

    private sealed class LiveQueryContext : IDisposable
    {
        public required SqlConnection Connection { get; init; }
        public required CustomDatasetConfigJsonDto Config { get; init; }
        public required string SourceExpression { get; init; }
        public required List<CustomDatasetColumnDto> ActiveColumns { get; init; }
        public required Dictionary<string, CustomDatasetColumnDto> ValidByField { get; init; }
        public required Dictionary<string, string> SqlTypesByColumn { get; init; }
        public required string WhereSql { get; init; }
        public required List<(string Name, object Value)> Parameters { get; init; }
        public required int CommandTimeout { get; init; }

        public void Dispose() => Connection.Dispose();
    }

    private async Task<Result<LiveQueryContext>> PrepareLiveQueryContextAsync(
        string reportCode,
        ReportFilterParametersDto parameters,
        List<Guid>? userAssignedOfficeIds,
        bool includeUserFilters,
        CancellationToken ct)
    {
        var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
        if (report == null)
            return Result.Failure<LiveQueryContext>($"گزارش با کد '{reportCode}' یافت نشد.");

        var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
        if (config?.SqlSource == null)
            return Result.Failure<LiveQueryContext>("پیکربندی اتصال SQL Server برای این گزارش نامعتبر است.");

        var connEntity = await _db.ExternalSqlConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == config.SqlSource.ConnectionId, ct);

        if (connEntity == null || !connEntity.IsActive)
            return Result.Failure<LiveQueryContext>("اتصال SQL Server مرتبط با این گزارش یافت نشد یا غیرفعال است.");

        var connResult = await OpenConnectionFromEntityAsync(connEntity, ct);
        if (connResult.IsFailure)
            return Result.Failure<LiveQueryContext>(connResult.Error);

        var conn = connResult.Value!;
        try
        {
            var isCustomQuery = string.Equals(config.SqlSource.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase);
            string sourceExpr;
            List<(string ColumnName, string DataType)> realColInfo;

            if (isCustomQuery)
            {
                var qv = ValidateReadOnlySelectQuery(config.SqlSource.CustomSqlQuery);
                if (qv.IsFailure)
                {
                    await conn.DisposeAsync();
                    return Result.Failure<LiveQueryContext>(qv.Error);
                }

                sourceExpr = WrapCustomQueryAsSubquery(qv.Value!);
                realColInfo = await GetCustomQueryColumnsAsync(conn, sourceExpr, ct);
            }
            else
            {
                var schemaName = config.SqlSource.SchemaName;
                var objectName = config.SqlSource.ObjectName;
                var objectType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
                if (objectType == null)
                {
                    await conn.DisposeAsync();
                    return Result.Failure<LiveQueryContext>($"جدول یا نمای [{schemaName}].[{objectName}] در سرور SQL Server یافت نشد.");
                }

                sourceExpr = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}";
                realColInfo = await GetObjectColumnsAsync(conn, schemaName, objectName, ct);
            }

            var sqlTypesByCol = realColInfo.ToDictionary(c => c.ColumnName, c => c.DataType, StringComparer.OrdinalIgnoreCase);
            var activeColumns = config.Columns
                .Where(c => !string.IsNullOrWhiteSpace(c.OriginalHeader) && sqlTypesByCol.ContainsKey(c.OriginalHeader))
                .ToList();

            if (activeColumns.Count == 0)
            {
                await conn.DisposeAsync();
                return Result.Failure<LiveQueryContext>("هیچ یک از ستون‌های پیکربندی‌شده در منبع مقصد وجود ندارد.");
            }

            var validByField = activeColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);
            var whereClauses = new List<string> { "1=1" };
            var sqlParams = new List<(string Name, object Value)>();

            // 1. Base Pre-Filters (configured on report)
            if (config.SqlSource.BaseFilters != null && config.SqlSource.BaseFilters.Count > 0)
            {
                ApplyBaseFilters(config.SqlSource.BaseFilters, activeColumns, validByField, whereClauses, sqlParams);
            }

            // 2. Office / Row-Level Access Scoping (Module 6)
            if (!string.IsNullOrWhiteSpace(config.SqlSource.OfficeScopeColumnName) && userAssignedOfficeIds != null)
            {
                var scopeCol = activeColumns.FirstOrDefault(c =>
                    c.FieldName.Equals(config.SqlSource.OfficeScopeColumnName, StringComparison.OrdinalIgnoreCase) ||
                    c.OriginalHeader.Equals(config.SqlSource.OfficeScopeColumnName, StringComparison.OrdinalIgnoreCase));

                if (scopeCol != null)
                {
                    await ApplyOfficeScopingAsync(scopeCol, userAssignedOfficeIds, whereClauses, sqlParams, ct);
                }
                else
                {
                    whereClauses.Add("1=0");
                }
            }

            // 3. Runtime User Filters
            if (includeUserFilters)
            {
                ApplyUserFilters(parameters, activeColumns, validByField, sqlTypesByCol, whereClauses, sqlParams);
            }

            return Result.Success(new LiveQueryContext
            {
                Connection = conn,
                Config = config,
                SourceExpression = sourceExpr,
                ActiveColumns = activeColumns,
                ValidByField = validByField,
                SqlTypesByColumn = sqlTypesByCol,
                WhereSql = string.Join(" AND ", whereClauses),
                Parameters = sqlParams,
                CommandTimeout = Math.Clamp(config.SqlSource.CommandTimeoutSeconds, 10, 120)
            });
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
    }

    private static void ApplyBaseFilters(
        List<DynamicFilterConditionDto> baseFilters,
        List<CustomDatasetColumnDto> activeColumns,
        Dictionary<string, CustomDatasetColumnDto> validByField,
        List<string> whereClauses,
        List<(string Name, object Value)> sqlParams)
    {
        int idx = 0;
        foreach (var f in baseFilters)
        {
            if (string.IsNullOrWhiteSpace(f.FieldName)) continue;

            var col = validByField.TryGetValue(f.FieldName, out var byField)
                ? byField
                : activeColumns.FirstOrDefault(c => c.OriginalHeader.Equals(f.FieldName, StringComparison.OrdinalIgnoreCase));

            if (col == null) continue;

            var qCol = QuoteIdentifier(col.OriginalHeader);
            var op = f.Operator?.Trim().ToLowerInvariant() ?? "equals";
            var isNumeric = col.DataType is "currency" or "number" or "year";
            var paramName = $"@bf_{idx++}";

            switch (op)
            {
                case "isnull":
                    whereClauses.Add($"({qCol} IS NULL OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(MAX)))) = N'')");
                    break;
                case "isnotnull":
                    whereClauses.Add($"({qCol} IS NOT NULL AND LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(MAX)))) <> N'')");
                    break;
                case "contains":
                    whereClauses.Add($"CAST({qCol} AS NVARCHAR(MAX)) LIKE {paramName}");
                    sqlParams.Add((paramName, $"%{f.Value?.Trim() ?? string.Empty}%"));
                    break;
                case "startswith":
                    whereClauses.Add($"CAST({qCol} AS NVARCHAR(MAX)) LIKE {paramName}");
                    sqlParams.Add((paramName, $"{f.Value?.Trim() ?? string.Empty}%"));
                    break;
                case "notequals":
                    if (isNumeric && decimal.TryParse(CustomDatasetFieldHelper.ToEnglishDigits(f.Value), NumberStyles.Any, CultureInfo.InvariantCulture, out var neDec))
                    {
                        whereClauses.Add($"TRY_CAST({qCol} AS DECIMAL(38,4)) <> {paramName}");
                        sqlParams.Add((paramName, neDec));
                    }
                    else
                    {
                        whereClauses.Add($"CAST({qCol} AS NVARCHAR(500)) <> {paramName}");
                        sqlParams.Add((paramName, f.Value?.Trim() ?? string.Empty));
                    }
                    break;
                case "greaterthan":
                case "lessthan":
                case "greaterorequal":
                case "lessorequal":
                    var sqlOp = op switch
                    {
                        "greaterthan" => ">",
                        "lessthan" => "<",
                        "greaterorequal" => ">=",
                        _ => "<="
                    };
                    if (decimal.TryParse(CustomDatasetFieldHelper.ToEnglishDigits(f.Value), NumberStyles.Any, CultureInfo.InvariantCulture, out var cmpDec))
                    {
                        whereClauses.Add($"TRY_CAST({qCol} AS DECIMAL(38,4)) {sqlOp} {paramName}");
                        sqlParams.Add((paramName, cmpDec));
                    }
                    else
                    {
                        whereClauses.Add($"CAST({qCol} AS NVARCHAR(500)) {sqlOp} {paramName}");
                        sqlParams.Add((paramName, f.Value?.Trim() ?? string.Empty));
                    }
                    break;
                default: // equals
                    if (isNumeric && decimal.TryParse(CustomDatasetFieldHelper.ToEnglishDigits(f.Value), NumberStyles.Any, CultureInfo.InvariantCulture, out var eqDec))
                    {
                        whereClauses.Add($"TRY_CAST({qCol} AS DECIMAL(38,4)) = {paramName}");
                        sqlParams.Add((paramName, eqDec));
                    }
                    else
                    {
                        whereClauses.Add($"CAST({qCol} AS NVARCHAR(500)) = {paramName}");
                        sqlParams.Add((paramName, f.Value?.Trim() ?? string.Empty));
                    }
                    break;
            }
        }
    }

    private async Task ApplyOfficeScopingAsync(
        CustomDatasetColumnDto scopeCol,
        List<Guid> userAssignedOfficeIds,
        List<string> whereClauses,
        List<(string Name, object Value)> sqlParams,
        CancellationToken ct)
    {
        if (userAssignedOfficeIds.Count == 0)
        {
            whereClauses.Add("1=0");
            return;
        }

        var offices = await _db.Offices
            .AsNoTracking()
            .Where(o => userAssignedOfficeIds.Contains(o.Id))
            .Select(o => new { o.Name, o.Code })
            .ToListAsync(ct);

        if (offices.Count == 0)
        {
            whereClauses.Add("1=0");
            return;
        }

        var qScope = $"CAST({QuoteIdentifier(scopeCol.OriginalHeader)} AS NVARCHAR(500))";
        var officeParts = new List<string>();
        int idx = 0;

        foreach (var off in offices)
        {
            if (!string.IsNullOrWhiteSpace(off.Name))
            {
                var pNameEn = $"@offNameEn_{idx}";
                var pNameFa = $"@offNameFa_{idx}";
                officeParts.Add($"{qScope} LIKE {pNameEn} OR {qScope} LIKE {pNameFa}");
                sqlParams.Add((pNameEn, $"%{CustomDatasetFieldHelper.ToEnglishDigits(off.Name)}%"));
                sqlParams.Add((pNameFa, $"%{CustomDatasetFieldHelper.ToPersianDigits(off.Name)}%"));
            }
            if (!string.IsNullOrWhiteSpace(off.Code))
            {
                var pCode = $"@offCode_{idx}";
                officeParts.Add($"{qScope} LIKE {pCode}");
                sqlParams.Add((pCode, $"%{CustomDatasetFieldHelper.ToEnglishDigits(off.Code)}%"));
            }
            idx++;
        }

        if (officeParts.Count > 0)
        {
            whereClauses.Add($"({string.Join(" OR ", officeParts)})");
        }
        else
        {
            whereClauses.Add("1=0");
        }
    }

    internal static string NormalizeSearchTerm(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var sb = new System.Text.StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch is >= '۰' and <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch is >= '٠' and <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else if (ch == 'ي') sb.Append('ی');
            else if (ch == 'ك') sb.Append('ک');
            else if (ch == '\u200c') sb.Append(' ');
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    private static void ApplyUserFilters(
        ReportFilterParametersDto parameters,
        List<CustomDatasetColumnDto> activeColumns,
        Dictionary<string, CustomDatasetColumnDto> validByField,
        Dictionary<string, string> sqlTypesByCol,
        List<string> whereClauses,
        List<(string Name, object Value)> sqlParams)
    {
        // 1. SearchTerm across ALL non-synthetic columns with Persian/Arabic normalization
        if (!string.IsNullOrWhiteSpace(parameters.SearchTerm))
        {
            var normalized = NormalizeSearchTerm(parameters.SearchTerm);
            var term = $"%{normalized}%";
            var searchCols = activeColumns
                .Where(c => !string.IsNullOrWhiteSpace(c.OriginalHeader) && !c.FieldName.StartsWith("_", StringComparison.Ordinal))
                .Select(c =>
                    $"REPLACE(REPLACE(REPLACE(CAST({QuoteIdentifier(c.OriginalHeader)} AS NVARCHAR(MAX)), N'ي', N'ی'), N'ك', N'ک'), N'\u200c', N' ') LIKE @SearchTerm")
                .ToList();

            if (searchCols.Count > 0)
            {
                whereClauses.Add($"({string.Join(" OR ", searchCols)})");
                sqlParams.Add(("@SearchTerm", term));
            }
        }

        // 2. FiscalYear
        if (parameters.FiscalYear.HasValue)
        {
            var yearCol = activeColumns.FirstOrDefault(c => c.DataType == "year" || c.OriginalHeader.Contains("سال"));
            if (yearCol != null)
            {
                whereClauses.Add($"TRY_CAST({QuoteIdentifier(yearCol.OriginalHeader)} AS INT) = @FiscalYear");
                sqlParams.Add(("@FiscalYear", parameters.FiscalYear.Value));
            }
        }

        // 3. Department / Office
        if (!string.IsNullOrWhiteSpace(parameters.Department))
        {
            var deptCol = activeColumns.FirstOrDefault(c =>
                (c.OriginalHeader.Contains("نام اداره") || c.PersianLabel.Contains("نام اداره") ||
                 c.OriginalHeader.Contains("اداره امور") || c.PersianLabel.Contains("اداره امور") ||
                 c.OriginalHeader.Contains("نام واحد") || c.PersianLabel.Contains("نام واحد")) &&
                !c.OriginalHeader.Contains("اداره کل") && !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول") && !c.OriginalHeader.Contains("اعتراض"))
                ?? activeColumns.FirstOrDefault(c =>
                    (c.OriginalHeader.Contains("اداره") || c.PersianLabel.Contains("اداره")) &&
                    !c.OriginalHeader.Contains("اداره کل") && !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول") && !c.OriginalHeader.Contains("اعتراض"))
                ?? activeColumns.FirstOrDefault(c => c.FieldName.Contains("office", StringComparison.OrdinalIgnoreCase) || c.FieldName.Contains("dept", StringComparison.OrdinalIgnoreCase));

            if (deptCol != null)
            {
                var rawDept = parameters.Department.Trim();
                var normalizedEn = CustomDatasetFieldHelper.ToEnglishDigits(rawDept);
                var normalizedFa = CustomDatasetFieldHelper.ToPersianDigits(rawDept);
                var qDept = $"CAST({QuoteIdentifier(deptCol.OriginalHeader)} AS NVARCHAR(MAX))";

                var match = Regex.Match(normalizedEn, @"\d{3,5}");
                if (match.Success)
                {
                    whereClauses.Add($"({qDept} LIKE @DeptCode OR {qDept} LIKE @DeptNameEn OR {qDept} LIKE @DeptNameFa)");
                    sqlParams.Add(("@DeptCode", $"%{match.Value}%"));
                    sqlParams.Add(("@DeptNameEn", $"%{normalizedEn}%"));
                    sqlParams.Add(("@DeptNameFa", $"%{normalizedFa}%"));
                }
                else
                {
                    whereClauses.Add($"({qDept} LIKE @DeptNameEn OR {qDept} LIKE @DeptNameFa)");
                    sqlParams.Add(("@DeptNameEn", $"%{normalizedEn}%"));
                    sqlParams.Add(("@DeptNameFa", $"%{normalizedFa}%"));
                }
            }
        }

        // 4. CaseStatus
        if (!string.IsNullOrWhiteSpace(parameters.CaseStatus))
        {
            var statusCol = activeColumns.FirstOrDefault(c => c.OriginalHeader.Contains("وضعیت") || c.DataType == "badge");
            if (statusCol != null)
            {
                whereClauses.Add($"CAST({QuoteIdentifier(statusCol.OriginalHeader)} AS NVARCHAR(500)) = @StatusVal");
                sqlParams.Add(("@StatusVal", parameters.CaseStatus.Trim()));
            }
        }

        // 5. TaxSourceCode
        if (!string.IsNullOrWhiteSpace(parameters.TaxSourceCode))
        {
            var sourceCol = activeColumns.FirstOrDefault(c => c.OriginalHeader.Contains("منبع") || c.FieldName.Contains("source", StringComparison.OrdinalIgnoreCase));
            if (sourceCol != null)
            {
                whereClauses.Add($"CAST({QuoteIdentifier(sourceCol.OriginalHeader)} AS NVARCHAR(500)) LIKE @SourceVal");
                sqlParams.Add(("@SourceVal", $"%{parameters.TaxSourceCode.Trim()}%"));
            }
        }

        // 6. AuditorName
        if (!string.IsNullOrWhiteSpace(parameters.AuditorName))
        {
            var mapper = SemanticAuditFieldMapper.FromColumns(activeColumns);
            var auditorColField = mapper.AuditorNameField ??
                activeColumns.FirstOrDefault(c =>
                    (c.OriginalHeader.Contains("حسابرس") || c.PersianLabel.Contains("حسابرس") ||
                     c.OriginalHeader.Contains("مجری قرار") || c.PersianLabel.Contains("مجری قرار") ||
                     c.OriginalHeader.Contains("سرپرست مجری")) &&
                    !c.OriginalHeader.Contains("کد") && !c.OriginalHeader.Contains("طول"))?.FieldName;

            if (auditorColField != null && validByField.TryGetValue(auditorColField, out var audCol))
            {
                whereClauses.Add($"CAST({QuoteIdentifier(audCol.OriginalHeader)} AS NVARCHAR(500)) LIKE @AuditorVal");
                sqlParams.Add(("@AuditorVal", $"%{parameters.AuditorName.Trim()}%"));
            }
        }

        // 7. Shamsi Date Range (Module 1)
        if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateFrom) || !string.IsNullOrWhiteSpace(parameters.ShamsiDateTo))
        {
            var dateCol = activeColumns.FirstOrDefault(c => c.IsVisible && c.DataType == "date")
                ?? activeColumns.FirstOrDefault(c => c.DataType == "date")
                ?? activeColumns.FirstOrDefault(c => c.OriginalHeader.Contains("تاریخ") || c.OriginalHeader.Contains("date", StringComparison.OrdinalIgnoreCase));

            if (dateCol != null)
            {
                sqlTypesByCol.TryGetValue(dateCol.OriginalHeader, out var sqlType);
                var isNativeSqlDate = sqlType?.ToLowerInvariant() is "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset";
                var qDate = QuoteIdentifier(dateCol.OriginalHeader);

                if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateFrom))
                {
                    var fromNorm = CustomDatasetFieldHelper.ToEnglishDigits(parameters.ShamsiDateFrom);
                    if (isNativeSqlDate && TryParseShamsiToGregorian(fromNorm, out var fromDt))
                    {
                        whereClauses.Add($"CAST({qDate} AS DATE) >= @DateFrom");
                        sqlParams.Add(("@DateFrom", fromDt.Date));
                    }
                    else
                    {
                        whereClauses.Add($"CAST({qDate} AS NVARCHAR(50)) >= @DateFromStr");
                        sqlParams.Add(("@DateFromStr", fromNorm));
                    }
                }

                if (!string.IsNullOrWhiteSpace(parameters.ShamsiDateTo))
                {
                    var toNorm = CustomDatasetFieldHelper.ToEnglishDigits(parameters.ShamsiDateTo);
                    if (isNativeSqlDate && TryParseShamsiToGregorian(toNorm, out var toDt))
                    {
                        whereClauses.Add($"CAST({qDate} AS DATE) <= @DateTo");
                        sqlParams.Add(("@DateTo", toDt.Date));
                    }
                    else
                    {
                        whereClauses.Add($"CAST({qDate} AS NVARCHAR(50)) <= @DateToStr");
                        sqlParams.Add(("@DateToStr", toNorm));
                    }
                }
            }
        }

        // 8. Dynamic Column Quick Filters (Module 1) & Drill-Through Exact/Empty/Date-Prefix Matches
        if (parameters.ColumnFilters != null && parameters.ColumnFilters.Count > 0)
        {
            int cfIdx = 0;
            foreach (var (fieldKey, rawVal) in parameters.ColumnFilters)
            {
                if (string.IsNullOrWhiteSpace(fieldKey) || string.IsNullOrWhiteSpace(rawVal)) continue;
                if (!validByField.TryGetValue(fieldKey, out var col)) continue;

                var trimmed = rawVal.Trim();
                var qCol = QuoteIdentifier(col.OriginalHeader);
                if (string.Equals(trimmed, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase))
                {
                    whereClauses.Add($"({qCol} IS NULL OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) = N'' OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) = N'-')");
                }
                else if (col.DataType == "date" && Regex.IsMatch(CustomDatasetFieldHelper.ToEnglishDigits(trimmed), @"^\d{4}(/\d{2})?$"))
                {
                    var gran = trimmed.Length == 4 ? "year" : "yearMonth";
                    AppendSqlPivotDateFilter(qCol, sqlTypesByCol.GetValueOrDefault(col.OriginalHeader), gran, new List<string> { trimmed }, false, whereClauses, sqlParams, ref cfIdx, "cf");
                }
                else
                {
                    var pName = $"@cf_{cfIdx++}";
                    whereClauses.Add($"LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) = {pName}");
                    sqlParams.Add((pName, trimmed));
                }
            }
        }

        // 9. Multi-Value Pivot Slicer Filters & Drill-Through Filters
        if (parameters.PivotFilters != null && parameters.PivotFilters.Count > 0)
        {
            ApplySqlPivotFilters(parameters.PivotFilters, validByField, sqlTypesByCol, whereClauses, sqlParams);
        }
    }

    private static void ApplySqlPivotFilters(
        List<PivotFilterConditionDto> pivotFilters,
        Dictionary<string, CustomDatasetColumnDto> validByField,
        Dictionary<string, string> sqlTypesByCol,
        List<string> whereClauses,
        List<(string Name, object Value)> sqlParams)
    {
        int pfIdx = 0;
        foreach (var pf in pivotFilters)
        {
            if (string.IsNullOrWhiteSpace(pf.FieldName) || !validByField.TryGetValue(pf.FieldName, out var col))
                continue;

            var selected = (pf.SelectedValues ?? new List<string>())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var wantsEmpty = pf.IncludeNullOrEmpty || selected.Any(s => string.Equals(s, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase));
            var nonEmptySelected = selected
                .Where(s => !string.Equals(s, PivotMatrixBuilder.EmptyLabel, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (selected.Count == 0 && pf.IncludeNullOrEmpty)
                continue;

            var qCol = QuoteIdentifier(col.OriginalHeader);
            var nullCond = $"({qCol} IS NULL OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) = N'' OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) = N'-')";
            var notNullCond = $"({qCol} IS NOT NULL AND LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) <> N'' AND LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) <> N'-')";

            if (nonEmptySelected.Count == 0)
            {
                whereClauses.Add(wantsEmpty ? nullCond : notNullCond);
                continue;
            }

            var gran = pf.DateGranularity?.Trim().ToLowerInvariant();
            if (col.DataType == "date" && gran is "year" or "yearmonth")
            {
                AppendSqlPivotDateFilter(
                    qCol,
                    sqlTypesByCol.GetValueOrDefault(col.OriginalHeader),
                    gran,
                    nonEmptySelected,
                    wantsEmpty || (pf.IncludeNullOrEmpty && selected.Count == 0),
                    whereClauses,
                    sqlParams,
                    ref pfIdx,
                    "pf");
                continue;
            }

            var inParamNames = new List<string>(nonEmptySelected.Count);
            foreach (var val in nonEmptySelected)
            {
                var pName = $"@pf_{pfIdx++}";
                inParamNames.Add(pName);
                sqlParams.Add((pName, val));
            }

            var matchCond = $"LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(500)))) IN ({string.Join(", ", inParamNames)})";
            if (wantsEmpty)
                whereClauses.Add($"({matchCond} OR {nullCond})");
            else
                whereClauses.Add(matchCond);
        }
    }

    public static List<string> BuildSearchTermVariants(string searchTerm)
    {
        var variants = new HashSet<string>(StringComparer.Ordinal);
        var trimmed = (searchTerm ?? string.Empty).Trim();
        if (trimmed.Length == 0) return new List<string>();

        var persianScript = trimmed.Replace('\u064A', '\u06CC').Replace('\u0649', '\u06CC').Replace('\u0643', '\u06A9');
        var arabicScript = trimmed.Replace('\u06CC', '\u064A').Replace('\u06A9', '\u0643');

        foreach (var s in new[] { trimmed, persianScript, arabicScript })
        {
            variants.Add(s);
            variants.Add(CustomDatasetFieldHelper.ToEnglishDigits(s));
            variants.Add(ToPersianDigits(s));
        }

        return variants.ToList();
    }

    private static string ToPersianDigits(string input)
    {
        var chars = input.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '0' && chars[i] <= '9')
                chars[i] = (char)('\u06F0' + (chars[i] - '0'));
        }
        return new string(chars);
    }

    private static void AppendSqlPivotDateFilter(
        string qCol,
        string? sqlType,
        string granularity,
        List<string> buckets,
        bool includeNullOrEmpty,
        List<string> whereClauses,
        List<(string Name, object Value)> sqlParams,
        ref int paramIdx,
        string prefix)
    {
        var isNativeSqlDate = sqlType?.ToLowerInvariant() is "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset";
        var parts = new List<string>();

        if (isNativeSqlDate)
        {
            foreach (var b in buckets)
            {
                var norm = CustomDatasetFieldHelper.ToEnglishDigits(b).Replace('-', '/');
                if (granularity == "year" && int.TryParse(norm.Split('/')[0], out var jy))
                {
                    try
                    {
                        var startDt = PersianCal.ToDateTime(jy, 1, 1, 0, 0, 0, 0);
                        var endDt = PersianCal.ToDateTime(jy + 1, 1, 1, 0, 0, 0, 0);
                        var pS = $"@{prefix}_ds_{paramIdx++}";
                        var pE = $"@{prefix}_de_{paramIdx++}";
                        parts.Add($"({qCol} >= {pS} AND {qCol} < {pE})");
                        sqlParams.Add((pS, startDt));
                        sqlParams.Add((pE, endDt));
                    }
                    catch { /* ignore invalid year */ }
                }
                else if (granularity == "yearmonth" || granularity == "yearMonth")
                {
                    var segs = norm.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    if (segs.Length >= 2 && int.TryParse(segs[0], out var ym) && int.TryParse(segs[1], out var mm) && mm >= 1 && mm <= 12)
                    {
                        try
                        {
                            var startDt = PersianCal.ToDateTime(ym, mm, 1, 0, 0, 0, 0);
                            var endDt = mm == 12
                                ? PersianCal.ToDateTime(ym + 1, 1, 1, 0, 0, 0, 0)
                                : PersianCal.ToDateTime(ym, mm + 1, 1, 0, 0, 0, 0);
                            var pS = $"@{prefix}_ds_{paramIdx++}";
                            var pE = $"@{prefix}_de_{paramIdx++}";
                            parts.Add($"({qCol} >= {pS} AND {qCol} < {pE})");
                            sqlParams.Add((pS, startDt));
                            sqlParams.Add((pE, endDt));
                        }
                        catch { /* ignore invalid month */ }
                    }
                }
            }
        }
        else
        {
            var len = granularity == "year" ? 4 : 7;
            var expr = $"LEFT(REPLACE(LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(50)))), N'-', N'/'), {len})";
            var paramNames = new List<string>();
            foreach (var b in buckets)
            {
                var norm = CustomDatasetFieldHelper.ToEnglishDigits(b).Replace('-', '/');
                var pName = $"@{prefix}_dp_{paramIdx++}";
                paramNames.Add(pName);
                sqlParams.Add((pName, norm));
            }
            if (paramNames.Count > 0)
            {
                parts.Add($"{expr} IN ({string.Join(", ", paramNames)})");
            }
        }

        if (includeNullOrEmpty)
        {
            parts.Add($"({qCol} IS NULL OR LTRIM(RTRIM(CAST({qCol} AS NVARCHAR(50)))) = N'')");
        }

        if (parts.Count > 0)
        {
            whereClauses.Add($"({string.Join(" OR ", parts)})");
        }
    }

    public static Result<string> ValidateReadOnlySelectQuery(string? sqlQuery)
    {
        if (string.IsNullOrWhiteSpace(sqlQuery))
            return Result.Failure<string>("متن کوئری SQL نمی‌تواند خالی باشد.");

        var cleaned = sqlQuery.Trim();
        // Allow optional single trailing semicolon
        if (cleaned.EndsWith(';'))
            cleaned = cleaned.TrimEnd(';', ' ', '\t', '\r', '\n');

        // Strip SQL comments and string literals before structural keyword checks
        var strippedForValidation = StripSqlCommentsAndStringLiterals(cleaned);

        if (strippedForValidation.Contains(';'))
            return Result.Failure<string>("اجرای چند دستور هم‌زمان (وجود سمی‌کالن `;`) مجاز نیست.");

        if (!Regex.IsMatch(strippedForValidation, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase))
            return Result.Failure<string>("صرفاً دستورات خواندنی که با SELECT یا WITH شروع می‌شوند مجاز هستند.");

        var forbiddenMatch = ForbiddenSqlKeywordsRegex.Match(strippedForValidation);
        if (forbiddenMatch.Success)
            return Result.Failure<string>($"عبارت غیرمجاز «{forbiddenMatch.Value}» در کوئری خواندنی مجاز نیست.");

        if (Regex.IsMatch(strippedForValidation, @"\bORDER\s+BY\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(strippedForValidation, @"\bTOP\s*\(?\s*\d+|\bOFFSET\b|\bFOR\s+XML\b", RegexOptions.IgnoreCase))
        {
            return Result.Failure<string>("در کوئری‌های پایه بدون TOP/OFFSET از ORDER BY استفاده نکنید؛ مرتب‌سازی از تنظیمات گزارش اعمال می‌شود.");
        }

        return Result.Success(cleaned);
    }

    private static string StripSqlCommentsAndStringLiterals(string sql)
    {
        // Remove /* ... */ block comments, -- line comments, and replace '...' literals with ''
        var noBlockComments = Regex.Replace(sql, @"/\*[\s\S]*?\*/", " ");
        var noLineComments = Regex.Replace(noBlockComments, @"--[^\r\n]*", " ");
        var noStrings = Regex.Replace(noLineComments, @"N?'(?:''|[^'])*'", "''");
        return noStrings.Trim();
    }

    private static string WrapCustomQueryAsSubquery(string sanitizedSelectSql)
        => $"(\n{sanitizedSelectSql}\n) AS _sql_src";

    public static bool TryParseShamsiToGregorian(string? shamsi, out DateTime gregorian)
    {
        gregorian = default;
        if (string.IsNullOrWhiteSpace(shamsi)) return false;

        var clean = CustomDatasetFieldHelper.ToEnglishDigits(shamsi).Replace('-', '/');
        var parts = clean.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 3) return false;

        if (!int.TryParse(parts[0], out var y) ||
            !int.TryParse(parts[1], out var m) ||
            !int.TryParse(parts[2], out var d))
            return false;

        try
        {
            gregorian = PersianCal.ToDateTime(y, m, d, 0, 0, 0, 0);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal sealed record SqlDetailedColumnInfo(
        string ColumnName,
        string DataType,
        bool IsNullable,
        int? MaxLength,
        bool IsIdentity,
        bool IsComputed,
        bool IsPrimaryKey);

    private sealed class WriteOperationContext : IDisposable
    {
        public required SqlConnection Connection { get; init; }
        public required ReportDefinition Report { get; init; }
        public required CustomDatasetConfigJsonDto Config { get; init; }
        public required string TableExpression { get; init; }
        public required List<CustomDatasetColumnDto> ActiveColumns { get; init; }
        public required List<CustomDatasetColumnDto> PrimaryKeyColumns { get; init; }
        public required Dictionary<string, SqlDetailedColumnInfo> DetailedByColumn { get; init; }
        public CustomDatasetColumnDto? OfficeScopeColumn { get; init; }
        public required List<string> ScopeWhereClauses { get; init; }
        public required List<(string Name, object Value)> ScopeParameters { get; init; }
        public required int CommandTimeout { get; init; }

        public void Dispose() => Connection.Dispose();
    }

    private async Task<Result<WriteOperationContext>> PrepareWriteContextAsync(
        string reportCode,
        Guid userId,
        string? userRole,
        List<Guid>? userAssignedOfficeIds,
        string operation,
        CancellationToken ct)
    {
        var report = await _reportingRepository.GetReportDefinitionByCodeAsync(reportCode, ct);
        if (report == null)
            return Result.Failure<WriteOperationContext>($"گزارش با کد '{reportCode}' یافت نشد.");

        var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);
        if (!isAdmin && (!report.IsActive || report.IsExpired))
            return Result.Failure<WriteOperationContext>("دسترسی به این گزارش به دلیل پایان مهلت اعتبار یا غیرفعال بودن امکان‌پذیر نیست.");

        if (!isAdmin && !report.IsRoleAllowed(userRole))
            return Result.Failure<WriteOperationContext>("شما مجوز دسترسی به این گزارش را ندارید.");

        var config = JsonSerializer.Deserialize<CustomDatasetConfigJsonDto>(report.ConfigurationJson, JsonOptions);
        if (config?.SqlSource == null)
            return Result.Failure<WriteOperationContext>("این گزارش متصل به پایگاه داده SQL Server نیست.");

        var caps = EvaluateRowEditPermissions(config, userId, userRole);
        if (!caps.IsSupported || !caps.Enabled)
            return Result.Failure<WriteOperationContext>(caps.DisabledReason ?? "امکان تغییر سطرها برای این گزارش فعال نشده است.");

        var allowedOp = operation switch
        {
            "update" => caps.CanUpdate,
            "insert" => caps.CanInsert,
            "delete" => caps.CanDelete,
            _ => false
        };

        if (!allowedOp)
            return Result.Failure<WriteOperationContext>(caps.DisabledReason ?? "شما مجوز انجام این عملیات تغییر سطر را ندارید.");

        var connEntity = await _db.ExternalSqlConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == config.SqlSource.ConnectionId, ct);

        if (connEntity == null || !connEntity.IsActive)
            return Result.Failure<WriteOperationContext>("اتصال SQL Server مرتبط با این گزارش یافت نشد یا غیرفعال است.");

        var connResult = await OpenConnectionFromEntityAsync(connEntity, ct, readOnly: false);
        if (connResult.IsFailure)
            return Result.Failure<WriteOperationContext>(connResult.Error);

        var conn = connResult.Value!;
        try
        {
            var schemaName = config.SqlSource.SchemaName;
            var objectName = config.SqlSource.ObjectName;
            var objType = await ValidateObjectExistsAsync(conn, schemaName, objectName, ct);
            if (!string.Equals(objType, "TABLE", StringComparison.OrdinalIgnoreCase))
            {
                await conn.DisposeAsync();
                return Result.Failure<WriteOperationContext>("هدف عملیات تغییر سطر در SQL Server باید یک جدول (Table) معتبر باشد.");
            }

            var detailedCols = await GetDetailedTableMetadataAsync(conn, schemaName, objectName, ct);
            var detailedByCol = detailedCols.ToDictionary(c => c.ColumnName, c => c, StringComparer.OrdinalIgnoreCase);

            var activeColumns = config.Columns
                .Where(c => !string.IsNullOrWhiteSpace(c.OriginalHeader) && detailedByCol.ContainsKey(c.OriginalHeader))
                .ToList();

            var validByField = activeColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

            var pkNames = config.SqlSource.RowEditPolicy?.PrimaryKeyColumns?.Count > 0
                ? config.SqlSource.RowEditPolicy.PrimaryKeyColumns
                : detailedCols.Where(c => c.IsPrimaryKey).Select(c => c.ColumnName).ToList();

            var pkCols = new List<CustomDatasetColumnDto>();
            foreach (var pkName in pkNames)
            {
                var pkCol = activeColumns.FirstOrDefault(c => string.Equals(c.OriginalHeader, pkName, StringComparison.OrdinalIgnoreCase));
                if (pkCol == null || !detailedByCol.TryGetValue(pkName, out var pkMeta) || !pkMeta.IsPrimaryKey)
                {
                    await conn.DisposeAsync();
                    return Result.Failure<WriteOperationContext>($"کلید اصلی «{pkName}» در ساختار فعلی جدول یافت نشد. لطفاً ساختار ستون‌ها را همگام‌سازی کنید.");
                }
                pkCols.Add(pkCol);
            }

            if (pkCols.Count == 0)
            {
                await conn.DisposeAsync();
                return Result.Failure<WriteOperationContext>("جدول فاقد کلید اصلی معتبر است.");
            }

            var scopeWhere = new List<string> { "1=1" };
            var scopeParams = new List<(string Name, object Value)>();

            if (config.SqlSource.BaseFilters != null && config.SqlSource.BaseFilters.Count > 0)
            {
                ApplyBaseFilters(config.SqlSource.BaseFilters, activeColumns, validByField, scopeWhere, scopeParams);
            }

            CustomDatasetColumnDto? officeScopeCol = null;
            if (!string.IsNullOrWhiteSpace(config.SqlSource.OfficeScopeColumnName))
            {
                officeScopeCol = activeColumns.FirstOrDefault(c =>
                    c.FieldName.Equals(config.SqlSource.OfficeScopeColumnName, StringComparison.OrdinalIgnoreCase) ||
                    c.OriginalHeader.Equals(config.SqlSource.OfficeScopeColumnName, StringComparison.OrdinalIgnoreCase));

                if (userAssignedOfficeIds != null)
                {
                    if (officeScopeCol != null)
                        await ApplyOfficeScopingAsync(officeScopeCol, userAssignedOfficeIds, scopeWhere, scopeParams, ct);
                    else
                        scopeWhere.Add("1=0");
                }
            }

            return Result.Success(new WriteOperationContext
            {
                Connection = conn,
                Report = report,
                Config = config,
                TableExpression = $"{QuoteIdentifier(schemaName)}.{QuoteIdentifier(objectName)}",
                ActiveColumns = activeColumns,
                PrimaryKeyColumns = pkCols,
                DetailedByColumn = detailedByCol,
                OfficeScopeColumn = officeScopeCol,
                ScopeWhereClauses = scopeWhere,
                ScopeParameters = scopeParams,
                CommandTimeout = Math.Clamp(config.SqlSource.CommandTimeoutSeconds, 10, 120)
            });
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
    }

    private static Result<(List<string> Clauses, List<(string Name, object Value)> Params, string KeySummary)> BuildPrimaryKeyWhereClause(
        Dictionary<string, object?> keyValues,
        WriteOperationContext ctx)
    {
        if (keyValues == null || keyValues.Count == 0)
            return Result.Failure<(List<string>, List<(string, object)>, string)>("مقادیر کلید اصلی سطر ارسال نشده است.");

        var clauses = new List<string>();
        var sqlParams = new List<(string Name, object Value)>();
        var keyParts = new List<string>();

        int idx = 0;
        foreach (var pkCol in ctx.PrimaryKeyColumns)
        {
            if (!TryGetDictionaryValue(keyValues, pkCol.FieldName, pkCol.OriginalHeader, out var rawKey) || IsNullOrBlankInput(rawKey))
                return Result.Failure<(List<string>, List<(string, object)>, string)>($"مقدار کلید اصلی «{pkCol.PersianLabel}» ارسال نشده است.");

            var meta = ctx.DetailedByColumn[pkCol.OriginalHeader];
            var converted = ConvertInputToSqlValue(rawKey, meta, pkCol);
            if (converted.IsFailure)
                return Result.Failure<(List<string>, List<(string, object)>, string)>(converted.Error);

            if (converted.Value == DBNull.Value)
                return Result.Failure<(List<string>, List<(string, object)>, string)>($"کلید اصلی «{pkCol.PersianLabel}» نمی‌تواند خالی باشد.");

            var pName = $"@pk_{idx++}";
            clauses.Add($"{QuoteIdentifier(pkCol.OriginalHeader)} = {pName}");
            sqlParams.Add((pName, converted.Value!));
            keyParts.Add($"{pkCol.OriginalHeader}={converted.Value}");
        }

        return Result.Success((clauses, sqlParams, string.Join(";", keyParts)));
    }

    private static async Task<Result<(Dictionary<string, object?> RawRow, Dictionary<string, object?> FormattedRow)>> ReadSingleRowByWhereAsync(
        WriteOperationContext ctx,
        string whereSql,
        List<(string Name, object Value)> whereParams,
        SqlTransaction tx,
        CancellationToken ct)
    {
        var selectCols = string.Join(", ", ctx.ActiveColumns.Select(c => $"{QuoteIdentifier(c.OriginalHeader)} AS {QuoteIdentifier(c.FieldName)}"));
        await using var cmd = ctx.Connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandTimeout = ctx.CommandTimeout;
        cmd.CommandText = $"SELECT TOP (2) {selectCols} FROM {ctx.TableExpression} WHERE {whereSql};";
        AddParameters(cmd, whereParams);

        var rawRows = new List<Dictionary<string, object?>>();
        var formattedRows = new List<Dictionary<string, object?>>();

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var raw = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            var formatted = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ctx.ActiveColumns.Count; i++)
            {
                var col = ctx.ActiveColumns[i];
                if (reader.IsDBNull(i))
                {
                    raw[col.OriginalHeader] = null;
                    formatted[col.FieldName] = null;
                }
                else
                {
                    var val = reader.GetValue(i);
                    raw[col.OriginalHeader] = val;
                    formatted[col.FieldName] = CustomDatasetFieldHelper.FormatTypedValue(val, col.DataType);
                }
            }
            rawRows.Add(raw);
            formattedRows.Add(formatted);
        }

        if (rawRows.Count == 0)
            return Result.Failure<(Dictionary<string, object?>, Dictionary<string, object?>)>("رکورد مورد نظر یافت نشد یا خارج از محدوده دسترسی شماست.");

        if (rawRows.Count > 1)
            return Result.Failure<(Dictionary<string, object?>, Dictionary<string, object?>)>("کلید انتخاب‌شده بیش از یک سطر را مشخص می‌کند؛ عملیات برای جلوگیری از خطا لغو شد.");

        return Result.Success((rawRows[0], formattedRows[0]));
    }

    private async Task RecordSqlRowAuditLogAsync(
        WriteOperationContext ctx,
        Guid userId,
        string username,
        string action,
        string entityKeyId,
        Dictionary<string, object?>? oldValues,
        Dictionary<string, object?>? newValues,
        string affectedColumns,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct)
    {
        try
        {
            var entityName = $"{ctx.Report.Code}:{ctx.Config.SqlSource!.SchemaName}.{ctx.Config.SqlSource.ObjectName}";
            var log = AuditLog.Create(
                userId: userId == Guid.Empty ? null : userId,
                username: string.IsNullOrWhiteSpace(username) ? "unknown" : username,
                action: action,
                entityName: entityName,
                entityId: entityKeyId.Length > 200 ? entityKeyId[..200] : entityKeyId,
                oldValues: oldValues != null ? JsonSerializer.Serialize(oldValues, JsonOptions) : null,
                newValues: newValues != null ? JsonSerializer.Serialize(newValues, JsonOptions) : null,
                affectedColumns: affectedColumns,
                ipAddress: ipAddress,
                userAgent: userAgent);

            await _db.AuditLogs.AddAsync(log, ct);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist AuditLog for SQL Server row mutation on report '{ReportCode}'", ctx.Report.Code);
        }
    }

    private async Task<bool> IsOfficeValueAllowedAsync(
        object? value,
        List<Guid> userAssignedOfficeIds,
        CancellationToken ct)
    {
        if (userAssignedOfficeIds.Count == 0 || value == null || value == DBNull.Value)
            return false;

        var rawStr = value.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(rawStr))
            return false;

        var normEn = CustomDatasetFieldHelper.ToEnglishDigits(rawStr);
        var normFa = CustomDatasetFieldHelper.ToPersianDigits(rawStr);

        var offices = await _db.Offices
            .AsNoTracking()
            .Where(o => userAssignedOfficeIds.Contains(o.Id))
            .Select(o => new { o.Name, o.Code })
            .ToListAsync(ct);

        return offices.Any(o =>
            (!string.IsNullOrWhiteSpace(o.Name) &&
             (normEn.Contains(CustomDatasetFieldHelper.ToEnglishDigits(o.Name), StringComparison.OrdinalIgnoreCase) ||
              normFa.Contains(CustomDatasetFieldHelper.ToPersianDigits(o.Name), StringComparison.OrdinalIgnoreCase))) ||
            (!string.IsNullOrWhiteSpace(o.Code) &&
             normEn.Contains(CustomDatasetFieldHelper.ToEnglishDigits(o.Code), StringComparison.OrdinalIgnoreCase)));
    }

    private static CustomDatasetColumnDto? ResolveColumn(string fieldOrCol, List<CustomDatasetColumnDto> columns)
    {
        return columns.FirstOrDefault(c => string.Equals(c.FieldName, fieldOrCol, StringComparison.OrdinalIgnoreCase))
               ?? columns.FirstOrDefault(c => string.Equals(c.OriginalHeader, fieldOrCol, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryGetDictionaryValue(
        Dictionary<string, object?> dict,
        string fieldName,
        string originalHeader,
        out object? value)
    {
        if (dict.TryGetValue(fieldName, out value))
            return true;
        if (dict.TryGetValue(originalHeader, out value))
            return true;

        foreach (var kv in dict)
        {
            if (string.Equals(kv.Key, fieldName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kv.Key, originalHeader, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool IsNullOrBlankInput(object? raw)
    {
        if (raw == null || raw == DBNull.Value) return true;
        if (raw is JsonElement je)
        {
            if (je.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return true;
            if (je.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(je.GetString())) return true;
            return false;
        }
        return raw is string s && string.IsNullOrWhiteSpace(s);
    }

    internal static Result<object> ConvertInputToSqlValue(
        object? rawInput,
        SqlDetailedColumnInfo meta,
        CustomDatasetColumnDto col)
    {
        object? unwrapped = rawInput;
        if (rawInput is JsonElement je)
        {
            unwrapped = je.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number => je.TryGetInt64(out var l) ? l : je.GetDecimal(),
                JsonValueKind.String => je.GetString(),
                _ => je.ToString()
            };
        }

        if (unwrapped == null || unwrapped == DBNull.Value || (unwrapped is string str && string.IsNullOrWhiteSpace(str)))
        {
            if (!meta.IsNullable)
                return Result.Failure<object>($"مقدار فیلد «{col.PersianLabel}» نمی‌تواند خالی (NULL) باشد.");

            return Result.Success<object>(DBNull.Value);
        }

        var sqlType = meta.DataType.Trim().ToLowerInvariant();
        var rawText = unwrapped.ToString()?.Trim() ?? string.Empty;
        var enText = CustomDatasetFieldHelper.ToEnglishDigits(rawText);

        switch (sqlType)
        {
            case "bit":
                if (unwrapped is bool bv) return Result.Success<object>(bv);
                if (enText is "1" or "true" || rawText == "بله") return Result.Success<object>(true);
                if (enText is "0" or "false" || rawText == "خیر") return Result.Success<object>(false);
                return Result.Failure<object>($"مقدار فیلد بولی «{col.PersianLabel}» باید بله/خیر یا true/false باشد.");

            case "tinyint":
                if (byte.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var u8))
                    return Result.Success<object>(u8);
                return Result.Failure<object>($"مقدار فیلد «{col.PersianLabel}» باید یک عدد صحیح بین ۰ تا ۲۵۵ باشد.");

            case "smallint":
                if (short.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i16))
                    return Result.Success<object>(i16);
                return Result.Failure<object>($"مقدار فیلد «{col.PersianLabel}» عدد صحیح معتبر نیست.");

            case "int":
                if (int.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i32))
                    return Result.Success<object>(i32);
                return Result.Failure<object>($"مقدار فیلد «{col.PersianLabel}» عدد صحیح معتبر نیست.");

            case "bigint":
                if (long.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i64))
                    return Result.Success<object>(i64);
                return Result.Failure<object>($"مقدار فیلد «{col.PersianLabel}» عدد صحیح بزرگ معتبر نیست.");

            case "decimal":
            case "numeric":
            case "money":
            case "smallmoney":
                if (decimal.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var dec))
                    return Result.Success<object>(dec);
                return Result.Failure<object>($"مقدار فیلد عددی «{col.PersianLabel}» معتبر نیست.");

            case "float":
            case "real":
                if (double.TryParse(Regex.Replace(enText, @"[,،٬\s]", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var dbl))
                    return Result.Success<object>(sqlType == "real" ? (float)dbl : dbl);
                return Result.Failure<object>($"مقدار فیلد اعشاری «{col.PersianLabel}» معتبر نیست.");

            case "uniqueidentifier":
                if (Guid.TryParse(enText, out var guidVal))
                    return Result.Success<object>(guidVal);
                return Result.Failure<object>($"مقدار شناسه GUID برای فیلد «{col.PersianLabel}» معتبر نیست.");

            case "date":
            case "datetime":
            case "datetime2":
            case "smalldatetime":
            case "datetimeoffset":
                if (unwrapped is DateTime dtVal)
                    return Result.Success<object>(sqlType == "datetimeoffset" ? (object)new DateTimeOffset(dtVal) : dtVal);

                // First check Shamsi YYYY/MM/DD or YYYY-MM-DD (year 1200..1600)
                var cleanDate = enText.Replace('-', '/');
                var segs = cleanDate.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segs.Length == 3 && int.TryParse(segs[0], out var jy) && jy is >= 1200 and <= 1600 &&
                    TryParseShamsiToGregorian(cleanDate, out var shamsiDt))
                {
                    return Result.Success<object>(sqlType == "datetimeoffset" ? (object)new DateTimeOffset(shamsiDt) : shamsiDt);
                }

                if (DateTime.TryParse(enText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var isoDt))
                    return Result.Success<object>(sqlType == "datetimeoffset" ? (object)new DateTimeOffset(isoDt) : isoDt);

                return Result.Failure<object>($"فرمت تاریخ فیلد «{col.PersianLabel}» معتبر نیست (فرمت مجاز شمسی: ۱۴۰۵/۰۱/۱۵).");

            default:
                if (meta.MaxLength.HasValue && meta.MaxLength.Value > 0 && rawText.Length > meta.MaxLength.Value)
                    return Result.Failure<object>($"طول متن فیلد «{col.PersianLabel}» نمی‌تواند بیش از {meta.MaxLength.Value} کاراکتر باشد.");

                return Result.Success<object>(rawText);
        }
    }

    internal static bool IsReadOnlySqlType(string? sqlDataType)
    {
        if (string.IsNullOrWhiteSpace(sqlDataType)) return false;
        var lower = sqlDataType.Trim().ToLowerInvariant();
        return lower is "timestamp" or "rowversion" or "varbinary" or "binary" or "image" or "sql_variant" or "hierarchyid" or "geometry" or "geography";
    }

    private static List<CustomDatasetColumnDto> BuildInferredColumns(
        List<(string ColumnName, string DataType)> sqlColumns,
        List<Dictionary<string, object?>> rawRows,
        List<SqlDetailedColumnInfo>? detailedColumns = null)
    {
        var detailByName = detailedColumns?.ToDictionary(d => d.ColumnName, d => d, StringComparer.OrdinalIgnoreCase)
                           ?? new Dictionary<string, SqlDetailedColumnInfo>(StringComparer.OrdinalIgnoreCase);

        var columns = new List<CustomDatasetColumnDto>();
        int colIndex = 1;
        foreach (var (colName, sqlType) in sqlColumns)
        {
            var fieldName = $"c_{colIndex:00}";
            var sampleValues = new List<string>();
            foreach (var r in rawRows)
            {
                if (r.TryGetValue(colName, out var val) && val != null)
                {
                    var formatted = CustomDatasetFieldHelper.FormatSampleCellValue(val, "string")?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(formatted) && !sampleValues.Contains(formatted))
                    {
                        sampleValues.Add(formatted);
                        if (sampleValues.Count >= 5) break;
                    }
                }
            }

            var dataType = CustomDatasetFieldHelper.InferDataType(colName, sampleValues, sqlType);
            var isCurrency = dataType == "currency";
            var isIdOrYear = dataType is "id" or "year";
            detailByName.TryGetValue(colName, out var meta);

            columns.Add(new CustomDatasetColumnDto
            {
                FieldName = fieldName,
                OriginalHeader = colName,
                PersianLabel = colName,
                DataType = dataType,
                IsVisible = true,
                IsSortable = true,
                HasAggregateSum = isCurrency,
                Aggregate = isCurrency ? "Sum" : null,
                Alignment = isCurrency ? "left" : (isIdOrYear || dataType == "date" ? "center" : "right"),
                DisplayOrder = colIndex,
                SampleValues = sampleValues.Take(3).ToList(),
                IsPrimaryKey = meta?.IsPrimaryKey ?? false,
                IsIdentity = meta?.IsIdentity ?? false,
                IsComputed = meta?.IsComputed ?? false,
                IsNullable = meta?.IsNullable ?? true,
                IsEditable = false,
                SqlDataType = meta?.DataType ?? sqlType,
                MaxLength = meta?.MaxLength
            });

            colIndex++;
        }

        return columns;
    }

    private async Task<Result<SqlConnection>> OpenValidatedConnectionAsync(Guid connectionId, CancellationToken ct, bool readOnly = true)
    {
        var connEntity = await _db.ExternalSqlConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == connectionId, ct);

        if (connEntity == null || !connEntity.IsActive)
            return Result.Failure<SqlConnection>("اتصال SQL Server انتخاب شده یافت نشد یا غیرفعال است.");

        return await OpenConnectionFromEntityAsync(connEntity, ct, readOnly);
    }

    private async Task<Result<SqlConnection>> OpenConnectionFromEntityAsync(ExternalSqlConnection entity, CancellationToken ct, bool readOnly = true)
    {
        try
        {
            var password = UnprotectSafely(entity.EncryptedPassword);
            var connStr = BuildConnectionString(
                entity.ServerAddress,
                entity.Port,
                entity.DatabaseName,
                entity.AuthType,
                entity.Username,
                password,
                entity.EncryptConnection,
                entity.TrustServerCertificate,
                entity.ConnectionTimeoutSeconds,
                readOnly);

            var conn = new SqlConnection(connStr);
            await conn.OpenAsync(ct);
            return Result.Success(conn);
        }
        catch (Exception ex)
        {
            return Result.Failure<SqlConnection>(TranslateSqlExceptionMessage(ex));
        }
    }

    private string? UnprotectSafely(string? encrypted)
    {
        if (string.IsNullOrEmpty(encrypted)) return null;
        return _protector.Unprotect(encrypted);
    }

    public static string BuildConnectionString(
        string serverAddress,
        int? port,
        string databaseName,
        string authType,
        string? username,
        string? password,
        bool encryptConnection,
        bool trustServerCertificate,
        int timeoutSeconds,
        bool readOnly = true)
    {
        var dataSource = serverAddress.Trim();
        if (port.HasValue && port.Value > 0 && !dataSource.Contains(','))
        {
            dataSource = $"{dataSource},{port.Value}";
        }

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = dataSource,
            InitialCatalog = databaseName.Trim(),
            Encrypt = encryptConnection,
            TrustServerCertificate = trustServerCertificate,
            ConnectTimeout = Math.Clamp(timeoutSeconds, 5, 60),
            ApplicationIntent = readOnly ? ApplicationIntent.ReadOnly : ApplicationIntent.ReadWrite,
            Pooling = true
        };

        if (string.Equals(authType?.Trim(), "WindowsAuth", StringComparison.OrdinalIgnoreCase))
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            builder.IntegratedSecurity = false;
            builder.UserID = username?.Trim() ?? string.Empty;
            builder.Password = password ?? string.Empty;
        }

        return builder.ConnectionString;
    }

    private static async Task<List<SqlDetailedColumnInfo>> GetDetailedTableMetadataAsync(
        SqlConnection conn,
        string schemaName,
        string objectName,
        CancellationToken ct)
    {
        var result = new List<SqlDetailedColumnInfo>();
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT
                    c.name AS ColumnName,
                    t.name AS DataType,
                    c.is_nullable AS IsNullable,
                    CASE
                        WHEN t.name IN ('nvarchar', 'nchar') AND c.max_length > 0 THEN c.max_length / 2
                        WHEN t.name IN ('varchar', 'char') AND c.max_length > 0 THEN c.max_length
                        ELSE NULL
                    END AS MaxCharLength,
                    c.is_identity AS IsIdentity,
                    c.is_computed AS IsComputed,
                    CAST(CASE WHEN pk.column_id IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsPrimaryKey
                FROM sys.columns c
                INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
                INNER JOIN sys.objects o ON c.object_id = o.object_id
                INNER JOIN sys.schemas s ON o.schema_id = s.schema_id
                LEFT JOIN (
                    SELECT ic.object_id, ic.column_id
                    FROM sys.index_columns ic
                    INNER JOIN sys.indexes i ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                    WHERE i.is_primary_key = 1
                ) pk ON pk.object_id = c.object_id AND pk.column_id = c.column_id
                WHERE s.name = @SchemaName AND o.name = @ObjectName
                ORDER BY c.column_id;";
            cmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
            cmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                result.Add(new SqlDetailedColumnInfo(
                    ColumnName: reader.GetString(0),
                    DataType: reader.GetString(1),
                    IsNullable: reader.GetBoolean(2),
                    MaxLength: reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    IsIdentity: reader.GetBoolean(4),
                    IsComputed: reader.GetBoolean(5),
                    IsPrimaryKey: reader.GetBoolean(6)));
            }

            if (result.Count > 0)
                return result;
        }
        catch
        {
            result.Clear();
        }

        // Fallback to INFORMATION_SCHEMA when sys.* catalog views are restricted
        var pkSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            await using var pkCmd = conn.CreateCommand();
            pkCmd.CommandText = @"
                SELECT kcu.COLUMN_NAME
                FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
                    ON tc.CONSTRAINT_NAME = kcu.CONSTRAINT_NAME
                   AND tc.TABLE_SCHEMA = kcu.TABLE_SCHEMA
                   AND tc.TABLE_NAME = kcu.TABLE_NAME
                WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
                  AND tc.TABLE_SCHEMA = @SchemaName
                  AND tc.TABLE_NAME = @ObjectName;";
            pkCmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
            pkCmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));
            await using var pkReader = await pkCmd.ExecuteReaderAsync(ct);
            while (await pkReader.ReadAsync(ct))
            {
                pkSet.Add(pkReader.GetString(0));
            }
        }
        catch
        {
            // Ignore PK fallback failure
        }

        await using var colCmd = conn.CreateCommand();
        colCmd.CommandText = @"
            SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @SchemaName AND TABLE_NAME = @ObjectName
            ORDER BY ORDINAL_POSITION;";
        colCmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
        colCmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));

        await using var colReader = await colCmd.ExecuteReaderAsync(ct);
        while (await colReader.ReadAsync(ct))
        {
            var colName = colReader.GetString(0);
            var dataType = colReader.GetString(1);
            var isNullable = string.Equals(colReader.GetString(2), "YES", StringComparison.OrdinalIgnoreCase);
            int? maxLen = colReader.IsDBNull(3) ? null : colReader.GetInt32(3);
            if (maxLen <= 0) maxLen = null;

            result.Add(new SqlDetailedColumnInfo(
                ColumnName: colName,
                DataType: dataType,
                IsNullable: isNullable,
                MaxLength: maxLen,
                IsIdentity: false,
                IsComputed: false,
                IsPrimaryKey: pkSet.Contains(colName)));
        }

        return result;
    }

    private static async Task<string?> ValidateObjectExistsAsync(
        SqlConnection conn,
        string schemaName,
        string objectName,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT TOP 1 CASE WHEN TABLE_TYPE = 'VIEW' THEN 'VIEW' ELSE 'TABLE' END
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = @SchemaName AND TABLE_NAME = @ObjectName AND TABLE_TYPE IN ('BASE TABLE', 'VIEW');";
        cmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
        cmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));
        var res = await cmd.ExecuteScalarAsync(ct);
        return res?.ToString();
    }

    private static async Task<List<(string ColumnName, string DataType)>> GetObjectColumnsAsync(
        SqlConnection conn,
        string schemaName,
        string objectName,
        CancellationToken ct)
    {
        var cols = new List<(string, string)>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT COLUMN_NAME, DATA_TYPE
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @SchemaName AND TABLE_NAME = @ObjectName
            ORDER BY ORDINAL_POSITION;";
        cmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
        cmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            cols.Add((reader.GetString(0), reader.GetString(1)));
        }
        return cols;
    }

    private static async Task<List<(string ColumnName, string DataType)>> GetCustomQueryColumnsAsync(
        SqlConnection conn,
        string sourceExpr,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT TOP (0) * FROM {sourceExpr};";
        cmd.CommandTimeout = 20;

        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SchemaOnly, ct);
        var cols = new List<(string ColumnName, string DataType)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var schemaTable = reader.GetSchemaTable();
        if (schemaTable != null)
        {
            foreach (DataRow row in schemaTable.Rows)
            {
                var name = row["ColumnName"]?.ToString();
                if (string.IsNullOrWhiteSpace(name))
                    throw new InvalidOperationException("تمامی ستون‌های کوئری SELECT باید دارای نام یا Alias باشند.");
                if (!seen.Add(name))
                    throw new InvalidOperationException($"نام ستون تکراری «{name}» در کوئری SELECT وجود دارد. لطفاً با AS نام یکتا تعیین کنید.");

                var dataTypeName = row["DataTypeName"]?.ToString() ?? "nvarchar";
                cols.Add((name, dataTypeName));
            }
        }
        else
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var name = reader.GetName(i);
                if (string.IsNullOrWhiteSpace(name))
                    throw new InvalidOperationException("تمامی ستون‌های کوئری SELECT باید دارای نام یا Alias باشند.");
                if (!seen.Add(name))
                    throw new InvalidOperationException($"نام ستون تکراری «{name}» در کوئری SELECT وجود دارد.");
                cols.Add((name, reader.GetDataTypeName(i)));
            }
        }

        return cols;
    }

    private static async Task<long> EstimateObjectRowCountAsync(
        SqlConnection conn,
        string schemaName,
        string objectName,
        long fallbackCount,
        CancellationToken ct)
    {
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT SUM(p.rows)
                FROM sys.partitions p
                INNER JOIN sys.objects o ON p.object_id = o.object_id
                INNER JOIN sys.schemas s ON o.schema_id = s.schema_id
                WHERE s.name = @SchemaName AND o.name = @ObjectName AND p.index_id IN (0, 1);";
            cmd.Parameters.Add(new SqlParameter("@SchemaName", schemaName));
            cmd.Parameters.Add(new SqlParameter("@ObjectName", objectName));
            var res = await cmd.ExecuteScalarAsync(ct);
            if (res != null && res != DBNull.Value)
                return Convert.ToInt64(res);
        }
        catch
        {
            // Views or restricted permissions fall back gracefully
        }

        return fallbackCount;
    }

    public static string QuoteIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            throw new ArgumentException("شناسه جدول یا ستون نمی‌تواند خالی باشد.", nameof(identifier));

        return "[" + identifier.Replace("]", "]]") + "]";
    }

    private static void AddParameters(SqlCommand cmd, List<(string Name, object Value)> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            cmd.Parameters.Add(new SqlParameter(name, value ?? DBNull.Value));
        }
    }

    private static ExternalSqlConnectionDto MapToDto(ExternalSqlConnection c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        ServerAddress = c.ServerAddress,
        Port = c.Port,
        DatabaseName = c.DatabaseName,
        AuthType = c.AuthType,
        Username = c.Username,
        HasPassword = !string.IsNullOrEmpty(c.EncryptedPassword),
        EncryptConnection = c.EncryptConnection,
        TrustServerCertificate = c.TrustServerCertificate,
        ConnectionTimeoutSeconds = c.ConnectionTimeoutSeconds,
        IsActive = c.IsActive,
        LastTestedAt = c.LastTestedAt,
        LastTestSuccess = c.LastTestSuccess,
        CreatedAt = c.CreatedAt,
        UpdatedAt = c.UpdatedAt
    };

    private static string TranslateSqlExceptionMessage(Exception ex)
    {
        if (ex is SqlException sqlEx)
        {
            return sqlEx.Number switch
            {
                18456 => "احراز هویت ناموفق بود؛ نام کاربری یا رمز عبور SQL Server صحیح نیست.",
                4060 => "پایگاه داده مشخص‌شده در سرور SQL Server یافت نشد یا دسترسی به آن مجاز نیست.",
                -2 => "زمان انتظار برای اتصال یا اجرای کوئری در SQL Server به پایان رسید (Timeout).",
                53 or 2 or 26 or 10060 or 10061 => "امکان برقراری ارتباط شبکه‌ای با سرور SQL Server وجود ندارد. آدرس سرور، پورت و فایروال را بررسی کنید.",
                229 => "دسترسی انجام عملیات (SELECT/UPDATE/INSERT/DELETE) برای این جدول در SQL Server وجود ندارد.",
                230 => "دسترسی ویرایش یا خواندن ستون مورد نظر در SQL Server مسدود است.",
                515 => "وارد کردن مقدار برای یکی از ستون‌های الزامی (NOT NULL) جدول ضروری است.",
                547 => "خطای محدودیت کلید خارجی یا شرط جدول (Constraint/FK Violation) در SQL Server.",
                2601 or 2627 => "مقدار وارد شده با رکورد تکراری (کلید یکتا / Primary Key) تداخل دارد.",
                2628 or 8152 => "طول متن وارد شده بیشتر از ظرفیت مجاز ستون در SQL Server است.",
                _ => $"خطای SQL Server (کد {sqlEx.Number}): {sqlEx.Message}"
            };
        }

        return $"خطا در ارتباط با SQL Server: {ex.Message}";
    }

    #endregion
}
