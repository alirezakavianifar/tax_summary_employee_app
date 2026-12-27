using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Enums;

namespace TaxSummary.Application.Services.Reporting;

/// <summary>
/// Service contract for Executive KPI Dashboard, standard report catalog, and parametric report execution
/// </summary>
public interface IExecutiveReportingService
{
    /// <summary>
    /// دریافت داشبورد جامع شاخص‌های کلیدی عملکرد (KPI) با اعمال فیلتر سال مالی و دفاتر مجاز کاربر
    /// </summary>
    Task<Result<ExecutiveDashboardDto>> GetExecutiveDashboardOverviewAsync(
        DashboardFilterDto filter, 
        List<Guid>? userAssignedOfficeIds,
        CancellationToken ct = default);

    /// <summary>
    /// اجرای گزارش استاندارد بر اساس کد یکتا با صفحه‌بندی، مرتب‌سازی و محاسبه ردیف تجمیعی (جمع و میانگین)
    /// </summary>
    Task<Result<ReportExecutionResultDto>> ExecuteStandardReportAsync(
        string reportCode, 
        ReportFilterParametersDto parameters, 
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// صدور فایل گزارش استاندارد به صورت بایت‌های اکسل (EPPlus RTL) یا پی‌دی‌اف
    /// </summary>
    Task<Result<byte[]>> ExportStandardReportAsync(
        string reportCode, 
        ReportFilterParametersDto parameters, 
        ExportFormat format, 
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// فهرست گزارش‌های فعال و در دسترس کاربر بر اساس نقش سیستمی و منبع قلمرو (با امکان نمایش بایگانی برای مدیر)
    /// </summary>
    Task<Result<List<ReportDefinitionDto>>> GetCatalogAsync(
        string? userRole, 
        ReportDomainSource? source = null, 
        bool includeInactive = false,
        CancellationToken ct = default);

    /// <summary>
    /// تغییر وضعیت فعال یا بایگانی گزارش توسط مدیر سامانه
    /// </summary>
    Task<Result<bool>> ToggleReportStatusAsync(
        string reportCode, 
        bool? explicitStatus = null, 
        string? userRole = null, 
        CancellationToken ct = default);

    /// <summary>
    /// سنجاق کردن یا لغو سنجاق گزارش در بالای کاتالوگ توسط مدیر سامانه
    /// </summary>
    Task<Result<ReportDefinitionDto>> ToggleReportPinAsync(
        string reportCode,
        bool? explicitPinned = null,
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// ذخیره ترتیب سفارشی نمایش گزارش‌ها در کاتالوگ توسط مدیر سامانه (کشیدن و رها کردن)
    /// </summary>
    Task<Result<List<ReportDefinitionDto>>> ReorderReportsAsync(
        ReorderReportsRequestDto request,
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// بازگردانی ترتیب نمایش گزارش‌ها به حالت پیش‌فرض سامانه توسط مدیر سامانه
    /// </summary>
    Task<Result> ResetReportsOrderAsync(
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// حذف کامل گزارش و جداول پایگاه داده مرتبط
    /// </summary>
    Task<Result<bool>> DeleteReportAsync(
        string reportCode, 
        string? userRole = null, 
        CancellationToken ct = default);

    /// <summary>
    /// دریافت داشبورد مدیریتی شاخص‌های کلیدی عملکرد (KPI) برای یک گزارش استاندارد خاص
    /// </summary>
    Task<Result<ReportExecutiveKpiDto>> GetStandardReportKpiOverviewAsync(
        string reportCode, 
        List<Guid>? userAssignedOfficeIds, 
        CancellationToken ct = default);

    /// <summary>
    /// دریافت داشبورد تلفیقی شاخص‌های کلیدی عملکرد استان (ترکیب حسابرسی پرونده‌های سنیم و قرارهای دادرسی)
    /// </summary>
    Task<Result<ReportExecutiveKpiDto>> GetCombinedExecutiveKpiOverviewAsync(
        List<Guid>? userAssignedOfficeIds = null, 
        CancellationToken ct = default);

    /// <summary>
    /// استخراج داده‌های غیرصفحه‌بندی‌شده گزارش سیستمی استاندارد با اعمال فیلترهای کاربر جهت پردازش جدول محوری (Pivot)
    /// </summary>
    Task<Result<(List<ReportColumnMetadataDto> Columns, List<Dictionary<string, object?>> Rows, int TotalCount)>> GetSystemReportRowsForPivotAsync(
        string reportCode,
        ReportFilterParametersDto parameters,
        List<Guid>? userAssignedOfficeIds,
        string? userRole = null,
        int maxRows = 100000,
        CancellationToken ct = default);
    /// <summary>
    /// به‌روزرسانی تنظیمات نمایش زبانه‌ها و نوع کارنامه گزارش (قابل استفاده برای گزارش‌های سیستمی، اکسل و SQL Server)
    /// </summary>
    Task<Result<ReportDefinitionDto>> UpdateReportViewSettingsAsync(
        string reportCode,
        ReportViewSettingsDto viewSettings,
        string? userRole = null,
        CancellationToken ct = default);

    /// <summary>
    /// به‌روزرسانی درجا عنوان و توضیحات گزارش توسط مدیر سیستم
    /// </summary>
    Task<Result<ReportDefinitionDto>> UpdateReportMetadataAsync(
        string reportCode,
        UpdateReportMetadataRequestDto request,
        CancellationToken ct = default);

    /// <summary>
    /// انتقال گزارش به دسته‌بندی/حوزه موضوعی جدید (قابل استفاده برای تمامی گزارش‌های استاندارد، اکسل و SQL Server)
    /// </summary>
    Task<Result<ReportDefinitionDto>> UpdateReportCategoryAsync(
        string reportCode,
        int categoryId,
        CancellationToken ct = default);

    /// <summary>
    /// دریافت خلاصه و فهرست هشدارهای بروزرسانی و انقضای گزارش‌ها برای مدیر سامانه
    /// </summary>
    Task<Result<AdminReportFreshnessSummaryDto>> GetAdminFreshnessAlertsAsync(
        string? userRole,
        CancellationToken ct = default);

    /// <summary>
    /// تایید بروزرسانی یا بازبینی گزارش و بازنشانی شمارنده تازگی داده‌ها توسط مدیر سامانه
    /// </summary>
    Task<Result<ReportDefinitionDto>> MarkReportRefreshedAsync(
        string reportCode,
        MarkReportRefreshedRequestDto? request,
        string? userRole,
        CancellationToken ct = default);

    /// <summary>
    /// تنظیم دوره بروزرسانی مورد انتظار، معافیت یا تعویق موقت هشدار گزارش توسط مدیر سامانه
    /// </summary>
    Task<Result<ReportDefinitionDto>> UpdateReportFreshnessSettingsAsync(
        string reportCode,
        UpdateReportFreshnessSettingsRequestDto request,
        string? userRole,
        CancellationToken ct = default);
}
