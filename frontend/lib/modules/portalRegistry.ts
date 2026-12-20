import {
  FileText,
  PlusCircle,
  Search,
  Calculator,
  Building2,
  FileSpreadsheet,
  Users,
  ShieldCheck,
  CheckCircle2,
  History,
  Scale,
  Coins,
  FileCheck,
  BarChart3,
  TrendingUp,
  Sliders,
  BookmarkCheck,
  Award,
  FolderKanban,
  UploadCloud,
  Database,
  Receipt,
  GitFork,
  SlidersHorizontal,
} from 'lucide-react'
import { BasePortalModule, PortalAction } from '@/types/portal'

/**
 * Module 1: Employee Promotion and Performance Evaluations
 */
export class EmployeeEvaluationModule extends BasePortalModule {
  public readonly id = 'employee-evaluation'
  public readonly title = 'سامانه ارزیابی و گزارش‌دهی ارتقاء و انتصاب'
  public readonly navTitle = 'ارزیابی و انتصاب'
  public readonly subtitle = 'مدیریت سوابق، عملکرد اجرایی و ارزیابی شایستگی کارکنان'
  public readonly description =
    'ثبت و پایش فرم‌های ارزیابی عملکرد، سوابق شغلی، توانمندی‌های تخصصی مالیاتی و صدور شناسنامه استاندارد چاپی جهت تصمیم‌گیری در انتصابات مدیریتی.'
  public readonly badgeText = 'سرمایه انسانی و ارزیابی'
  public readonly icon = Users
  public readonly gradient = 'from-blue-600 to-indigo-700'
  public readonly accentColor = 'text-blue-600'
  public readonly borderHoverColor = 'hover:border-blue-400'
  public readonly iconBgColor = 'bg-blue-50 text-blue-600'

  public readonly actions: PortalAction[] = [
    {
      id: 'view-reports',
      title: 'مشاهده و مدیریت فرم‌ها',
      href: '/reports',
      description: 'فهرست فرم‌های ارزیابی ثبت شده کارکنان',
      icon: FileText,
      variant: 'primary',
    },
    {
      id: 'create-report',
      title: 'ثبت فرم ارزیابی داوطلب جدید',
      href: '/reports/create',
      description: 'ورود مشخصات و توانمندی‌های پرسنل جدید',
      icon: PlusCircle,
      variant: 'secondary',
    },
    {
      id: 'search-reports',
      title: 'جستجو و فیلتر پیشرفته',
      href: '/reports/search',
      description: 'جستجوی سوابق با کدملی، نام یا اداره',
      icon: Search,
      variant: 'outline',
    },
  ]

  public readonly highlights = [
    'ثبت سوابق اداری، مرخصی‌ها و ماموریت‌ها',
    'ارزیابی شاخص‌های توانمندی و فرار مالیاتی',
    'چاپ شناسنامه استاندارد انتصاب با بارگذاری عکس',
    'آرشیو الکترونیک با قابلیت ویرایش و بازبینی',
  ]
}

/**
 * Module 2: Collaborative Multi-Department Payroll & Overtime Portal
 */
export class CollaborativePayrollModule extends BasePortalModule {
  public readonly id = 'collaborative-payroll'
  public readonly title = 'سامانه مشارکتی محاسبه و تخصیص حقوق و اضافه کار'
  public readonly navTitle = 'حقوق و اضافه کار'
  public readonly subtitle = 'تفکیک هوشمند کاربرگ ادارات، ثبت برخط نرخ‌ها و تجمیع نهایی'
  public readonly description =
    'تعریف دوره‌های ماهانه مالی، تفکیک خودکار اطلاعات ادارات، ویرایش زنده ساعات و رفاهی توسط روسای واحدها با کنترل سقف بودجه و صدور اکسل تجمیعی چندبرگی.'
  public readonly badgeText = 'امور مالی و اضافه کار'
  public readonly icon = Calculator
  public readonly gradient = 'from-emerald-600 to-teal-700'
  public readonly accentColor = 'text-emerald-600'
  public readonly borderHoverColor = 'hover:border-emerald-400'
  public readonly iconBgColor = 'bg-emerald-50 text-emerald-600'

  public readonly actions: PortalAction[] = [
    {
      id: 'payroll-cycles',
      title: 'دوره‌های محاسبه و داشبورد تجمیعی',
      href: '/payroll/cycles',
      description: 'تعریف دوره جدید، پایش پیشرفت و تایید نهایی',
      icon: FileSpreadsheet,
      variant: 'primary',
    },
    {
      id: 'my-department',
      title: 'کارپوشه اختصاصی اداره من',
      href: '/payroll/my-department',
      description: 'تکمیل ساعات، نرخ‌ها و ارسال کاربرگ واحد سازمانی',
      icon: Building2,
      variant: 'secondary',
    },
    {
      id: 'quick-payroll',
      title: 'محاسبه و ادغام سریع تک‌نشست',
      href: '/payroll',
      description: 'پردازش و ادغام سریع فایل‌های اکسل بدون چرخه',
      icon: Calculator,
      variant: 'outline',
    },
    {
      id: 'payroll-history',
      title: 'تاریخچه و آرشیو محاسبات',
      href: '/payroll/history',
      description: 'مشاهده سوابق خروجی‌های دوره‌های پیشین',
      icon: History,
      variant: 'outline',
    },
    {
      id: 'payroll-workflow-settings',
      title: 'تنظیمات گردش کار و درخت نقش‌ها',
      href: '/admin/payroll-workflow',
      description: 'پیکربندی سلسله‌مراتب نقش‌ها و تعیین دریافت‌کنندگان لیست',
      icon: GitFork,
      variant: 'outline',
    },
    {
      id: 'payroll-rules-settings',
      title: 'قوانین و محدودیت‌های اعتبارسنجی',
      href: '/admin/payroll-rules',
      description: 'تنظیم پویای سقف‌ها و حداقل‌های ساعت اضافه کار و رفاهی',
      icon: SlidersHorizontal,
      variant: 'outline',
    },
  ]

  public readonly highlights = [
    'تفکیک هوشمند فایل‌های اکسل به کاربرگ‌های مستقل ادارات',
    'محاسبه آنی و لحظه‌ای مبالغ اضافه کار و رفاهی در مرورگر',
    'گردش‌کار ارسال، پیش‌نویس، تایید و بازگشت با ذکر دلیل',
    'خروجی فایل اکسل چندبرگی تجمیعی دقیقاً مطابق ساختار استاندارد',
  ]
}

/**
 * Module 3: Tax Refund Management System (Articles 242 and 243)
 */
export class TaxRefundPortalModule extends BasePortalModule {
  public readonly id = 'tax-refund'
  public readonly title = 'سامانه جامع استرداد مالیات اضافه دریافتی'
  public readonly navTitle = 'استرداد مالیات'
  public readonly subtitle = 'مدیریت مکانیزه پرونده‌های استرداد موضوع مواد ۲۴۲ و ۲۴۳ ق.م.م'
  public readonly description =
    'ثبت قبوض پرداختی (جدول الف)، استعلامات بین‌حوزه‌ای، قطعی‌سازی پرونده، تخصیص هوشمند استرداد (جدول ب)، شبیه‌ساز خسارت تاخیر و صدور فرم‌های ۸گانه چاپی.'
  public readonly badgeText = 'حسابرسی و حقوقی مالیاتی'
  public readonly icon = Scale
  public readonly gradient = 'from-violet-600 to-purple-800'
  public readonly accentColor = 'text-purple-600'
  public readonly borderHoverColor = 'hover:border-purple-400'
  public readonly iconBgColor = 'bg-purple-50 text-purple-600'

  public readonly actions: PortalAction[] = [
    {
      id: 'refunds-list',
      title: 'کارپوشه و مدیریت پرونده‌ها',
      href: '/refunds',
      description: 'مشاهده سوابق، گردش کار تاییدات و پیگیری',
      icon: FileSpreadsheet,
      variant: 'primary',
    },
    {
      id: 'refunds-new',
      title: 'ثبت پرونده استرداد جدید (جادوگر)',
      href: '/refunds/new',
      description: 'ورود مشخصات، قبوض و محاسبه سیستمی اضافه پرداختی',
      icon: PlusCircle,
      variant: 'secondary',
    },
    {
      id: 'refunds-calculator',
      title: 'شبیه‌ساز و محاسبه‌گر برخط',
      href: '/refunds/calculator',
      description: 'آزمون آنی فرمول‌های مواد ۲۴۲ و ۲۴۳ قانون مالیات‌ها',
      icon: Calculator,
      variant: 'outline',
    },
    {
      id: 'refunds-tax-sources',
      title: 'مدیریت منابع مالیاتی',
      href: '/admin/tax-sources',
      description: 'تعریف و پیکربندی منابع پرونده‌های استرداد',
      icon: Coins,
      variant: 'outline',
      minRole: 'Admin',
    },
    {
      id: 'refunds-finality-stages',
      title: 'مدیریت مراحل قطعیت',
      href: '/admin/finality-stages',
      description: 'تعریف و پیکربندی مراحل قطعیت پرونده‌های استرداد',
      icon: FileCheck,
      variant: 'outline',
      minRole: 'Admin',
    },
  ]

  public readonly highlights = [
    'ثبت هوشمند قبوض جدول الف و تخصیص به جدول ب',
    'محاسبه آنی اضافه پرداختی و کسر بدهی‌های کشف شده',
    'محاسبه دقیق خسارت تاخیر ماده ۲۴۳ (۱.۵ درصد ماهانه)',
    'صدور چک‌لیست و فرم‌های ۱ تا ۷ استاندارد با قابلیت چاپ مستقیم',
    'ورود و خروج اکسل ۹ برگه‌ای هماهنگ با الگوی دلفی',
  ]
}

/**
 * Module 4: Executive Business Intelligence & Unified Reporting Portal
 */
export class ExecutiveReportingModule extends BasePortalModule {
  public readonly id = 'executive-reporting'
  public readonly title = 'سامانه جامع آمار، گزارش‌گیری و هوش تجاری سازمانی'
  public readonly navTitle = 'گزارش‌ها و آمار'
  public readonly subtitle = 'داشبورد مدیریتی، پایش تطبیقی شاخص‌ها و تحلیل هوشمند داده‌ها'
  public readonly description =
    'پایش یکپارچه شاخص‌های عملکرد پرسنل، انحراف بودجه حقوق و اضافه کار، و جریان پرونده‌های استرداد مالیاتی با امکان طراحی گزارش‌های پویا و خروجی اکسل چندبرگی.'
  public readonly badgeText = 'هوش تجاری و نظارت'
  public readonly icon = BarChart3
  public readonly gradient = 'from-amber-600 to-orange-700'
  public readonly accentColor = 'text-amber-600'
  public readonly borderHoverColor = 'hover:border-amber-400'
  public readonly iconBgColor = 'bg-amber-50 text-amber-600'

  public readonly actions: PortalAction[] = [
    {
      id: 'executive-dashboard',
      title: 'داشبورد شاخص‌های کلیدی (KPI)',
      href: '/reporting',
      description: 'نمای تحلیلی وضعیت کلان سازمان و ادارات تابعه',
      icon: TrendingUp,
      variant: 'primary',
    },
    {
      id: 'standard-reports',
      title: 'کاتالوگ گزارش‌های استاندارد',
      href: '/reporting/standard',
      description: 'فهرست ۱۰ گزارش مدیریتی و نظارتی آماده چاپ',
      icon: FileSpreadsheet,
      variant: 'secondary',
    },
    {
      id: 'report-builder',
      title: 'گزارش‌ساز پویا و پیشرفته',
      href: '/reporting/builder',
      description: 'انتخاب فیلدها، فیلترهای سفارشی و تجمیع داده‌ها',
      icon: Sliders,
      variant: 'outline',
      minRole: 'Manager',
    },
    {
      id: 'create-custom-dataset',
      title: 'ایجاد گزارش جدید از اکسل',
      href: '/reporting/standard?modal=upload',
      description: 'بارگذاری فایل اکسل، استنتاج خودکار ستون‌ها و ساخت گزارش پویا',
      icon: UploadCloud,
      variant: 'outline',
      minRole: 'Manager',
    },
    {
      id: 'saved-reports',
      title: 'گزارش‌های ذخیره‌شده و الگوها',
      href: '/reporting/saved',
      description: 'مشاهده و اجرای سریع فیلترهای از پیش ذخیره‌شده',
      icon: BookmarkCheck,
      variant: 'outline',
    },
    {
      id: 'auditor-metrics',
      title: 'شاخص‌ها و کارنامه عملکرد حسابرسان',
      href: '/admin/auditor-metrics',
      description: 'تعریف و تنظیم شاخص‌های عملکرد حسابرسان، اوزان و شبیه‌سازی زنده',
      icon: Award,
      variant: 'outline',
      minRole: 'Manager',
    },
    {
      id: 'report-categories',
      title: 'مدیریت دسته‌بندی‌های گزارش‌ها',
      href: '/admin/report-categories',
      description: 'تعریف و مدیریت حوزه‌ها و زبانه‌های موضوعی کاتالوگ گزارش‌ها',
      icon: FolderKanban,
      variant: 'outline',
      minRole: 'Admin',
    },
  ]

  public readonly highlights = [
    'تجمیع هوشمند داده‌های ارزیابی، حقوق و اضافه کار و استرداد مالیاتی',
    'داشبورد تحلیلی با شاخص‌های کلیدی عملکرد و هشدارهای انحراف بودجه',
    'طراحی آسان گزارش‌های اختصاصی با فیلترهای چندبعدی و گروه‌بندی',
    'خروجی فایل اکسل چندبرگی استاندارد با فرمول و فرم‌های چاپی A4',
  ]
}

/**
 * Module 5: Tax Debt & Statement Analysis Workbench
 */
export class TaxDebtAnalysisModule extends BasePortalModule {
  public readonly id = 'tax-debt-analysis'
  public readonly title = 'میزکار تحلیل بدهی و صورت وضعیت مالیاتی'
  public readonly navTitle = 'تحلیل بدهی مالیاتی'
  public readonly subtitle = 'تحلیل تجمیعی، تفکیک سنوات، تهاتر و محاسبه روزشمار جرایم دیرکرد'
  public readonly description =
    'دریافت خودکار صورت حساب مؤدی از فایل اکسل، PDF سامانه مالیاتی یا جدول SQL Server، دسته‌بندی پرداختی و تهاتر، محاسبه خودکار جرایم ماده ۱۹۰ و ارزش افزوده و صدور اکسل چندبرگی.'
  public readonly badgeText = 'تحلیل بدهی و جرایم'
  public readonly icon = Receipt
  public readonly gradient = 'from-cyan-600 to-blue-800'
  public readonly accentColor = 'text-cyan-700'
  public readonly borderHoverColor = 'hover:border-cyan-400'
  public readonly iconBgColor = 'bg-cyan-50 text-cyan-700'

  public readonly actions: PortalAction[] = [
    {
      id: 'tax-debt-workspace',
      title: 'میزکار صورت وضعیت مالیاتی',
      href: '/tax-debt',
      description: 'بارگذاری فایل اکسل یا PDF، مشاهده تراز بدهی‌ها و محاسبه جریمه دیرکرد',
      icon: FileSpreadsheet,
      variant: 'primary',
    },
    {
      id: 'tax-debt-sql',
      title: 'دریافت صورت وضعیت از SQL Server',
      href: '/tax-debt?source=sql',
      description: 'استخراج مستقیم تراکنش‌ها از جداول و نماهای SQL Server',
      icon: Database,
      variant: 'secondary',
    },
  ]

  public readonly highlights = [
    'پشتیبانی از سه منبع ورودی: اکسل/CSV، فایل PDF صورت حساب مؤدی و SQL Server',
    'تفکیک هوشمند تهاتر و تعدیلات از پرداختی‌های تسویه‌شده و محاسبه مانده خالص',
    'محاسبه روزشمار و ماه‌به‌ماه جریمه دیرکرد (ماده ۱۹۰ ق.م.م ۲/۵٪ و ارزش افزوده ۲٪)',
    'بایگانی پرونده‌های مؤدیان و صدور اکسل چندبرگی با فرمت‌بندی استاندارد و چاپ A4',
  ]
}

/**
 * Global Registry of all portal modules.
 * In the future, any new distinct functional module simply extends BasePortalModule
 * and is added to this registry array.
 */
export const PORTAL_MODULES: BasePortalModule[] = [
  new EmployeeEvaluationModule(),
  new CollaborativePayrollModule(),
  new TaxRefundPortalModule(),
  new ExecutiveReportingModule(),
  new TaxDebtAnalysisModule(),
]

/**
 * Returns all portal modules filtered by user role permissions
 */
export function getAuthorizedPortalModules(userRole?: string): BasePortalModule[] {
  return PORTAL_MODULES.filter((module) => module.hasAccess(userRole))
}
