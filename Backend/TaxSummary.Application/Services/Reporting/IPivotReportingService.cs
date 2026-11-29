using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Domain.Common;

namespace TaxSummary.Application.Services.Reporting;

/// <summary>
/// Service contract for Excel-like multi-dimensional Pivot execution, slicer value lookups, and RTL Excel Pivot export
/// across System, Excel custom dataset, and live SQL Server reports.
/// </summary>
public interface IPivotReportingService
{
    Task<Result<PivotExecutionResultDto>> ExecutePivotAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<List<string>>> GetFieldDistinctValuesAsync(
        string reportCode,
        PivotFieldValuesRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<byte[]>> ExportPivotToExcelAsync(
        string reportCode,
        PivotQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);
}
