using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Domain.Common;

namespace TaxSummary.Application.Services.Reporting;

public interface ITaxpayerDrilldownService
{
    Task<Result<TaxpayerDirectoryResultDto>> GetDirectoryAsync(
        string reportCode,
        TaxpayerDirectoryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<TaxpayerSummaryResultDto>> GetSummaryAsync(
        string reportCode,
        TaxpayerSummaryQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<TaxpayerDetailResultDto>> GetDetailsAsync(
        string reportCode,
        TaxpayerDetailQueryRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    Task<Result<(byte[] Content, string FileName)>> ExportCsvAsync(
        string reportCode,
        TaxpayerDrilldownExportRequestDto request,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);
}
