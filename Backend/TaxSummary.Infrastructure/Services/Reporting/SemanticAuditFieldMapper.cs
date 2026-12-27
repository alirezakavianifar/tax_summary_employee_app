using System;
using System.Collections.Generic;
using System.Linq;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// نگاشت خودکار و هوشمند ستون‌های گزارش اکسل بارگذاری‌شده به فیلدهای معنایی ارزیابی عملکرد حسابرسان
/// </summary>
public class SemanticAuditFieldMapper
{
    public string? AuditorNameField { get; set; }
    public string? AuditorNationalIdField { get; set; }
    public string? SupervisorNameField { get; set; }
    public string? SupervisorNationalIdField { get; set; }
    public string? DeclaredTaxField { get; set; }
    public string? AssessedTaxField { get; set; }
    public string? FinalTaxField { get; set; }
    public string? AssignmentDateField { get; set; }
    public string? NoticeDateField { get; set; }
    public string? RiskLevelField { get; set; }
    public string? OfficeNameField { get; set; }
    public string? AuditStatusField { get; set; }
    public string? CurrentStatusField { get; set; }
    public string? DeclarationIdField { get; set; }
    public string? ImportanceTypeField { get; set; }
    public string? TaxpayerTinField { get; set; }
    public string? TaxSourceField { get; set; }
    public string? CaseTypeField { get; set; }
    public string? FinalizationSourceField { get; set; }
    public string? FinalNoticeDateField { get; set; }
    public string? DaysAssignmentToNoticeField { get; set; }
    public string? DaysAssignmentToFinalField { get; set; }
    public string? DaysNoticeToFinalField { get; set; }
    public bool IsDecreeReport { get; set; }
    public bool IsDecreeActor { get; set; }

    public bool HasAuditorData => !string.IsNullOrWhiteSpace(AuditorNameField);
    public bool HasSupervisorData => !string.IsNullOrWhiteSpace(SupervisorNameField);
    public bool HasOfficeData => !string.IsNullOrWhiteSpace(OfficeNameField);

    public static SemanticAuditFieldMapper FromColumns(IEnumerable<CustomDatasetColumnDto> columns)
    {
        var mapper = new SemanticAuditFieldMapper();
        var colList = columns.ToList();
        string? noticeIssueField = null;
        string? noticeFallbackField = null;
        string? finalIssueField = null;
        string? finalFallbackField = null;

        foreach (var col in colList)
        {
            var raw = !string.IsNullOrWhiteSpace(col.OriginalHeader)
                ? col.OriginalHeader
                : (col.PersianLabel ?? string.Empty);
            var header = Normalize(raw);
            var field = col.FieldName;

            // 1. Auditor / Decree Supervisor Name
            var isDecreeNameHeader =
                header.Contains("نام سرپرست مجری قرار") ||
                header.Contains("سرپرست مجری قرار") ||
                header.Contains("مجری قرار") ||
                header.Contains("کارشناس اجرای قرار") ||
                header.Contains("کارشناس قرار") ||
                header.Contains("سرپرست مجری");
            var isAuditorNameHeader =
                header.Contains("نام حسابرس") ||
                (header.Contains("حسابرس") && (header.Contains("نام") || header.Contains("کارشناس"))) ||
                header == "حسابرس" || header.Contains("نام ممیز") ||
                header.Contains("نام سرپرست");

            if (mapper.AuditorNameField == null && (isDecreeNameHeader || isAuditorNameHeader))
            {
                // Ensure it's not a code, length, ID, date, or duration column
                if (!header.Contains("طول") && !header.Contains("کد") &&
                    !header.Contains("شناسه") && !header.Contains("تاریخ") && !header.Contains("فاصله"))
                {
                    mapper.AuditorNameField = field;
                    mapper.IsDecreeActor = isDecreeNameHeader;
                }
            }

            // 1b. Chief Auditor / Supervisor Name (سرممیز)
            if (mapper.SupervisorNameField == null &&
                (header.Contains("نام سرممیز") || header == "سرممیز"))
            {
                if (!header.Contains("طول") && !header.Contains("کد") &&
                    !header.Contains("شناسه") && !header.Contains("تاریخ") && !header.Contains("فاصله"))
                {
                    mapper.SupervisorNameField = field;
                }
            }

            // 2. Auditor / Supervisor National ID
            if (mapper.AuditorNationalIdField == null &&
                (header.Contains("کد ملی حسابرس") || header.Contains("کدملی حسابرس") || 
                 header.Contains("کدملی سرپرست مجری") || header.Contains("کد ملی سرپرست مجری") ||
                 header.Contains("کدملی مجری") ||
                 (header.Contains("کد") && header.Contains("حسابرس"))))
            {
                mapper.AuditorNationalIdField = field;
            }

            // 2b. Chief Auditor / Supervisor National ID (شماره ملی سرپرست / کد ملی سرممیز)
            if (mapper.SupervisorNationalIdField == null && !header.Contains("مجری") &&
                (header.Contains("شماره ملی سرپرست") || header.Contains("کد ملی سرپرست") || header.Contains("کدملی سرپرست") ||
                 header.Contains("شماره ملی سرممیز") || header.Contains("کد ملی سرممیز") || header.Contains("کدملی سرممیز")))
            {
                mapper.SupervisorNationalIdField = field;
            }

            // 3. Declared Tax / Taxable Income Base
            if (mapper.DeclaredTaxField == null &&
                (header.Contains("ابرازی") || header.Contains("مالیات ابرازی") ||
                 header.Contains("درامد") && header.Contains("ماخذ") ||
                 header.Contains("ماخذ مشمول مالیات") ||
                 header.Contains("ماخذ")))
            {
                mapper.DeclaredTaxField = field;
            }

            // 4. Assessed Tax / Principal Tax Amount
            if (mapper.AssessedTaxField == null &&
                (header.Contains("تشخیصی") || header.Contains("مالیات تشخیصی") || 
                 (header.Contains("برگ تشخیص") && header.Contains("مبلغ")) ||
                 header.Contains("مجموع مبلغ اصل مالیات") ||
                 header.Contains("مجموع اصل مالیات") ||
                 (header.Contains("اصل مالیات") && !header.Contains("جریمه"))))
            {
                mapper.AssessedTaxField = field;
            }

            // 5. Final Tax / Duties / Penalties
            if (mapper.FinalTaxField == null &&
                ((header.Contains("قطعی") && (header.Contains("مالیات") || header.Contains("مبلغ")) && !header.Contains("نسخه") && !header.Contains("شماره") && !header.Contains("تاریخ")) ||
                 header.Contains("مجموع مبلغ عوارض") ||
                 header.Contains("مجموع مبلغ سایر")))
            {
                mapper.FinalTaxField = field;
            }

            // 6. Assignment Date (Audit assignment or Decree allocation)
            if (mapper.AssignmentDateField == null &&
                (header.Contains("تاریخ تخصیص به حسابرس") || header.Contains("تاریخ تخصیص قرار") ||
                 header.Contains("تاریخ تخصیص") || (header.Contains("تخصیص") && header.Contains("تاریخ"))))
            {
                mapper.AssignmentDateField = field;
            }

            // 7. Notice Issuance / Served Date (prefer تاریخ صدور over تاریخ ابلاغ for Iranian monthly basis)
            if (header.Contains("تاریخ صدور برگ تشخیص") || header.Contains("تاریخ صدور تشخیص"))
            {
                if (noticeIssueField == null) noticeIssueField = field;
            }
            else if (noticeFallbackField == null &&
                (header.Contains("تاریخ ابلاغ برگ تشخیص") ||
                 (header.Contains("برگ تشخیص") && header.Contains("تاریخ")) ||
                 header.Contains("تاریخ ثبت گزارش قرار") || header.Contains("ثبت گزارش قرار") ||
                 (header.Contains("گزارش قرار") && header.Contains("تاریخ"))))
            {
                noticeFallbackField = field;
            }

            // 8. Risk Level / Stage Complexity
            if (mapper.RiskLevelField == null &&
                (header.Contains("ریسک") || header.Contains("ریسک اظهارنامه") || header.Contains("سطح ریسک") ||
                 header.Contains("عنوان مرحله اعتراض") || header.Contains("مرحله اعتراض")))
            {
                mapper.RiskLevelField = field;
            }

            // 9. Office Name
            if (mapper.OfficeNameField == null &&
                (header.Contains("نام اداره امور سنیم") || header.Contains("نام اداره سنیم") ||
                 header.Contains("اداره نهایی") || header.Contains("اداره-اولیه") || header.Contains("اداره اولیه") ||
                 header.Contains("نام اداره") || header.Contains("اداره امور مالیاتی") ||
                 header.Contains("اداره امورمالیاتی") || header.Contains("اداره مالیاتی") ||
                 header.Contains("اداره کل") || header.Contains("واحد سازمانی") ||
                 header.Contains("ساختمان دادرسی") || header == "اداره"))
            {
                if (!header.Contains("کد"))
                {
                    mapper.OfficeNameField = field;
                }
            }

            // 10. Audit Status / Request Stage
            if (mapper.AuditStatusField == null &&
                (header.Contains("عنوان مرحله درخواست") || header.Contains("مرحله درخواست") ||
                 header.Contains("وضعیت فعلی") || header.Contains("نوع حسابرسی") || header == "وضعیت"))
            {
                mapper.AuditStatusField = field;
            }

            // 11. Declaration / Case Tracking ID
            if (mapper.DeclarationIdField == null &&
                (header.Contains("شناسه یکتای دادرسی") || header.Contains("کلید جدول اعتراضات") ||
                 header.Contains("شناسه اظهارنامه") || header.Contains("کد رهگیری") || header.Contains("کلاسه پرونده")))
            {
                mapper.DeclarationIdField = field;
            }

            // 12. Case Importance / Type (300Parvande / 100Parvande)
            if (mapper.ImportanceTypeField == null &&
                (header == "type" || header.Contains("نوع پرونده مهم") || header.Contains("شاخص ۳۰۰") ||
                 header.Contains("۳۰۰ پرونده") || header.Contains("300 پرونده") || header.Contains("اهمیت پرونده")))
            {
                mapper.ImportanceTypeField = field;
            }

            // 13. Taxpayer TIN (11 digits for legal entity, 14 digits for individual)
            if (mapper.TaxpayerTinField == null &&
                !header.Contains("حسابرس") && !header.Contains("مجری") && !header.Contains("مدیر") &&
                (header.Contains("تین سنیم مودی") || header.Contains("تین مودی") || header == "تین" || 
                 header.Contains("شناسه ملی مودی") || header.Contains("شناسه ملی") || 
                 (header.Contains("کد اقتصادی") && !header.Contains("قدیم")) || header == "tin"))
            {
                mapper.TaxpayerTinField = field;
            }

            // 14. Tax Source (Corporate, VAT, Business, Property)
            if (mapper.TaxSourceField == null && !header.Contains("قطعیت") &&
                (header == "منبع" || header.Contains("آخرین منبع اظهارنامه") || header.Contains("منبع اظهارنامه") || 
                 header.Contains("منبع مالیاتی") || header.Contains("منبع مالیات")))
            {
                mapper.TaxSourceField = field;
            }

            // 15. Current Status (Notice Served, Finalized, Objection, etc.)
            if (mapper.CurrentStatusField == null &&
                (header.Contains("وضعیت فعلی") || header.Contains("وضعیت پرونده") || header == "وضعیت"))
            {
                mapper.CurrentStatusField = field;
            }

            // 16. Finalization Source (Tamkin/Audit, Art 238, Dispute Board)
            if (mapper.FinalizationSourceField == null &&
                (header.Contains("منبع قطعیت") || header.Contains("شیوه قطعیت") || header.Contains("نحوه قطعیت") || header.Contains("روش قطعیت")))
            {
                mapper.FinalizationSourceField = field;
            }

            // 17. Final Assessment Issuance / Served Date (prefer تاریخ صدور over تاریخ ابلاغ for Iranian monthly basis)
            if (header.Contains("تاریخ صدور قطعی") || header.Contains("تاریخ صدور برگ قطعی"))
            {
                if (finalIssueField == null) finalIssueField = field;
            }
            else if (finalFallbackField == null &&
                (header.Contains("تاریخ ابلاغ قطعی") ||
                 header.Contains("تاریخ ابلاغ برگ قطعی") ||
                 (header.Contains("برگ قطعی") && header.Contains("تاریخ"))))
            {
                finalFallbackField = field;
            }

            // 18. Pre-calculated Sanim Day Differences
            if (mapper.DaysAssignmentToNoticeField == null &&
                (header.Contains("فاصله تخصیص به حسابرس تا تشخیص") || header.Contains("فاصله تخصیص تا تشخیص") || header.Contains("تخصیص تا تشخیص")))
            {
                mapper.DaysAssignmentToNoticeField = field;
            }

            if (mapper.DaysAssignmentToFinalField == null &&
                (header.Contains("فاصله تخصیص به حسابرس تا قطعی") || header.Contains("فاصله تخصیص تا قطعی") || header.Contains("تخصیص تا قطعی")))
            {
                mapper.DaysAssignmentToFinalField = field;
            }

            if (mapper.DaysNoticeToFinalField == null &&
                (header.Contains("فاصله تشخیص تا قطعی") || header.Contains("تشخیص تا قطعی")))
            {
                mapper.DaysNoticeToFinalField = field;
            }

            // 19. Case Type (Legal vs Individual)
            if (mapper.CaseTypeField == null &&
                (header.Contains("نوع مودی") || header.Contains("شخصیت مودی") || header.Contains("نوع پرونده") || header == "شخصیت"))
            {
                mapper.CaseTypeField = field;
            }
        }

        mapper.NoticeDateField = noticeIssueField ?? noticeFallbackField;
        mapper.FinalNoticeDateField = finalIssueField ?? finalFallbackField;

        // Secondary fallbacks if exact terms were slightly different
        if (mapper.AuditorNameField == null)
        {
            var fallback = colList.FirstOrDefault(c =>
            {
                var raw = !string.IsNullOrWhiteSpace(c.OriginalHeader) ? c.OriginalHeader : c.PersianLabel;
                var h = Normalize(raw);
                return (h.Contains("حسابرس") || h.Contains("مجری قرار") || h.Contains("سرپرست مجری")) &&
                       !h.Contains("سرممیز") &&
                       !h.Contains("کد") && !h.Contains("طول") && !h.Contains("شناسه") &&
                       !h.Contains("تاریخ") && !h.Contains("شماره") && !h.Contains("نوع") &&
                       !h.Contains("وضعیت") && !h.Contains("فاصله") && !h.Contains("درجه") &&
                       !h.Contains("حسابرسی");
            });
            if (fallback != null)
            {
                var raw = !string.IsNullOrWhiteSpace(fallback.OriginalHeader) ? fallback.OriginalHeader : fallback.PersianLabel;
                var h = Normalize(raw);
                mapper.AuditorNameField = fallback.FieldName;
                mapper.IsDecreeActor = h.Contains("مجری قرار") || h.Contains("سرپرست مجری");
            }
        }

        // Detect if this dataset is decree / dispute resolution
        mapper.IsDecreeReport = colList.Any(c =>
        {
            var h = Normalize(c.OriginalHeader ?? c.PersianLabel);
            return h.Contains("قرار") || h.Contains("دادرسی") || h.Contains("اعتراض");
        });

        return mapper;
    }

    private static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        return input
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace('أ', 'ا')
            .Replace('إ', 'ا')
            .Replace('آ', 'ا')
            .Replace('\u200c', ' ')
            .Trim()
            .ToLowerInvariant();
    }
}
