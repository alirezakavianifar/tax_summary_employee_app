import type {
  HelpTourDefinition,
  HelpGuideArticle,
  HelpFaqItem,
  HelpChecklistItem,
} from '@/types/help'

/**
 * Normalizes Persian/Arabic text and digits for reliable client-side search.
 */
export function normalizePersianSearch(input: string): string {
  return input
    .trim()
    .toLowerCase()
    .replace(/ي/g, 'ی')
    .replace(/ك/g, 'ک')
    .replace(/\u200c/g, ' ')
    .replace(/[۰-۹]/g, (d) => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(d)))
    .replace(/[٠-٩]/g, (d) => String('٠١٢٣٤٥٦٧٨٩'.indexOf(d)))
    .replace(/\s+/g, ' ')
}

export const HELP_TOURS: HelpTourDefinition[] = [
  {
    id: 'tour-portal-intro',
    moduleKey: 'nav_home',
    title: 'آشنایی با محیط سامانه (شروع سریع)',
    description: 'معرفی نوار ابزار بالا، منوی کناری، جستجوی سریع و دسترسی به راهنما در کمتر از ۲ دقیقه.',
    estimatedMinutes: 2,
    badgeText: 'مقدماتی و عمومی',
    steps: [
      {
        id: 'intro-welcome',
        title: 'به سامانه یکپارچه خوش آمدید!',
        content:
          'این تور کوتاه شما را با بخش‌های اصلی رابط کاربری آشنا می‌کند. در هر لحظه می‌توانید با کلید Escape تور را ببندید یا با کلیدهای جهت‌نما بین مراحل جابجا شوید.',
        tip: 'در فارسی (راست‌به‌چپ)، کلید جهت چپ (←) مرحله بعد و جهت راست (→) مرحله قبل است.',
        placement: 'center',
      },
      {
        id: 'intro-sidebar-collapse',
        target: 'topbar-collapse',
        title: 'باز و بسته کردن منوی کناری',
        content:
          'برای داشتن فضای کاری بزرگ‌تر هنگام کار با جداول حقوق یا گزارش‌ها، می‌توانید منوی کناری را با این دکمه جمع یا باز کنید.',
        placement: 'bottom',
        optional: true,
      },
      {
        id: 'intro-sidebar-search',
        target: 'sidebar-search',
        title: 'جستجوی سریع در منوها',
        content:
          'به‌جای گشتن در زیرمنوها، کافی است بخشی از نام عملیات (مثل «استرداد»، «کارپوشه» یا «اکسل») را اینجا تایپ کنید تا گزینه مورد نظر فوراً فیلتر شود.',
        placement: 'left',
        optional: true,
      },
      {
        id: 'intro-sidebar-nav',
        target: 'sidebar-nav',
        title: 'ماژول‌ها و دسترسی‌های شما',
        content:
          'فقط بخش‌هایی که مطابق نقش سازمانی شما مجاز هستند در این منو نمایش داده می‌شوند. اگر ماژولی را نمی‌بینید، دسترسی آن از طریق مدیر سامانه قابل بررسی است.',
        placement: 'left',
        optional: true,
      },
      {
        id: 'intro-help-button',
        target: 'topbar-help',
        title: 'دکمه راهنمای هوشمند همین صفحه',
        content:
          'هر زمان در هر صفحه‌ای نیاز به راهنمایی داشتید، روی این علامت سؤال کلیک کنید یا کلید F1 را بزنید تا راهنمای اختصاصی همان صفحه باز شود.',
        tip: 'اطلاعات شما هنگام باز کردن کشوی راهنما از دست نمی‌رود.',
        placement: 'bottom',
      },
      {
        id: 'intro-user-menu',
        target: 'topbar-user-menu',
        title: 'حساب کاربری و تغییر رمز عبور',
        content:
          'از این منو می‌توانید نقش سازمانی خود را ببینید، رمز عبور را تغییر دهید یا به‌صورت ایمن از حساب کاربری خارج شوید.',
        placement: 'bottom',
        optional: true,
      },
    ],
  },
  {
    id: 'tour-evaluation',
    moduleKey: 'module_evaluation',
    title: 'تور ارزیابی و انتصاب کارکنان',
    description: 'نحوه مشاهده فرم‌های ارزیابی، ثبت داوطلب جدید، جستجو و چاپ شناسنامه استاندارد A4.',
    estimatedMinutes: 2,
    badgeText: 'سرمایه انسانی',
    steps: [
      {
        id: 'eval-intro',
        route: '/reports',
        target: 'eval-header',
        title: 'مدیریت فرم‌های ارزیابی و انتصاب',
        content:
          'در این بخش فهرست کامل فرم‌های ارزیابی کارکنان ثبت‌شده نمایش داده می‌شود. می‌توانید هر فرم را مشاهده، ویرایش یا با قالب استاندارد A4 چاپ کنید.',
        placement: 'bottom',
        optional: true,
      },
      {
        id: 'eval-actions',
        route: '/reports',
        target: 'eval-create-btn',
        title: 'ثبت فرم ارزیابی داوطلب جدید',
        content:
          'برای ثبت مشخصات فردی، سوابق اداری، مرخصی، اضافه کار و توانمندی‌های تخصصی یک کارمند جدید از این بخش وارد فرم ایجاد شوید.',
        tip: 'بارگذاری عکس پرسنلی با کیفیت مناسب در فرم باعث خروجی چاپی تمیزتر می‌شود.',
        placement: 'bottom',
        optional: true,
      },
      {
        id: 'eval-search',
        route: '/reports/search',
        title: 'جستجو و فیلتر پیشرفته',
        content:
          'در صفحه جستجو می‌توانید با کد ملی، نام، نام خانوادگی، شماره پرسنلی یا اداره محل خدمت سوابق را سریعاً پیدا کنید.',
        placement: 'center',
      },
    ],
  },
  {
    id: 'tour-payroll',
    moduleKey: 'module_payroll',
    title: 'تور حقوق و اضافه کار مشارکتی',
    description: 'آشنایی با دوره‌های ماهانه، تکمیل کاربرگ اداره من، کنترل سقف بودجه و خروجی اکسل.',
    estimatedMinutes: 3,
    badgeText: 'مالی و اضافه کار',
    steps: [
      {
        id: 'payroll-overview',
        route: '/payroll/cycles',
        target: 'payroll-header',
        title: 'دوره‌های محاسبه حقوق و اضافه کار',
        content:
          'هر ماه یک دوره جدید تعریف می‌شود و فایل اکسل پایه بین ادارات تابعه تفکیک می‌گردد. درصد پیشرفت و وضعیت ارسال هر واحد در همین صفحه قابل مشاهده است.',
        placement: 'bottom',
        optional: true,
      },
      {
        id: 'payroll-department',
        route: '/payroll/my-department',
        title: 'کارپوشه اختصاصی اداره من',
        content:
          'روسای ادارات و کارشناسان در این صفحه ساعات اضافه کار و مبلغ رفاهی پرسنل واحد خود را ویرایش می‌کنند. سامانه به‌صورت لحظه‌ای سقف بودجه و محدودیت ۱۲۰ ساعت را بررسی می‌کند.',
        tip: 'قبل از ارسال نهایی، می‌توانید تغییرات را به‌عنوان پیش‌نویس ذخیره کنید.',
        placement: 'center',
      },
      {
        id: 'payroll-quick',
        route: '/payroll',
        title: 'محاسبه و ادغام سریع تک‌نشست',
        content:
          'اگر فقط می‌خواهید فایل‌های اکسل را خارج از گردش کار ماهانه ادغام و پردازش کنید، از ابزار محاسبه سریع استفاده کنید.',
        placement: 'center',
      },
    ],
  },
  {
    id: 'tour-tax-refund',
    moduleKey: 'module_tax_refund',
    title: 'تور استرداد مالیات (مواد ۲۴۲ و ۲۴۳)',
    description: 'مراحل ثبت پرونده جدید، قبوض پرداختی (جدول الف)، محاسبه خسارت تاخیر و فرم‌های ۸گانه.',
    estimatedMinutes: 3,
    badgeText: 'استرداد مالیاتی',
    steps: [
      {
        id: 'refund-overview',
        route: '/refunds',
        target: 'refund-header',
        title: 'کارپوشه پرونده‌های استرداد مالیات',
        content:
          'تمام پرونده‌های استرداد اضافه پرداختی موضوع مواد ۲۴۲ و ۲۴۳ ق.م.م با وضعیت مرحله فعلی در این کارپوشه قابل پیگیری هستند.',
        placement: 'bottom',
        optional: true,
      },
      {
        id: 'refund-new',
        route: '/refunds/new',
        title: 'جادوگر ثبت پرونده جدید',
        content:
          'این فرم مرحله‌به‌مرحله اطلاعات مؤدی، قبوض پرداختی (جدول الف)، بدهی‌های کشف‌شده و تخصیص استرداد (جدول ب) را دریافت و اضافه پرداختی را به‌صورت سیستمی محاسبه می‌کند.',
        tip: 'ارقام فارسی یا انگلیسی به‌صورت خودکار یکسان‌سازی می‌شوند.',
        placement: 'center',
      },
      {
        id: 'refund-calc',
        route: '/refunds/calculator',
        title: 'شبیه‌ساز و محاسبه‌گر برخط',
        content:
          'پیش از ثبت رسمی پرونده، می‌توانید خسارت تاخیر ماده ۲۴۳ (۱.۵ درصد ماهانه) و مبالغ استردادی را در این شبیه‌ساز امتحان کنید.',
        placement: 'center',
      },
    ],
  },
  {
    id: 'tour-reporting',
    moduleKey: 'module_reporting',
    title: 'تور گزارش‌های مدیریتی و هوش تجاری',
    description: 'استفاده از داشبورد KPI، کاتالوگ گزارش‌های استاندارد، گزارش‌ساز پویا و الگوهای ذخیره‌شده.',
    estimatedMinutes: 2,
    badgeText: 'هوش تجاری',
    steps: [
      {
        id: 'rep-dashboard',
        route: '/reporting',
        title: 'داشبورد شاخص‌های کلیدی (KPI)',
        content:
          'نمای تحلیلی کلان سازمان شامل شاخص‌های عملکرد، وضعیت بودجه اضافه کار و روند پرونده‌های استرداد در این صفحه تجمیع شده است.',
        placement: 'center',
      },
      {
        id: 'rep-standard',
        route: '/reporting/standard',
        title: 'کاتالوگ گزارش‌های استاندارد و اکسل پویا',
        content:
          'گزارش‌های مصوب مدیریتی را اجرا کنید و در صورت داشتن دسترسی، با بارگذاری فایل اکسل یا اتصال به SQL Server گزارش جدید بسازید.',
        placement: 'center',
      },
      {
        id: 'rep-builder',
        route: '/reporting/builder',
        title: 'گزارش‌ساز پویا و فیلترهای چندبعدی',
        content:
          'فیلدهای دلخواه، شروط فیلتر و گروه‌بندی را انتخاب کنید و خروجی را برای استفاده‌های بعدی در بخش «گزارش‌های ذخیره‌شده» نگه‌دارید.',
        placement: 'center',
      },
    ],
  },
  {
    id: 'tour-tax-debt',
    moduleKey: 'module_tax_debt',
    title: 'تور میزکار تحلیل بدهی مالیاتی',
    description: 'بارگذاری صورت وضعیت مؤدی (اکسل/PDF/SQL)، تفکیک تهاتر و محاسبه جرایم دیرکرد.',
    estimatedMinutes: 2,
    badgeText: 'تحلیل بدهی',
    steps: [
      {
        id: 'debt-workspace',
        route: '/tax-debt',
        title: 'سه روش دریافت صورت وضعیت مؤدی',
        content:
          'در میزکار بدهی می‌توانید صورت حساب مؤدی را از فایل اکسل/CSV، فایل PDF سامانه مالیاتی یا به‌صورت مستقیم از SQL Server دریافت کنید.',
        tip: 'سامانه پرداختی‌های تسویه‌شده را از تهاتر و تعدیلات به‌صورت خودکار تفکیک می‌کند.',
        placement: 'center',
      },
      {
        id: 'debt-penalty',
        route: '/tax-debt',
        title: 'محاسبه جرایم و خروجی اکسل چندبرگی',
        content:
          'پس از تحلیل ردیف‌ها، جرایم دیرکرد ماده ۱۹۰ (۲.۵٪ ماهانه) و ارزش افزوده (۲٪ ماهانه) محاسبه شده و می‌توانید خروجی اکسل یا چاپ A4 تهیه کنید.',
        placement: 'center',
      },
    ],
  },
]

export const HELP_GUIDES: HelpGuideArticle[] = [
  {
    id: 'guide-home',
    moduleKey: 'nav_home',
    routePatterns: ['/'],
    title: 'صفحه اصلی پرتال یکپارچه',
    summary: 'نقطه ورود به تمام ماژول‌های مجاز بر اساس نقش سازمانی شما.',
    steps: [
      { title: 'انتخاب ماژول', description: 'از کارت‌های صفحه اصلی یا منوی کناری راست، سامانه مورد نظر را انتخاب کنید.' },
      { title: 'جستجوی سریع', description: 'با نوار جستجو در بالای منوی کناری، هر عملیات را با نام فارسی سریعاً پیدا کنید.' },
      { title: 'دسترسی به راهنما', description: 'کلید F1 یا دکمه «؟» در نوار بالا همیشه راهنمای صفحه فعال را باز می‌کند.' },
    ],
    commonMistakes: [
      'اگر ماژولی در صفحه اصلی دیده نمی‌شود، ممکن است نقش کاربری شما مجوز مشاهده آن را نداشته باشد.',
    ],
    tips: [
      'برای فضای کاری بیشتر هنگام کار با جداول بزرگ، منوی کناری را جمع کنید.',
    ],
    relatedTourId: 'tour-portal-intro',
  },
  {
    id: 'guide-evaluation',
    moduleKey: 'module_evaluation',
    routePatterns: ['/reports', '/reports/*'],
    title: 'ارزیابی و گزارش‌دهی ارتقاء و انتصاب',
    summary: 'مدیریت فرم‌های ارزیابی عملکرد، سوابق اداری، جستجوی پیشرفته و چاپ شناسنامه A4.',
    steps: [
      { title: 'مشاهده فهرست فرم‌ها', description: 'در صفحه /reports فهرست فرم‌های ثبت‌شده همراه با امکان ویرایش و چاپ قرار دارد.' },
      { title: 'ثبت داوطلب جدید', description: 'اطلاعات فردی، سوابق مرخصی/مأموریت و شاخص‌های عملکردی را تکمیل و ذخیره کنید.' },
      { title: 'جستجو و چاپ استاندارد', description: 'از بخش جستجو برای یافتن سریع پرونده با کد ملی استفاده کنید و سپس از دکمه چاپ A4 خروجی بگیرید.' },
    ],
    commonMistakes: [
      'فراموش کردن ذخیره تغییرات قبل از فشردن دکمه چاپ.',
      'وارد کردن کد ملی با تعداد ارقام کمتر از ۱۰ رقم.',
    ],
    tips: [
      'هنگام چاپ A4، دکمه‌ها و منوی کناری به‌صورت خودکار مخفی می‌شوند.',
    ],
    relatedTourId: 'tour-evaluation',
  },
  {
    id: 'guide-payroll',
    moduleKey: 'module_payroll',
    routePatterns: ['/payroll', '/payroll/*'],
    title: 'حقوق و اضافه کار مشارکتی',
    summary: 'تعریف دوره‌های ماهانه، تکمیل کاربرگ ادارات، کنترل سقف بودجه و تجمیع اکسل.',
    steps: [
      { title: 'انتخاب دوره فعال', description: 'از بخش «دوره‌های محاسبه» یا «کارپوشه اداره من» دوره ماهانه جاری را باز کنید.' },
      { title: 'ثبت ساعات و رفاهی', description: 'ساعات اضافه کار و مبالغ رفاهی را وارد کنید؛ محاسبه مجموع به‌صورت آنی انجام می‌شود.' },
      { title: 'ارسال جهت تایید', description: 'پس از اطمینان از عدم تخطی از سقف بودجه و حد مجاز ساعت، کاربرگ را ارسال نمایید.' },
    ],
    commonMistakes: [
      'وارد کردن ساعت اضافه کار بالاتر از سقف ۱۲۰ ساعت قانونی بدون مجوز.',
      'ارسال نهایی کاربرگ در حالی که خطای اعتبارسنجی قرمز در جدول باقی مانده است.',
    ],
    tips: [
      'در صورت بازگشت کاربرگ توسط مدیر، یادداشت دلیل بازگشت را در بالای فرم بررسی کنید.',
    ],
    relatedTourId: 'tour-payroll',
  },
  {
    id: 'guide-refunds',
    moduleKey: 'module_tax_refund',
    routePatterns: ['/refunds', '/refunds/*'],
    title: 'استرداد مالیات (مواد ۲۴۲ و ۲۴۳)',
    summary: 'ثبت مکانیزه پرونده استرداد، قبوض پرداختی، تخصیص استرداد، خسارت تاخیر و چاپ فرم‌های ۸گانه.',
    steps: [
      { title: 'ایجاد پرونده جدید', description: 'با استفاده از جادوگر /refunds/new مشخصات مؤدی و منبع مالیاتی را وارد کنید.' },
      { title: 'ثبت قبوض جدول الف و تخصیص جدول ب', description: 'فیش‌های پرداختی را ثبت کرده و میزان تهاتر/استرداد را کنترل نمایید.' },
      { title: 'محاسبه خسارت تاخیر', description: 'خسارت ماده ۲۴۳ (۱.۵٪ ماهانه) به‌صورت خودکار یا از طریق شبیه‌ساز محاسبه می‌شود.' },
    ],
    commonMistakes: [
      'عدم تطابق جمع مبالغ جدول الف با مبلغ اضافه پرداختی اعلام‌شده.',
      'انتخاب نادرست مرحله قطعیت پرونده که روی تاریخ مبنای خسارت اثر می‌گذارد.',
    ],
    tips: [
      'قبل از نهایی‌سازی، از «شبیه‌ساز و محاسبه‌گر برخط» برای کنترل عددی استفاده کنید.',
    ],
    relatedTourId: 'tour-tax-refund',
  },
  {
    id: 'guide-reporting',
    moduleKey: 'module_reporting',
    routePatterns: ['/reporting', '/reporting/*'],
    title: 'هوش تجاری و گزارش‌های مدیریتی',
    summary: 'داشبورد KPI، گزارش‌های استاندارد، گزارش‌ساز پویا و مدیریت الگوهای ذخیره‌شده.',
    steps: [
      { title: 'بررسی داشبورد KPI', description: 'روندهای کلان ماهانه و هشدارهای انحراف بودجه را در صفحه اصلی گزارش‌ها پایش کنید.' },
      { title: 'اجرای گزارش‌های استاندارد', description: 'از کاتالوگ استاندارد گزارش مورد نظر را انتخاب، فیلتر و به اکسل صادر کنید.' },
      { title: 'ذخیره الگوهای پرکاربرد', description: 'در گزارش‌ساز پویا می‌توانید ترکیب فیلترها را برای استفاده مجدد ذخیره نمایید.' },
    ],
    commonMistakes: [
      'اجرای گزارش بدون تنظیم بازه تاریخی، که ممکن است باعث حجیم شدن خروجی شود.',
    ],
    tips: [
      'با دسترسی مدیریتی می‌توانید فایل اکسل دلخواه را به یک گزارش پویای جدید تبدیل کنید.',
    ],
    relatedTourId: 'tour-reporting',
  },
  {
    id: 'guide-tax-debt',
    moduleKey: 'module_tax_debt',
    routePatterns: ['/tax-debt', '/tax-debt/*'],
    title: 'میزکار تحلیل بدهی و صورت وضعیت مالیاتی',
    summary: 'دریافت صورت حساب مؤدی، تفکیک سنوات و تهاتر، و محاسبه خودکار جرایم دیرکرد.',
    steps: [
      { title: 'انتخاب منبع داده', description: 'فایل اکسل/CSV، PDF صورت وضعیت یا جدول SQL Server را انتخاب کنید.' },
      { title: 'بررسی تهاتر و پرداختی‌ها', description: 'مانده خالص بدهی هر سال و نوع مالیات پس از کسر پرداختی و تهاتر نمایش داده می‌شود.' },
      { title: 'دریافت خروجی', description: 'نتیجه تحلیل جرایم را در قالب اکسل چندبرگی یا گزارش چاپی A4 دریافت کنید.' },
    ],
    commonMistakes: [
      'بارگذاری فایل اکسل با سطرهای تجمیعی اضافی که ساختار ستون‌ها را به هم می‌زند.',
    ],
    tips: [
      'قبل از ذخیره نهایی پرونده، تب خلاصه سنوات را با تراز نهایی مؤدی مقایسه کنید.',
    ],
    relatedTourId: 'tour-tax-debt',
  },
  {
    id: 'guide-admin',
    moduleKey: 'module_admin',
    routePatterns: ['/admin', '/admin/*'],
    title: 'مدیریت سیستم، کاربران و دسترسی‌ها',
    summary: 'مدیریت نقش‌ها، منوهای پویا، برندینگ، قوانین اضافه کار و پایش لاگ‌های امنیتی.',
    steps: [
      { title: 'مدیریت کاربران و نقش‌ها', description: 'کاربران را تعریف کرده و به اداره و نقش سازمانی صحیح متصل کنید.' },
      { title: 'تنظیم منوها', description: 'از /admin/menu-settings می‌توانید منوها را برای هر نقش نمایش یا مخفی کنید.' },
      { title: 'بررسی لاگ‌های امنیتی', description: 'تمام تغییرات مهم ثبت‌شده در سامانه در بخش لاگ‌ها قابل ردیابی است.' },
    ],
    commonMistakes: [
      'مخفی‌سازی سهوی یک منوی اصلی برای تمام نقش‌ها بدون تست با کاربر غیرمدیر.',
    ],
    tips: [
      'از حالت «ویرایش منو» در پایین منوی کناری می‌توانید ترتیب و عنوان‌ها را به‌سرعت تنظیم کنید.',
    ],
    roles: ['Admin'],
  },
  {
    id: 'guide-change-password',
    moduleKey: 'nav_home',
    routePatterns: ['/change-password'],
    title: 'تغییر رمز عبور حساب کاربری',
    summary: 'راهنمای انتخاب رمز عبور امن برای حفاظت از اطلاعات سازمانی.',
    steps: [
      { title: 'ورود رمز فعلی', description: 'ابتدا رمز عبور فعلی خود را دقیق وارد کنید.' },
      { title: 'انتخاب رمز جدید', description: 'ترکیبی از حروف بزرگ، کوچک، اعداد و نمادها استفاده کنید.' },
    ],
    commonMistakes: [
      'استفاده از کد ملی یا شماره پرسنلی به‌عنوان رمز عبور.',
    ],
    tips: [
      'پس از تغییر رمز، دیگران را از رمز جدید مطلع نکنید و در سیستم‌های مشترک از دکمه خروج استفاده کنید.',
    ],
  },
]

export const HELP_FAQS: HelpFaqItem[] = [
  {
    id: 'faq-shortcut',
    category: 'general',
    categoryLabel: 'عمومی و کاربری',
    question: 'چگونه سریع‌ترین راهنمای هر صفحه را باز کنم؟',
    answer:
      'در هر صفحه‌ای از سامانه، کلید F1 را بزنید یا روی دکمه علامت سؤال (؟) در نوار بالایی کلیک کنید تا راهنمای اختصاصی همان صفحه باز شود.',
    keywords: ['f1', 'راهنما', 'کمک', 'میانبر', 'تور'],
  },
  {
    id: 'faq-access',
    category: 'general',
    categoryLabel: 'عمومی و کاربری',
    question: 'چرا برخی از منوها یا دکمه‌ها برای من نمایش داده نمی‌شوند؟',
    answer:
      'نمایش منوها و عملیات‌ها بر اساس نقش سازمانی شما (کارمند، رئیس اداره، کارشناس، مدیر کل یا مدیر ارشد) و تنظیمات منوی پویا کنترل می‌شود. در صورت نیاز به دسترسی جدید با مدیر سامانه تماس بگیرید.',
    keywords: ['دسترسی', 'نقش', 'منو', 'مخفی', 'مجوز'],
  },
  {
    id: 'faq-print',
    category: 'general',
    categoryLabel: 'عمومی و کاربری',
    question: 'چگونه فرم‌ها و گزارش‌ها را به‌صورت استاندارد A4 چاپ کنم؟',
    answer:
      'روی دکمه چاپ داخل صفحه کلیک کنید (یا Ctrl+P بزنید). نوار بالا، منوی کناری و دکمه‌های راهنما به‌صورت خودکار در نسخه چاپی مخفی می‌شوند تا صفحه A4 تمیز باشد.',
    keywords: ['چاپ', 'a4', 'پرینت', 'pdf'],
  },
  {
    id: 'faq-overtime-cap',
    category: 'payroll',
    categoryLabel: 'حقوق و اضافه کار',
    question: 'سقف مجاز ساعت اضافه کار چیست و اگر بیشتر وارد شود چه رخ می‌دهد؟',
    answer:
      'در حالت پیش‌فرض محدودیت قانونی ۱۲۰ ساعت اضافه کار کنترل می‌شود (مگر آنکه مدیر ارشد قوانین اعتبارسنجی را تغییر دهد). در صورت عبور از سقف، سامانه هشدار یا خطای اعتبارسنجی نمایش می‌دهد.',
    keywords: ['اضافه کار', 'سقف', '۱۲۰', 'اعتبارسنجی', 'بودجه'],
  },
  {
    id: 'faq-refund-243',
    category: 'refund',
    categoryLabel: 'استرداد مالیات',
    question: 'خسارت تاخیر موضوع ماده ۲۴۳ چگونه محاسبه می‌شود؟',
    answer:
      'مطابق ماده ۲۴۳ ق.م.م، در صورت تاخیر در استرداد اضافه پرداختی پس از مهلت قانونی، خسارت تاخیر به نرخ ۱.۵ درصد در ماه محاسبه می‌گردد. می‌توانید در صفحه شبیه‌ساز استرداد (/refunds/calculator) اعداد را تست کنید.',
    keywords: ['ماده ۲۴۳', 'خسارت', 'تاخیر', '۱.۵', 'استرداد'],
  },
  {
    id: 'faq-refund-242',
    category: 'refund',
    categoryLabel: 'استرداد مالیات',
    question: 'تفاوت استرداد ماده ۲۴۲ و ماده ۲۴۳ چیست؟',
    answer:
      'ماده ۲۴۲ مربوط به اشتباه در محاسبه و اضافه دریافتی ناشی از اشتباه در اعمال نرخ یا محاسبات است، در حالی که ماده ۲۴۳ ناظر بر پرداخت‌های اضافه ناشی از آرای مراجع حل اختلاف و استرداد پس از قطعیت است.',
    keywords: ['ماده ۲۴۲', 'ماده ۲۴۳', 'ق.م.م', 'تفاوت'],
  },
  {
    id: 'faq-debt-190',
    category: 'tax-debt',
    categoryLabel: 'تحلیل بدهی مالیاتی',
    question: 'در میزکار بدهی چه نرخ جریمه‌ای برای دیرکرد محاسبه می‌شود؟',
    answer:
      'میزکار بدهی جریمه دیرکرد ماده ۱۹۰ قانون مالیات‌های مستقیم را به نرخ ۲.۵ درصد ماهانه و جریمه ارزش افزوده را به نرخ ۲ درصد ماهانه (روزشمار/ماه‌به‌ماه) محاسبه می‌کند.',
    keywords: ['ماده ۱۹۰', 'جریمه', 'دیرکرد', 'ارزش افزوده', 'بدهی'],
  },
  {
    id: 'faq-digits',
    category: 'general',
    categoryLabel: 'عمومی و کاربری',
    question: 'آیا هنگام تایپ اعداد باید صفحه‌کلید روی انگلیسی باشد؟',
    answer:
      'خیر. در فرم‌های کلیدی سامانه می‌توانید اعداد را فارسی یا انگلیسی وارد کنید؛ سامانه هنگام ارسال، ارقام را به‌صورت خودکار یکسان‌سازی می‌کند.',
    keywords: ['اعداد', 'فارسی', 'انگلیسی', 'کیبورد'],
  },
]

export const HELP_CHECKLIST_ITEMS: HelpChecklistItem[] = [
  {
    id: 'check-intro',
    moduleKey: 'nav_home',
    title: 'آشنایی با محیط کاربری و منوی کناری',
    description: 'تور کوتاه ۲ دقیقه‌ای نوار بالا، جستجوی سریع و راهنمای هوشمند.',
    tourId: 'tour-portal-intro',
    href: '/',
  },
  {
    id: 'check-password',
    moduleKey: 'nav_home',
    title: 'بررسی و ایمن‌سازی رمز عبور',
    description: 'مطمئن شوید رمز عبور اولیه خود را به یک رمز قوی تغییر داده‌اید.',
    href: '/change-password',
  },
  {
    id: 'check-evaluation',
    moduleKey: 'module_evaluation',
    title: 'مرور بخش ارزیابی و انتصاب کارکنان',
    description: 'آشنایی با فهرست فرم‌ها، ثبت داوطلب جدید و چاپ A4.',
    tourId: 'tour-evaluation',
    href: '/reports',
  },
  {
    id: 'check-payroll',
    moduleKey: 'module_payroll',
    title: 'آشنایی با کارپوشه حقوق و اضافه کار',
    description: 'یادگیری تکمیل کاربرگ اداره، کنترل سقف ساعت و ارسال نهایی.',
    tourId: 'tour-payroll',
    href: '/payroll/my-department',
  },
  {
    id: 'check-refund',
    moduleKey: 'module_tax_refund',
    title: 'تور استرداد مالیات (مواد ۲۴۲ و ۲۴۳)',
    description: 'آشنایی با ثبت قبوض، جدول تخصیص و شبیه‌ساز خسارت تاخیر.',
    tourId: 'tour-tax-refund',
    href: '/refunds',
  },
  {
    id: 'check-reporting',
    moduleKey: 'module_reporting',
    title: 'مرور گزارش‌های مدیریتی و داشبورد KPI',
    description: 'آشنایی با گزارش‌های استاندارد و گزارش‌ساز پویا.',
    tourId: 'tour-reporting',
    href: '/reporting',
  },
  {
    id: 'check-tax-debt',
    moduleKey: 'module_tax_debt',
    title: 'آشنایی با میزکار تحلیل بدهی مالیاتی',
    description: 'بارگذاری صورت حساب مؤدی و محاسبه جرایم دیرکرد.',
    tourId: 'tour-tax-debt',
    href: '/tax-debt',
  },
]

function matchesRoutePattern(pathname: string, pattern: string): boolean {
  if (pattern.endsWith('/*')) {
    const prefix = pattern.slice(0, -2)
    return pathname === prefix || pathname.startsWith(`${prefix}/`)
  }
  return pathname === pattern
}

/**
 * Finds the best matching contextual guide for the current Next.js pathname.
 */
export function getGuideForPathname(pathname: string): HelpGuideArticle | undefined {
  const normalized = pathname.replace(/\/+$/, '') || '/'
  // Prefer exact matches before wildcard matches
  const exact = HELP_GUIDES.find((g) => g.routePatterns.includes(normalized))
  if (exact) return exact
  return HELP_GUIDES.find((g) =>
    g.routePatterns.some((pattern) => matchesRoutePattern(normalized, pattern))
  )
}

export function getTourById(tourId: string): HelpTourDefinition | undefined {
  return HELP_TOURS.find((t) => t.id === tourId)
}
