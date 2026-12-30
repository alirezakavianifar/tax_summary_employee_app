using System.Collections.Generic;

namespace TaxSummary.Application.DTOs.Reporting;

public class CustomDatasetColumnDto
{
    public string FieldName { get; set; } = string.Empty;
    public string OriginalHeader { get; set; } = string.Empty;
    public string PersianLabel { get; set; } = string.Empty;
    public string DataType { get; set; } = "string"; // "string", "currency", "number", "id", "year", "badge", "date"
    public bool IsVisible { get; set; } = true;
    public bool IsSortable { get; set; } = true;
    public bool HasAggregateSum { get; set; }
    public string? Aggregate { get; set; } // "Sum", "Average", "Count", null
    public string Alignment { get; set; } = "right"; // "right", "center", "left"
    public int DisplayOrder { get; set; }
    public List<string> SampleValues { get; set; } = new();
    public bool IsPrimaryKey { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsComputed { get; set; }
    public bool IsNullable { get; set; } = true;
    public bool IsEditable { get; set; }
    public string? SqlDataType { get; set; }
    public int? MaxLength { get; set; }
}

public class ExcelInspectionResultDto
{
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public List<string> SheetNames { get; set; } = new();
    public string SelectedSheet { get; set; } = string.Empty;
    public int TotalEstimatedRows { get; set; }
    public string SuggestedReportCode { get; set; } = string.Empty;
    public string SuggestedReportTitle { get; set; } = string.Empty;
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public List<Dictionary<string, object?>> SampleRows { get; set; } = new();
}

public class CreateCustomDatasetRequestDto
{
    public string ReportCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DomainSource { get; set; } // Enforced category ID
    public string? SheetName { get; set; }
    public int HeaderRowIndex { get; set; } = 1;
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public List<string> QuickFilterColumns { get; set; } = new();
    public string? DefaultSortField { get; set; }
    public bool DefaultSortDescending { get; set; }
    public string? RequiredRole { get; set; }
    public int? ValidityDays { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public ReportViewSettingsDto? ViewSettings { get; set; }
}

public class TweakCustomReportRequestDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? DomainSource { get; set; }
    public string? RequiredRole { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? ValidityDays { get; set; }
    public string? DefaultSortField { get; set; }
    public bool DefaultSortDescending { get; set; }
    public List<string> QuickFilterColumns { get; set; } = new();
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public List<DynamicFilterConditionDto>? BaseFilters { get; set; }
    public string? OfficeScopeColumnName { get; set; }
    public string? CustomSqlQuery { get; set; }
    public PivotQueryRequestDto? DefaultPivotConfig { get; set; }
    public ReportViewSettingsDto? ViewSettings { get; set; }
    public SqlRowEditPolicyDto? RowEditPolicy { get; set; }
}

public class CustomDatasetConfigJsonDto
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string SourceType { get; set; } = "Excel"; // "Excel" | "SqlServer"
    public SqlServerReportSourceConfigDto? SqlSource { get; set; }
    public string DatasetTableName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string UploadedSheetName { get; set; } = string.Empty;
    public int TotalRowCount { get; set; }
    public int DomainSource { get; set; }
    public string? RequiredRole { get; set; }
    public string? DefaultSortField { get; set; }
    public bool DefaultSortDescending { get; set; }
    public List<string> QuickFilterColumns { get; set; } = new();
    public List<CustomDatasetColumnDto> Columns { get; set; } = new();
    public PivotQueryRequestDto? DefaultPivotConfig { get; set; }
    public ReportViewSettingsDto? ViewSettings { get; set; }
    public SqlRowEditPolicyDto? RowEditPolicy { get; set; }
}

public class ReportViewSettingsDto
{
    /// <summary>
    /// نمایش تب جدول محوری (Pivot): null = تشخیص خودکار (پیش‌فرض فعال)، true = نمایش اجباری، false = عدم نمایش
    /// </summary>
    public bool? ShowPivotTab { get; set; }

    /// <summary>
    /// نمایش تب ارزیابی عملکرد و کارنامه: null = تشخیص خودکار، true = نمایش اجباری، false = عدم نمایش
    /// </summary>
    public bool? ShowPerformanceTab { get; set; }

    /// <summary>
    /// نمایش تب داشبورد شاخص‌های کلیدی عملکرد (KPI): null = تشخیص خودکار، true = نمایش اجباری، false = عدم نمایش
    /// </summary>
    public bool? ShowExecutiveKpiTab { get; set; }

    /// <summary>
    /// نمایش تب خلاصه آماری و نمودار SQL Server: null = تشخیص خودکار، true = نمایش اجباری، false = عدم نمایش
    /// </summary>
    public bool? ShowSqlSummaryTab { get; set; }

    /// <summary>
    /// نمایش تب سلسله‌مراتبی تفکیک مودیان (نمای سه‌مرحله‌ای سنیم مشابه main5): true = فعال، false/null = غیرفعال
    /// </summary>
    public bool? ShowTaxpayerDrilldownTab { get; set; }

    /// <summary>
    /// پیکربندی نگاشت ستون‌ها و قوانین تفکیک برای نمای سه‌مرحله‌ای مودیان
    /// </summary>
    public TaxpayerDrilldownConfigDto? TaxpayerDrilldownConfig { get; set; }

    /// <summary>
    /// نوع کارنامه ارزیابی عملکرد: "auto" | "auditor" | "decree" | "office" | "none"
    /// </summary>
    public string ActorMode { get; set; } = "auto";

    /// <summary>
    /// تنظیمات اختیاری ظاهر و جلوه‌های بصری کارت و جدول گزارش
    /// </summary>
    public ReportVisualSettingsDto? VisualSettings { get; set; }

    /// <summary>
    /// پیکربندی اختیاری تخصیص و بازنویسی شاخص‌های ارزیابی عملکرد SRS (ماتریس ۸×۷) برای این گزارش
    /// </summary>
    public ReportSrsMetricsConfigDto? SrsMetricsConfig { get; set; }

    /// <summary>
    /// بازنویسی اختیاری عناوین و برچسب‌های رابط کاربری گزارش (ویرایش درجا توسط مدیر)
    /// </summary>
    public Dictionary<string, string>? CustomLabels { get; set; }

    /// <summary>
    /// ستون اختیاری برای استخراج تاریخ آخرین بروزرسانی داده (null = تشخیص خودکار، "none" = غیرفعال، یا نام فیلد ستون)
    /// </summary>
    public string? UpdateDateField { get; set; }
}

public class ReportSrsMetricsConfigDto
{
    /// <summary>
    /// فعال بودن تخصیص اختصاصی شاخص‌های SRS برای این گزارش (false = وراثت از تنظیمات سراسری)
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// شاخص‌های فعال (FR-01 تا FR-08). لیست خالی به معنای فعال بودن همه شاخص‌ها است.
    /// </summary>
    public List<string> EnabledIndicators { get; set; } = new();

    /// <summary>
    /// دسته‌بندی‌های مالیاتی فعال (۷ گروه). لیست خالی به معنای فعال بودن همه گروه‌ها است.
    /// </summary>
    public List<string> EnabledCategories { get; set; } = new();

    /// <summary>
    /// بازنویسی اختیاری اوزان ماتریس ۸×۷ فقط برای سلول‌های تغییریافته نسبت به تنظیمات سراسری
    /// </summary>
    public Dictionary<string, Dictionary<string, decimal>>? CustomWeightsMatrix { get; set; }

    /// <summary>
    /// بازنویسی اختیاری آستانه‌های محاسبه (null = استفاده از مقدار سراسری)
    /// </summary>
    public decimal? GrowthThresholdLegalEntity { get; set; }
    public decimal? GrowthThresholdIndividual { get; set; }
    public decimal? AdjustmentThreshold { get; set; }
    public decimal? DailyDelayPenalty { get; set; }
}

public class TaxpayerDrilldownConfigDto
{
    public string? TinField { get; set; }
    public string? TaxpayerNameField { get; set; }
    public string? OfficeField { get; set; }
    public string? TaxSourceField { get; set; }
    public string? FiscalYearField { get; set; }
    public string? PeriodField { get; set; }
    public string? StatusField { get; set; }
    public string? PrincipalBalanceField { get; set; }
    public string? TotalBalanceField { get; set; }

    public string GroupALabel { get; set; } = "قطعی صادر / ابلاغ شده";
    public string GroupBLabel { get; set; } = "سایر وضعیت‌ها (دادرسی)";
    public List<string> GroupAStatusKeywords { get; set; } = new() { "قطعی صادر شده", "قطعی ابلاغ شده" };

    public List<string> SummaryColumns { get; set; } = new();
    public List<string> GroupAColumns { get; set; } = new();
    public List<string> GroupBColumns { get; set; } = new();
}

public class ReportVisualSettingsDto
{
    public string? ColorTheme { get; set; } // "auto" | "blue" | "emerald" | "purple" | "amber" | "rose" | "cyan" | "indigo" | "slate"
    public string? CardStyle { get; set; }  // "classic" | "top-banner" | "glass" | "elevated" | "left-accent"
    public string? HoverEffect { get; set; } // "none" | "subtle-lift" | "shimmer" | "glow" | "pulse-ring"
    public string? IconName { get; set; }
    public bool? ShowLiveBeacon { get; set; }
    public string? TableDensity { get; set; } // "compact" | "normal" | "comfortable"
    public bool? ShowDataBars { get; set; }
    public bool? SemanticBadges { get; set; }
    public string? RowHighlightMode { get; set; } // "zebra" | "clean" | "spotlight"
    public string? TableHeaderBg { get; set; }    // Optional hex color (e.g., "#0f172a")
    public string? TableHeaderText { get; set; }  // Optional hex color; auto-contrast if omitted
}
