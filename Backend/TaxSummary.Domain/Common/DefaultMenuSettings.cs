using TaxSummary.Domain.Entities;

namespace TaxSummary.Domain.Common;

/// <summary>
/// Provides default initial configurations for application navigation modules and menu actions.
/// </summary>
public static class DefaultMenuSettings
{
    public const string AllGeneralRoles = "Admin,DirectorGeneral,Treasury,OfficeHead,GroupHead,Expert,ITSpecialist,Manager,Employee";
    public const string AdminOnlyRoles = "Admin";

    public static List<MenuSetting> GetDefaults()
    {
        return new List<MenuSetting>
        {
            // 1. Home
            MenuSetting.Create("nav_home", "خانه", "/", null, "Home", true, false, 1, "صفحه اصلی پرتال یکپارچه", null, AllGeneralRoles),

            // 1b. Interactive Help Center
            MenuSetting.Create("nav_help", "راهنمای تعاملی", "/help", null, "HelpCircle", true, false, 99, "مرکز آموزش تعاملی، تورهای راهنما و سوالات متداول کارکنان", null, AllGeneralRoles),

            // 2. Evaluation Module & Actions
            MenuSetting.Create("module_evaluation", "ارزیابی و انتصاب", "/reports", null, "Users", true, false, 2, "سامانه ارزیابی و گزارش‌دهی ارتقاء و انتصاب", null, AllGeneralRoles, "blue", "سرمایه انسانی و ارزیابی"),
            MenuSetting.Create("action_evaluation_list", "مشاهده و مدیریت فرم‌ها", "/reports", "module_evaluation", "FileText", true, false, 1, "فهرست فرم‌های ارزیابی ثبت شده کارکنان", null, AllGeneralRoles),
            MenuSetting.Create("action_evaluation_create", "ثبت فرم ارزیابی داوطلب جدید", "/reports/create", "module_evaluation", "PlusCircle", true, false, 2, "ورود مشخصات و توانمندی‌های پرسنل جدید", null, AllGeneralRoles),
            MenuSetting.Create("action_evaluation_search", "جستجو و فیلتر پیشرفته", "/reports/search", "module_evaluation", "Search", true, false, 3, "جستجوی سوابق با کدملی، نام یا اداره", null, AllGeneralRoles),

            // 3. Payroll Module & Actions
            MenuSetting.Create("module_payroll", "حقوق و اضافه کار", "/payroll/cycles", null, "Calculator", true, false, 3, "سامانه مشارکتی محاسبه و تخصیص حقوق و اضافه کار", null, AllGeneralRoles, "emerald", "امور مالی و اضافه کار"),
            MenuSetting.Create("action_payroll_cycles", "دوره‌های محاسبه و داشبورد تجمیعی", "/payroll/cycles", "module_payroll", "FileSpreadsheet", true, false, 1, "مشاهده دوره‌های محاسبه و پایش پیشرفت", null, AllGeneralRoles),
            MenuSetting.Create("action_payroll_create_cycle", "تعریف دوره جدید حقوق و اضافه کار", "/payroll/cycles/create", "module_payroll", "PlusCircle", true, false, 2, "تعریف و بارگذاری فایل‌های پایه دوره محاسبه جدید ماهانه", null, "Admin,DirectorGeneral"),
            MenuSetting.Create("action_payroll_delete_cycle", "حذف دوره محاسبه حقوق و اضافه کار", "/payroll/cycles/delete", "module_payroll", "Trash2", true, true, 3, "حذف دوره محاسبه و پاکسازی کاربرگ ادارات تابعه", null, AdminOnlyRoles),
            MenuSetting.Create("action_payroll_department", "کارپوشه اختصاصی اداره من", "/payroll/my-department", "module_payroll", "Building2", true, false, 4, "تکمیل ساعات، نرخ‌ها و ارسال کاربرگ واحد سازمانی", null, "Treasury,OfficeHead,GroupHead,Expert,ITSpecialist,Employee"),
            MenuSetting.Create("action_payroll_quick", "محاسبه و ادغام سریع تک‌نشست", "/payroll", "module_payroll", "Calculator", true, false, 5, "پردازش و ادغام سریع فایل‌های اکسل بدون چرخه", null, AllGeneralRoles),
            MenuSetting.Create("action_payroll_history", "تاریخچه و آرشیو محاسبات", "/payroll/history", "module_payroll", "History", true, false, 6, "مشاهده سوابق خروجی‌های دوره‌های پیشین", null, AllGeneralRoles),
            MenuSetting.Create("action_admin_payroll_workflow", "تنظیمات گردش کار و درخت نقش‌ها", "/admin/payroll-workflow", "module_payroll", "GitFork", true, true, 7, "پیکربندی سلسله‌مراتب نقش‌ها و تعیین دریافت‌کنندگان لیست حقوق و اضافه کار", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_payroll_rules", "قوانین و محدودیت‌های حقوق و اضافه کار", "/admin/payroll-rules", "module_payroll", "SlidersHorizontal", true, true, 8, "تنظیم پویای سقف‌ها و حداقل‌های مجاز ساعت اضافه کار و درصد رفاهی", null, AdminOnlyRoles),
            MenuSetting.Create("action_payroll_export_master_multi", "دانلود اکسل تجمیعی کلیه ادارات (چندبرگی)", "/payroll/cycles/export-master-multi", "module_payroll", "FileSpreadsheet", true, true, 9, "تعیین نقش‌های مجاز به مشاهده و دریافت خروجی اکسل چندبرگی کلیه ادارات", null, AdminOnlyRoles),
            MenuSetting.Create("action_payroll_export_master_single", "دانلود اکسل تک‌شیت (همه ادارات)", "/payroll/cycles/export-master-single", "module_payroll", "FileSpreadsheet", true, true, 10, "تعیین نقش‌های مجاز به مشاهده و دریافت خروجی اکسل تک‌شیت کلیه ادارات", null, AdminOnlyRoles),
            MenuSetting.Create("action_payroll_export_master_pivot", "دانلود اکسل خلاصه / پیوت ادارات", "/payroll/cycles/export-master-pivot", "module_payroll", "BarChart3", true, true, 11, "تعیین نقش‌های مجاز به مشاهده و دریافت گزارش خلاصه گروه‌بندی‌شده (پیوت) ادارات", null, AdminOnlyRoles),

            // 4. Tax Refund Module & Actions
            MenuSetting.Create("module_tax_refund", "استرداد مالیات", "/refunds", null, "Scale", true, false, 4, "سامانه جامع استرداد مالیات اضافه دریافتی موضوع مواد ۲۴۲ و ۲۴۳", null, AllGeneralRoles, "purple", "دادرسی و حقوقی مالیاتی"),
            MenuSetting.Create("action_refund_list", "کارپوشه و مدیریت پرونده‌ها", "/refunds", "module_tax_refund", "FileSpreadsheet", true, false, 1, "مشاهده سوابق، گردش کار تاییدات و پیگیری", null, AllGeneralRoles),
            MenuSetting.Create("action_refund_new", "ثبت پرونده استرداد جدید (جادوگر)", "/refunds/new", "module_tax_refund", "PlusCircle", true, false, 2, "ورود مشخصات، قبوض و محاسبه سیستمی اضافه پرداختی", null, AllGeneralRoles),
            MenuSetting.Create("action_refund_calculator", "شبیه‌ساز و محاسبه‌گر برخط", "/refunds/calculator", "module_tax_refund", "Calculator", true, false, 3, "آزمون آنی فرمول‌های مواد ۲۴۲ و ۲۴۳ قانون مالیات‌ها", null, AllGeneralRoles),
            MenuSetting.Create("action_admin_tax_sources", "مدیریت منابع مالیاتی", "/admin/tax-sources", "module_tax_refund", "Coins", true, true, 4, "پیکربندی و تعریف منابع مالیاتی در پرونده‌های استرداد", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_finality_stages", "مدیریت مراحل قطعیت", "/admin/finality-stages", "module_tax_refund", "FileCheck", true, true, 5, "پیکربندی و تعریف مراحل قطعیت پرونده‌های استرداد", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_refund_workflow", "تنظیمات گردش کار استرداد", "/admin/refund-workflow", "module_tax_refund", "GitFork", true, true, 6, "پیکربندی مراحل تایید، حذف مراحل و تنظیم نقش‌های مجاز", null, AdminOnlyRoles),

            // 5. Executive Reporting & Business Intelligence (BI)
            MenuSetting.Create("module_reporting", "هوش تجاری و گزارش‌های مدیریتی", "/reporting", null, "BarChart3", true, false, 5, "سامانه جامع گزارش‌های مدیریتی، داشبوردهای عملکردی و گزارش‌ساز پویا", null, "Admin,Manager,DirectorGeneral", "amber", "هوش تجاری و نظارت"),
            MenuSetting.Create("action_reporting_view_dashboard", "داشبورد شاخص‌های کلیدی", "/reporting", "module_reporting", "LayoutDashboard", true, false, 1, "پایش برخط شاخص‌های کلیدی عملکرد، روندهای ماهانه و بودجه", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_standard_reports", "گزارش‌های استاندارد", "/reporting/standard", "module_reporting", "FileText", true, false, 2, "اجرا و استخراج گزارش‌های آماری و تحلیلی مصوب", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_builder", "گزارش‌ساز پویا", "/reporting/builder", "module_reporting", "Sliders", true, false, 3, "طراحی و استخراج کوئری‌های سفارشی چندبعدی", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_saved", "الگوها و گزارش‌های ذخیره‌شده", "/reporting/saved", "module_reporting", "BookmarkCheck", true, false, 4, "مشاهده، مدیریت و اجرای سریع فیلترها و گزارش‌های ذخیره‌شده", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_export", "خروجی اکسل و مستندات", "/reporting", "module_reporting", "Download", true, false, 5, "صدور داده‌ها در قالب فایل اکسل استاندارد با فرمول", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_auditor_metrics", "شاخص‌های عملکرد حسابرسان", "/admin/auditor-metrics", "module_reporting", "Award", true, false, 6, "پیکربندی فرمول‌ها، اوزان و کارنامه ۳۶۰ درجه عملکرد حسابرسان", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_reporting_create_custom_dataset", "ایجاد گزارش جدید از اکسل", "/reporting/standard?modal=upload", "module_reporting", "UploadCloud", true, false, 7, "بارگذاری فایل اکسل، استنتاج خودکار ساختار ستون‌ها و ساخت گزارش پویا", null, "Admin,DirectorGeneral,Manager"),
            MenuSetting.Create("action_reporting_create_sql_report", "ایجاد گزارش زنده از SQL Server", "/reporting/standard?modal=sql-server", "module_reporting", "Database", true, false, 8, "اتصال به پایگاه داده SQL Server، انتخاب جدول یا نما و ساخت گزارش زنده", null, "Admin,DirectorGeneral,Manager"),
            MenuSetting.Create("action_reporting_edit_custom_dataset", "ویرایش و سفارشی‌سازی گزارش‌های پویا", "/reporting/standard", "module_reporting", "SlidersHorizontal", true, false, 9, "امکان ویرایش ستون‌ها، عناوین، فیلترها و مشخصات گزارش‌های بارگذاری شده از اکسل", null, "Admin,DirectorGeneral,Manager"),
            MenuSetting.Create("action_reporting_delete_custom_dataset", "حذف گزارش‌ها و پایگاه‌های داده سفارشی", "/reporting/standard", "module_reporting", "Trash2", true, false, 10, "امکان حذف فیزیکی گزارش‌ها و پاک‌سازی جداول داده مربوطه از پایگاه داده", null, "Admin"),
            MenuSetting.Create("action_reporting_preview_report", "پیش‌نمایش سریع گزارش‌ها", "/reporting/standard", "module_reporting", "Eye", true, false, 11, "امکان مشاهده پیش‌نمایش سریع ۵ ردیف نمونه گزارش از روی کارت کاتالوگ", null, AllGeneralRoles),

            // 6. Tax Debt & Statement Analysis Module & Actions
            MenuSetting.Create("module_tax_debt", "تحلیل بدهی مالیاتی", "/tax-debt", null, "FileSpreadsheet", true, false, 6, "میزکار تحلیل صورت وضعیت مالیاتی، تجمیع بدهی‌ها، تهاتر و محاسبه جرایم دیرکرد", null, AllGeneralRoles, "cyan", "تحلیل بدهی و جرایم"),
            MenuSetting.Create("action_tax_debt_workspace", "میزکار صورت وضعیت مالیاتی", "/tax-debt", "module_tax_debt", "LayoutDashboard", true, false, 1, "تحلیل صورت وضعیت از فایل اکسل، PDF یا جدول SQL Server و محاسبه جرایم", null, AllGeneralRoles),
            MenuSetting.Create("action_tax_debt_import_sql", "دریافت صورت وضعیت از SQL Server", "/tax-debt?source=sql", "module_tax_debt", "Database", true, false, 2, "استخراج مستقیم ردیف‌های بدهی و بستانکاری از جداول و نماهای SQL Server", null, AllGeneralRoles),
            MenuSetting.Create("action_tax_debt_delete", "حذف پرونده‌های صورت وضعیت", "/tax-debt/delete", "module_tax_debt", "Trash2", true, false, 3, "حذف پرونده‌های ذخیره‌شده صورت وضعیت مالیاتی", null, "Admin,DirectorGeneral,Manager"),
            MenuSetting.Create("action_tax_debt_sql_write", "بروزرسانی جدول SQL Server از اکسل", "/tax-debt/sql-sync", "module_tax_debt", "UploadCloud", true, false, 4, "بروزرسانی انتخابی ردیف‌های جدول SQL Server برای شناسه‌های ملی موجود در فایل اکسل", null, "Admin,DirectorGeneral,Manager"),

            // 7. Admin System Management
            MenuSetting.Create("module_admin", "مدیریت سیستم", "/admin/users", null, "ShieldCheck", true, true, 7, "پنل راهبری و مدیریت سامانه (مخصوص مدیران)", null, AdminOnlyRoles, "slate", "مدیریت و امنیت"),
            MenuSetting.Create("action_admin_users", "مدیریت کاربران", "/admin/users", "module_admin", "Users", true, true, 1, "تعریف کاربر، تغییر کلمه عبور و سطوح دسترسی", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_menus", "مدیریت منوها و دسترسی‌ها", "/admin/menu-settings", "module_admin", "Menu", true, true, 2, "پیکربندی نمایش و مخفی‌سازی گزینه‌های منو", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_audit_logs", "لاگ‌ها و رویدادهای امنیتی", "/admin/audit-logs", "module_admin", "History", true, true, 3, "مشاهده و پایش تاریخچه تغییرات و رخدادهای امنیتی سامانه", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_auditor_metrics", "شاخص‌های عملکرد حسابرسان", "/admin/auditor-metrics", "module_admin", "Award", true, true, 4, "پیکربندی فرمول‌ها، اوزان و کارنامه ۳۶۰ درجه عملکرد حسابرسان", null, "Admin,Manager,DirectorGeneral"),
            MenuSetting.Create("action_admin_branding", "تنظیمات هویت و برندینگ سازمان", "/admin/branding", "module_admin", "Palette", true, true, 5, "پیکربندی لوگو، نام سازمان و عناوین سراسری سامانه", null, AdminOnlyRoles),
            MenuSetting.Create("action_admin_offices", "مدیریت ادارات و واحدها", "/admin/offices", "module_admin", "Building2", true, true, 6, "مشاهده، ویرایش، ادغام و مدیریت ادارات و واحدهای مالیاتی", null, AdminOnlyRoles),
            MenuSetting.Create("action_ai_assistant", "دستیار هوش مصنوعی محلی", "/admin/ai", "module_admin", "Sparkles", true, true, 7, "دسترسی پایه و پایش سلامت سرویس هوش مصنوعی آفلاین (Ollama)", null, AdminOnlyRoles),
            MenuSetting.Create("action_ai_draft_narrative", "تولید پیش‌نویس متنی با هوش مصنوعی", "/ai/draft", "module_admin", "FileEdit", true, true, 8, "بازنویسی رسمی شرح وضعیت، گزارش توجیهی و خلاصه‌های متنی با هوش مصنوعی محلی", null, AdminOnlyRoles),
            MenuSetting.Create("action_ai_nl_reporting", "گزارش‌گیری با زبان طبیعی", "/ai/reporting", "module_admin", "BarChart3", true, true, 9, "تبدیل درخواست فارسی به تنظیمات ساختاریافته پیوت، فیلتر و گزارش‌ساز", null, AdminOnlyRoles),
            MenuSetting.Create("action_ai_audit_summary", "خلاصه‌سازی هوشمند لاگ‌ها", "/ai/audit-summary", "module_admin", "History", true, true, 10, "تولید توضیح خوانای فارسی از تغییرات و لاگ‌های امنیتی سیستم", null, AdminOnlyRoles)
        };
    }
}
