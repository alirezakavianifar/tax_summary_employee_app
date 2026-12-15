using System.Collections.Generic;

namespace TaxSummary.Application.DTOs.Reporting;

public class TaxpayerDrilldownStatsDto
{
    public int TotalCases { get; set; }
    public int UniqueTaxpayers { get; set; }
    public int GroupACount { get; set; }
    public int GroupBCount { get; set; }
    public decimal TotalPrincipalBalance { get; set; }
    public decimal TotalBalanceWithOrder { get; set; }
    public string GroupALabel { get; set; } = "قطعی صادر / ابلاغ شده";
    public string GroupBLabel { get; set; } = "سایر وضعیت‌ها (دادرسی)";
}

public class TaxpayerDirectoryQueryRequestDto
{
    public string? SearchTerm { get; set; }
    public string? OfficeFilter { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; } = true;
}

public class TaxpayerDirectoryItemDto
{
    public string Office { get; set; } = "-";
    public string TaxpayerName { get; set; } = "بدون نام";
    public string Tin { get; set; } = "بدون-تین";
    public int TotalCount { get; set; }
    public int GroupACount { get; set; }
    public int GroupBCount { get; set; }
    public decimal PrincipalBalanceSum { get; set; }
    public decimal TotalBalanceSum { get; set; }
}

public class TaxpayerDirectoryResultDto
{
    public TaxpayerDrilldownStatsDto Stats { get; set; } = new();
    public List<TaxpayerDirectoryItemDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public int TotalPages { get; set; } = 1;
    public List<string> AvailableOffices { get; set; } = new();
    public TaxpayerDrilldownConfigDto ResolvedConfig { get; set; } = new();
}

public class TaxpayerSummaryQueryRequestDto
{
    public string? SelectedTin { get; set; }
    public string? SelectedOffice { get; set; }
    public string? SearchTerm { get; set; }
    public string? OfficeFilter { get; set; }
    public string? TaxSourceFilter { get; set; }
    public string? FiscalYearFilter { get; set; }
    public string? StatusFilter { get; set; } // "__GROUP_A__", "__GROUP_B__", or exact status value
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; }
}

public class TaxpayerBannerDto
{
    public string Tin { get; set; } = string.Empty;
    public string TaxpayerName { get; set; } = "بدون نام";
    public string Office { get; set; } = "-";
    public int TotalCount { get; set; }
    public int GroupACount { get; set; }
    public int GroupBCount { get; set; }
}

public class TaxpayerSummaryFilterOptionsDto
{
    public List<string> Offices { get; set; } = new();
    public List<string> TaxSources { get; set; } = new();
    public List<string> FiscalYears { get; set; } = new();
    public List<string> Statuses { get; set; } = new();
}

public class TaxpayerSummaryResultDto
{
    public TaxpayerDrilldownStatsDto Stats { get; set; } = new();
    public TaxpayerBannerDto? TaxpayerBanner { get; set; }
    public List<ReportColumnMetadataDto> Columns { get; set; } = new();
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public int TotalPages { get; set; } = 1;
    public TaxpayerSummaryFilterOptionsDto FilterOptions { get; set; } = new();
    public TaxpayerDrilldownConfigDto ResolvedConfig { get; set; } = new();
}

public class TaxpayerDetailQueryRequestDto
{
    public string Tin { get; set; } = string.Empty;
    public string? Office { get; set; }
    public string? TaxSource { get; set; }
    public string? FiscalYear { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 500;
}

public class TaxpayerDetailCriteriaDto
{
    public string Tin { get; set; } = string.Empty;
    public string Office { get; set; } = "-";
    public string TaxSource { get; set; } = "-";
    public string FiscalYear { get; set; } = "-";
    public string TaxpayerName { get; set; } = "بدون نام";
    public int TotalMatched { get; set; }
    public int GroupACount { get; set; }
    public int GroupBCount { get; set; }
}

public class TaxpayerDetailResultDto
{
    public TaxpayerDrilldownStatsDto Stats { get; set; } = new();
    public TaxpayerDetailCriteriaDto Criteria { get; set; } = new();
    public string GroupALabel { get; set; } = "قطعی صادر / ابلاغ شده";
    public string GroupBLabel { get; set; } = "سایر وضعیت‌ها (دادرسی)";
    public List<ReportColumnMetadataDto> GroupAColumns { get; set; } = new();
    public List<ReportColumnMetadataDto> GroupBColumns { get; set; } = new();
    public List<Dictionary<string, object?>> GroupARows { get; set; } = new();
    public List<Dictionary<string, object?>> GroupBRows { get; set; } = new();
    public TaxpayerDrilldownConfigDto ResolvedConfig { get; set; } = new();
}

public class TaxpayerDrilldownExportRequestDto
{
    public string ViewType { get; set; } = "summary"; // "directory" | "summary" | "groupA" | "groupB"
    public TaxpayerDirectoryQueryRequestDto? DirectoryQuery { get; set; }
    public TaxpayerSummaryQueryRequestDto? SummaryQuery { get; set; }
    public TaxpayerDetailQueryRequestDto? DetailQuery { get; set; }
}
