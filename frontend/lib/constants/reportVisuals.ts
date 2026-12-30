import type {
  ReportCardStyle,
  ReportHoverEffect,
  ReportRowHighlightMode,
  ReportTableDensity,
  ReportVisualSettings,
  ReportVisualTheme,
} from '@/types/reporting'
import type {
  ReportCategoryBarConfig,
  ReportVisualPolicy,
  ReportVisualPresetDefaults,
} from '@/types/systemSettings'

export type ReportOriginKind = 'System' | 'Excel' | 'SqlServer' | 'Preset'

export interface ReportThemePalette {
  key: Exclude<ReportVisualTheme, 'auto'>
  label: string
  swatchGradient: string
  topBannerGradient: string
  cardTint: string
  leftAccentBorder: string
  glowHover: string
  pulseRing: string
  iconBg: string
  badgeTint: string
  runButton: string
  titleHover: string
  headerTopBorder: string
  dataBarBg: string
  liveDotBg: string
  liveDotPing: string
  pillSolidActive: string
  pillSoftActive: string
  pillOutlineActive: string
  pillUnderlineActive: string
  pillDropTarget: string
}

export const REPORT_THEME_PALETTES: ReportThemePalette[] = [
  {
    key: 'amber',
    label: 'کهربایی / طلایی',
    swatchGradient: 'from-amber-500 to-orange-600',
    topBannerGradient: 'bg-gradient-to-l from-amber-500 via-orange-500 to-amber-600',
    cardTint: 'border-amber-200/80 bg-gradient-to-b from-white to-amber-50/25 hover:border-amber-400',
    leftAccentBorder: 'border-s-4 border-s-amber-500',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(217,119,6,0.28)]',
    pulseRing: 'ring-1 ring-amber-400/45',
    iconBg: 'bg-amber-50 text-amber-700 border-amber-200',
    badgeTint: 'bg-amber-50 text-amber-700 border-amber-200',
    runButton: 'text-amber-700 bg-amber-50 group-hover:bg-amber-600 group-hover:text-white',
    titleHover: 'group-hover:text-amber-700',
    headerTopBorder: 'border-t-4 border-t-amber-500',
    dataBarBg: 'bg-amber-500/15',
    liveDotBg: 'bg-amber-500',
    liveDotPing: 'bg-amber-400',
    pillSolidActive: 'bg-amber-600 text-white border-amber-600 shadow-xs shadow-amber-600/25',
    pillSoftActive: 'bg-amber-100 text-amber-900 border-amber-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-amber-700 border-amber-500 ring-1 ring-amber-400/50',
    pillUnderlineActive: 'bg-amber-50/70 text-amber-800 border-b-amber-600',
    pillDropTarget: 'ring-2 ring-amber-500 bg-amber-50 border-amber-400 scale-[1.03]',
  },
  {
    key: 'blue',
    label: 'آبی اقیانوسی',
    swatchGradient: 'from-blue-600 to-indigo-600',
    topBannerGradient: 'bg-gradient-to-l from-blue-600 via-indigo-600 to-blue-700',
    cardTint: 'border-blue-200 bg-gradient-to-b from-white to-blue-50/25 hover:border-blue-400',
    leftAccentBorder: 'border-s-4 border-s-blue-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(37,99,235,0.28)]',
    pulseRing: 'ring-1 ring-blue-400/45',
    iconBg: 'bg-blue-50 text-blue-700 border-blue-200',
    badgeTint: 'bg-blue-50 text-blue-700 border-blue-200',
    runButton: 'text-blue-700 bg-blue-50 group-hover:bg-blue-600 group-hover:text-white',
    titleHover: 'group-hover:text-blue-700',
    headerTopBorder: 'border-t-4 border-t-blue-600',
    dataBarBg: 'bg-blue-500/15',
    liveDotBg: 'bg-blue-500',
    liveDotPing: 'bg-blue-400',
    pillSolidActive: 'bg-blue-600 text-white border-blue-600 shadow-xs shadow-blue-600/25',
    pillSoftActive: 'bg-blue-100 text-blue-900 border-blue-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-blue-700 border-blue-500 ring-1 ring-blue-400/50',
    pillUnderlineActive: 'bg-blue-50/70 text-blue-800 border-b-blue-600',
    pillDropTarget: 'ring-2 ring-blue-500 bg-blue-50 border-blue-400 scale-[1.03]',
  },
  {
    key: 'emerald',
    label: 'زمردی / سبز',
    swatchGradient: 'from-emerald-600 to-teal-600',
    topBannerGradient: 'bg-gradient-to-l from-emerald-600 via-teal-600 to-emerald-700',
    cardTint: 'border-emerald-200 bg-gradient-to-b from-white to-emerald-50/25 hover:border-emerald-400',
    leftAccentBorder: 'border-s-4 border-s-emerald-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(5,150,105,0.26)]',
    pulseRing: 'ring-1 ring-emerald-400/45',
    iconBg: 'bg-emerald-50 text-emerald-700 border-emerald-200',
    badgeTint: 'bg-emerald-50 text-emerald-700 border-emerald-200',
    runButton: 'text-emerald-700 bg-emerald-50 group-hover:bg-emerald-600 group-hover:text-white',
    titleHover: 'group-hover:text-emerald-700',
    headerTopBorder: 'border-t-4 border-t-emerald-600',
    dataBarBg: 'bg-emerald-500/15',
    liveDotBg: 'bg-emerald-500',
    liveDotPing: 'bg-emerald-400',
    pillSolidActive: 'bg-emerald-600 text-white border-emerald-600 shadow-xs shadow-emerald-600/25',
    pillSoftActive: 'bg-emerald-100 text-emerald-900 border-emerald-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-emerald-700 border-emerald-500 ring-1 ring-emerald-400/50',
    pillUnderlineActive: 'bg-emerald-50/70 text-emerald-800 border-b-emerald-600',
    pillDropTarget: 'ring-2 ring-emerald-500 bg-emerald-50 border-emerald-400 scale-[1.03]',
  },
  {
    key: 'purple',
    label: 'بنفش سلطنتی',
    swatchGradient: 'from-purple-600 to-violet-700',
    topBannerGradient: 'bg-gradient-to-l from-purple-600 via-violet-600 to-purple-700',
    cardTint: 'border-purple-200 bg-gradient-to-b from-white to-purple-50/25 hover:border-purple-400',
    leftAccentBorder: 'border-s-4 border-s-purple-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(147,51,234,0.26)]',
    pulseRing: 'ring-1 ring-purple-400/45',
    iconBg: 'bg-purple-50 text-purple-700 border-purple-200',
    badgeTint: 'bg-purple-50 text-purple-700 border-purple-200',
    runButton: 'text-purple-700 bg-purple-50 group-hover:bg-purple-600 group-hover:text-white',
    titleHover: 'group-hover:text-purple-700',
    headerTopBorder: 'border-t-4 border-t-purple-600',
    dataBarBg: 'bg-purple-500/15',
    liveDotBg: 'bg-purple-500',
    liveDotPing: 'bg-purple-400',
    pillSolidActive: 'bg-purple-600 text-white border-purple-600 shadow-xs shadow-purple-600/25',
    pillSoftActive: 'bg-purple-100 text-purple-900 border-purple-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-purple-700 border-purple-500 ring-1 ring-purple-400/50',
    pillUnderlineActive: 'bg-purple-50/70 text-purple-800 border-b-purple-600',
    pillDropTarget: 'ring-2 ring-purple-500 bg-purple-50 border-purple-400 scale-[1.03]',
  },
  {
    key: 'rose',
    label: 'سرخ گلی / یاقوتی',
    swatchGradient: 'from-rose-600 to-pink-600',
    topBannerGradient: 'bg-gradient-to-l from-rose-600 via-pink-600 to-rose-700',
    cardTint: 'border-rose-200 bg-gradient-to-b from-white to-rose-50/25 hover:border-rose-400',
    leftAccentBorder: 'border-s-4 border-s-rose-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(225,29,72,0.25)]',
    pulseRing: 'ring-1 ring-rose-400/45',
    iconBg: 'bg-rose-50 text-rose-700 border-rose-200',
    badgeTint: 'bg-rose-50 text-rose-700 border-rose-200',
    runButton: 'text-rose-700 bg-rose-50 group-hover:bg-rose-600 group-hover:text-white',
    titleHover: 'group-hover:text-rose-700',
    headerTopBorder: 'border-t-4 border-t-rose-600',
    dataBarBg: 'bg-rose-500/15',
    liveDotBg: 'bg-rose-500',
    liveDotPing: 'bg-rose-400',
    pillSolidActive: 'bg-rose-600 text-white border-rose-600 shadow-xs shadow-rose-600/25',
    pillSoftActive: 'bg-rose-100 text-rose-900 border-rose-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-rose-700 border-rose-500 ring-1 ring-rose-400/50',
    pillUnderlineActive: 'bg-rose-50/70 text-rose-800 border-b-rose-600',
    pillDropTarget: 'ring-2 ring-rose-500 bg-rose-50 border-rose-400 scale-[1.03]',
  },
  {
    key: 'cyan',
    label: 'فیروزه‌ای / آبی روشن',
    swatchGradient: 'from-cyan-600 to-sky-600',
    topBannerGradient: 'bg-gradient-to-l from-cyan-600 via-sky-600 to-cyan-700',
    cardTint: 'border-cyan-200 bg-gradient-to-b from-white to-cyan-50/25 hover:border-cyan-400',
    leftAccentBorder: 'border-s-4 border-s-cyan-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(8,145,178,0.26)]',
    pulseRing: 'ring-1 ring-cyan-400/45',
    iconBg: 'bg-cyan-50 text-cyan-700 border-cyan-200',
    badgeTint: 'bg-cyan-50 text-cyan-700 border-cyan-200',
    runButton: 'text-cyan-700 bg-cyan-50 group-hover:bg-cyan-600 group-hover:text-white',
    titleHover: 'group-hover:text-cyan-700',
    headerTopBorder: 'border-t-4 border-t-cyan-600',
    dataBarBg: 'bg-cyan-500/15',
    liveDotBg: 'bg-cyan-500',
    liveDotPing: 'bg-cyan-400',
    pillSolidActive: 'bg-cyan-600 text-white border-cyan-600 shadow-xs shadow-cyan-600/25',
    pillSoftActive: 'bg-cyan-100 text-cyan-900 border-cyan-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-cyan-700 border-cyan-500 ring-1 ring-cyan-400/50',
    pillUnderlineActive: 'bg-cyan-50/70 text-cyan-800 border-b-cyan-600',
    pillDropTarget: 'ring-2 ring-cyan-500 bg-cyan-50 border-cyan-400 scale-[1.03]',
  },
  {
    key: 'indigo',
    label: 'نیلی تیره / لاجوردی',
    swatchGradient: 'from-indigo-600 to-slate-800',
    topBannerGradient: 'bg-gradient-to-l from-indigo-600 via-indigo-700 to-slate-900',
    cardTint: 'border-indigo-200 bg-gradient-to-b from-white to-indigo-50/25 hover:border-indigo-400',
    leftAccentBorder: 'border-s-4 border-s-indigo-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(79,70,229,0.28)]',
    pulseRing: 'ring-1 ring-indigo-400/45',
    iconBg: 'bg-indigo-50 text-indigo-700 border-indigo-200',
    badgeTint: 'bg-indigo-50 text-indigo-700 border-indigo-200',
    runButton: 'text-indigo-700 bg-indigo-50 group-hover:bg-indigo-600 group-hover:text-white',
    titleHover: 'group-hover:text-indigo-700',
    headerTopBorder: 'border-t-4 border-t-indigo-600',
    dataBarBg: 'bg-indigo-500/15',
    liveDotBg: 'bg-indigo-500',
    liveDotPing: 'bg-indigo-400',
    pillSolidActive: 'bg-indigo-600 text-white border-indigo-600 shadow-xs shadow-indigo-600/25',
    pillSoftActive: 'bg-indigo-100 text-indigo-900 border-indigo-300 shadow-2xs',
    pillOutlineActive: 'bg-white text-indigo-700 border-indigo-500 ring-1 ring-indigo-400/50',
    pillUnderlineActive: 'bg-indigo-50/70 text-indigo-800 border-b-indigo-600',
    pillDropTarget: 'ring-2 ring-indigo-500 bg-indigo-50 border-indigo-400 scale-[1.03]',
  },
  {
    key: 'slate',
    label: 'سنگی / خنثی',
    swatchGradient: 'from-slate-600 to-zinc-800',
    topBannerGradient: 'bg-gradient-to-l from-slate-700 via-slate-800 to-zinc-900',
    cardTint: 'border-slate-200/90 bg-white hover:border-slate-400',
    leftAccentBorder: 'border-s-4 border-s-slate-600',
    glowHover: 'hover:shadow-[0_12px_28px_-8px_rgba(51,65,85,0.22)]',
    pulseRing: 'ring-1 ring-slate-400/45',
    iconBg: 'bg-slate-100 text-slate-700 border-slate-200',
    badgeTint: 'bg-slate-100 text-slate-700 border-slate-200',
    runButton: 'text-slate-700 bg-slate-100 group-hover:bg-slate-800 group-hover:text-white',
    titleHover: 'group-hover:text-slate-900',
    headerTopBorder: 'border-t-4 border-t-slate-700',
    dataBarBg: 'bg-slate-500/15',
    liveDotBg: 'bg-slate-500',
    liveDotPing: 'bg-slate-400',
    pillSolidActive: 'bg-slate-800 text-white border-slate-800 shadow-xs shadow-slate-800/25',
    pillSoftActive: 'bg-slate-200 text-slate-900 border-slate-400 shadow-2xs',
    pillOutlineActive: 'bg-white text-slate-800 border-slate-600 ring-1 ring-slate-400/50',
    pillUnderlineActive: 'bg-slate-100 text-slate-900 border-b-slate-800',
    pillDropTarget: 'ring-2 ring-slate-600 bg-slate-100 border-slate-500 scale-[1.03]',
  },
]

const PALETTE_MAP: Record<string, ReportThemePalette> = Object.fromEntries(
  REPORT_THEME_PALETTES.map((p) => [p.key, p])
)

export const CARD_STYLE_OPTIONS: { value: ReportCardStyle; label: string; description: string }[] = [
  { value: 'classic', label: 'کلاسیک استاندارد', description: 'کارت شفاف با حاشیه ظریف و پس‌زمینه ملایم' },
  { value: 'top-banner', label: 'نوار رنگی بالا', description: 'نوار گرادیانت رنگی در بالای کارت برای تفکیک سریع' },
  { value: 'glass', label: 'شیشه‌ای مات (Glass)', description: 'پس‌زمینه نیمه‌شفاف با افکت بلور مدرن' },
  { value: 'elevated', label: 'برجسته سه‌بعدی', description: 'سایه لایه‌ای و عمق بیشتر کارت در صفحه' },
  { value: 'left-accent', label: 'حاشیه شاخص کناری', description: 'خط رنگی ضخیم در لبه ابتدایی کارت (RTL)' },
]

export const HOVER_EFFECT_OPTIONS: { value: ReportHoverEffect; label: string; description: string }[] = [
  { value: 'none', label: 'بدون افکت حرکتی', description: 'حالت کاملاً ایستا و رسمی' },
  { value: 'subtle-lift', label: 'بالاآمدن نرم (Lift)', description: 'جابجایی ظریف کارت به بالا هنگام اشاره ماوس' },
  { value: 'shimmer', label: 'درخشش نوری (Shimmer)', description: 'عبور موج نوری مورب از روی کارت در هاور' },
  { value: 'glow', label: 'هاله رنگی (Glow)', description: 'سایه و درخشش هم‌رنگ با تم کارت در هاور' },
  { value: 'pulse-ring', label: 'حلقه نبض‌دار ملایم', description: 'حاشیه با تنفس نوری ملایم برای گزارش‌های مهم' },
]

export const TABLE_DENSITY_OPTIONS: { value: ReportTableDensity; label: string }[] = [
  { value: 'compact', label: 'فشرده (داده‌های زیاد)' },
  { value: 'normal', label: 'متعادل (پیش‌فرض)' },
  { value: 'comfortable', label: 'راحت و باز' },
]

export const ROW_HIGHLIGHT_OPTIONS: { value: ReportRowHighlightMode; label: string }[] = [
  { value: 'zebra', label: 'راه‌راه کلاسیک (Zebra)' },
  { value: 'clean', label: 'ساده با خط جداکننده' },
  { value: 'spotlight', label: 'برجسته‌سازی ردیف فعال (Spotlight)' },
]

export const DEFAULT_REPORT_VISUAL_POLICY: ReportVisualPolicy = {
  motionMode: 'full',
  respectReducedMotion: true,
  allowCreatorCustomization: false,
  allowPresetCustomization: false,
  allowedThemes: ['blue', 'emerald', 'purple', 'amber', 'rose', 'cyan', 'indigo', 'slate'],
  allowedEffects: ['none', 'subtle-lift', 'shimmer', 'glow', 'pulse-ring'],
  enableTableDataBars: true,
  enableSemanticBadges: true,
  enableSkeletonLoading: true,
  enableLiveBeacons: true,
  enableEntranceAnimation: true,
  systemDefault: {
    colorTheme: 'amber',
    cardStyle: 'classic',
    hoverEffect: 'subtle-lift',
    tableDensity: 'normal',
    showDataBars: true,
    semanticBadges: true,
    rowHighlightMode: 'zebra',
  },
  excelDefault: {
    colorTheme: 'emerald',
    cardStyle: 'classic',
    hoverEffect: 'subtle-lift',
    tableDensity: 'normal',
    showDataBars: true,
    semanticBadges: true,
    rowHighlightMode: 'zebra',
  },
  sqlServerDefault: {
    colorTheme: 'blue',
    cardStyle: 'classic',
    hoverEffect: 'subtle-lift',
    showLiveBeacon: true,
    tableDensity: 'normal',
    showDataBars: true,
    semanticBadges: true,
    rowHighlightMode: 'zebra',
  },
  presetDefault: {
    colorTheme: 'amber',
    cardStyle: 'classic',
    hoverEffect: 'subtle-lift',
    tableDensity: 'normal',
    showDataBars: true,
    semanticBadges: true,
    rowHighlightMode: 'zebra',
  },
  categoryBar: {
    shape: 'rounded',
    fillStyle: 'solid',
    layout: 'wrap',
    showCounts: true,
    allTabLabel: 'تمام حوزه‌ها',
    allTabTheme: 'amber',
    allTabIcon: null,
    archivedTabLabel: 'بایگانی / غیرفعال',
    archivedTabTheme: 'slate',
  },
}

export const DEFAULT_CATEGORY_BAR_CONFIG: ReportCategoryBarConfig = {
  shape: 'rounded',
  fillStyle: 'solid',
  layout: 'wrap',
  showCounts: true,
  allTabLabel: 'تمام حوزه‌ها',
  allTabTheme: 'amber',
  allTabIcon: null,
  archivedTabLabel: 'بایگانی / غیرفعال',
  archivedTabTheme: 'slate',
}

export function resolveCategoryPillPalette(themeKey?: string | null): ReportThemePalette {
  if (themeKey && PALETTE_MAP[themeKey.toLowerCase()]) {
    return PALETTE_MAP[themeKey.toLowerCase()]
  }
  return PALETTE_MAP['amber']
}

export function resolveCategoryPillClasses(options: {
  themeKey?: string | null
  shape?: ReportCategoryBarConfig['shape']
  fillStyle?: ReportCategoryBarConfig['fillStyle']
  isSelected: boolean
  isDropTarget?: boolean
  isInactive?: boolean
}): string {
  const palette = resolveCategoryPillPalette(options.themeKey)
  const shape = options.shape || 'rounded'
  const fillStyle = options.fillStyle || 'solid'

  const shapeClass =
    shape === 'pill'
      ? 'rounded-full'
      : shape === 'underline'
      ? 'rounded-t-xl rounded-b-none border-x-0 border-t-0 border-b-2'
      : shape === 'segmented'
      ? 'rounded-lg'
      : 'rounded-xl'

  if (options.isDropTarget) {
    return `${shapeClass} border ${palette.pillDropTarget}`
  }

  if (options.isInactive) {
    return `${shapeClass} border border-dashed border-slate-300 bg-slate-100/70 text-slate-400 hover:bg-slate-100`
  }

  if (options.isSelected) {
    if (shape === 'underline') {
      return `${shapeClass} ${palette.pillUnderlineActive}`
    }
    if (fillStyle === 'soft') {
      return `${shapeClass} border ${palette.pillSoftActive}`
    }
    if (fillStyle === 'outline') {
      return `${shapeClass} border ${palette.pillOutlineActive}`
    }
    return `${shapeClass} border ${palette.pillSolidActive}`
  }

  if (shape === 'underline') {
    return `${shapeClass} border-b-transparent bg-transparent text-slate-600 hover:text-slate-900 hover:bg-slate-100/60`
  }

  return `${shapeClass} border border-slate-200/80 bg-white text-slate-600 hover:bg-slate-50`
}

export interface ResolvedReportVisuals {
  palette: ReportThemePalette
  cardStyle: ReportCardStyle
  hoverEffect: ReportHoverEffect
  iconName: string | null
  showLiveBeacon: boolean
  entranceAnimation: boolean
  tableDensity: ReportTableDensity
  showDataBars: boolean
  semanticBadges: boolean
  skeletonLoading: boolean
  rowHighlightMode: ReportRowHighlightMode
  tableHeaderBg: string | null
  tableHeaderText: string | null
  cardContainerClass: string
  showTopBanner: boolean
}

export function getSourceDefaults(
  origin: ReportOriginKind,
  policy: ReportVisualPolicy
): ReportVisualPresetDefaults {
  switch (origin) {
    case 'SqlServer':
      return policy.sqlServerDefault || DEFAULT_REPORT_VISUAL_POLICY.sqlServerDefault
    case 'Excel':
      return policy.excelDefault || DEFAULT_REPORT_VISUAL_POLICY.excelDefault
    case 'Preset':
      return policy.presetDefault || DEFAULT_REPORT_VISUAL_POLICY.presetDefault
    default:
      return policy.systemDefault || DEFAULT_REPORT_VISUAL_POLICY.systemDefault
  }
}

export function resolveEffectiveReportVisuals(options: {
  origin: ReportOriginKind
  visualSettings?: ReportVisualSettings | null
  policy?: ReportVisualPolicy | null
  prefersReducedMotion?: boolean
  isInactive?: boolean
}): ResolvedReportVisuals {
  const policy = options.policy || DEFAULT_REPORT_VISUAL_POLICY
  const defaults = getSourceDefaults(options.origin, policy)
  const override = options.visualSettings || null

  const requestedTheme =
    override?.colorTheme && override.colorTheme !== 'auto'
      ? override.colorTheme
      : defaults.colorTheme
  const palette = PALETTE_MAP[requestedTheme] || PALETTE_MAP['amber']

  const cardStyle: ReportCardStyle = override?.cardStyle || defaults.cardStyle || 'classic'
  let hoverEffect: ReportHoverEffect = override?.hoverEffect || defaults.hoverEffect || 'subtle-lift'

  const effectiveMotionMode =
    policy.respectReducedMotion && options.prefersReducedMotion ? 'minimal' : policy.motionMode

  if (options.isInactive || effectiveMotionMode === 'minimal') {
    hoverEffect = 'none'
  } else if (effectiveMotionMode === 'subtle') {
    if (hoverEffect === 'shimmer' || hoverEffect === 'pulse-ring') {
      hoverEffect = 'subtle-lift'
    }
  }

  const showLiveBeacon =
    !options.isInactive &&
    effectiveMotionMode === 'full' &&
    policy.enableLiveBeacons &&
    (override?.showLiveBeacon ?? defaults.showLiveBeacon ?? options.origin === 'SqlServer')

  const entranceAnimation =
    !options.isInactive && effectiveMotionMode !== 'minimal' && policy.enableEntranceAnimation

  const surfaceClass = (() => {
    if (options.isInactive) {
      return 'border-slate-300 bg-slate-50/70 opacity-80'
    }
    switch (cardStyle) {
      case 'glass':
        return `${palette.cardTint} bg-white/75 backdrop-blur-md shadow-sm`
      case 'elevated':
        return `${palette.cardTint} shadow-md`
      case 'left-accent':
        return `${palette.cardTint} ${palette.leftAccentBorder}`
      case 'top-banner':
        return palette.cardTint
      default:
        return palette.cardTint
    }
  })()

  const hoverClass = (() => {
    switch (hoverEffect) {
      case 'subtle-lift':
        return 'hover:-translate-y-0.5 hover:shadow-md'
      case 'shimmer':
        return 'report-shimmer-card hover:-translate-y-0.5 hover:shadow-md'
      case 'glow':
        return `hover:-translate-y-0.5 ${palette.glowHover}`
      case 'pulse-ring':
        return `animate-report-pulse-ring ${palette.pulseRing} hover:shadow-md`
      default:
        return 'hover:shadow-sm'
    }
  })()

  return {
    palette,
    cardStyle,
    hoverEffect,
    iconName: override?.iconName || defaults.iconName || null,
    showLiveBeacon,
    entranceAnimation,
    tableDensity: override?.tableDensity || defaults.tableDensity || 'normal',
    showDataBars: policy.enableTableDataBars && (override?.showDataBars ?? defaults.showDataBars ?? true),
    semanticBadges: policy.enableSemanticBadges && (override?.semanticBadges ?? defaults.semanticBadges ?? true),
    skeletonLoading: policy.enableSkeletonLoading && effectiveMotionMode !== 'minimal',
    rowHighlightMode: override?.rowHighlightMode || defaults.rowHighlightMode || 'zebra',
    tableHeaderBg: override?.tableHeaderBg || null,
    tableHeaderText: override?.tableHeaderText || null,
    cardContainerClass: `${surfaceClass} ${hoverClass}`,
    showTopBanner: !options.isInactive && cardStyle === 'top-banner',
  }
}

export const TABLE_HEADER_COLOR_PRESETS: Array<{ label: string; bg: string }> = [
  { label: 'سرمه‌ای تیره (پیش‌فرض)', bg: '#0f172a' },
  { label: 'آبی درباری', bg: '#1e3a5f' },
  { label: 'سبزآبی (تیل)', bg: '#0f766e' },
  { label: 'خاکستری سربی', bg: '#334155' },
  { label: 'بنفش تیره', bg: '#4c1d95' },
  { label: 'زمردی تیره', bg: '#065f46' },
  { label: 'کهربایی تیره', bg: '#78350f' },
  { label: 'خاکستری روشن', bg: '#f1f5f9' },
]

function parseHexRgb(hex: string): [number, number, number] | null {
  const clean = hex.trim().replace(/^#/, '')
  if (!/^[0-9a-fA-F]{6}$/.test(clean)) return null
  return [
    parseInt(clean.slice(0, 2), 16),
    parseInt(clean.slice(2, 4), 16),
    parseInt(clean.slice(4, 6), 16),
  ]
}

export function resolveTableHeaderColors(
  bgHex?: string | null,
  textHex?: string | null
): { bg: string; text: string; isLight: boolean; border: string; mutedIcon: string } {
  const bg = bgHex && parseHexRgb(bgHex) ? bgHex.trim() : '#0f172a'
  const rgb = parseHexRgb(bg) ?? [15, 23, 42]
  const luminance = (0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]) / 255
  const isLight = luminance > 0.62
  const text = textHex && parseHexRgb(textHex) ? textHex.trim() : isLight ? '#0f172a' : '#ffffff'
  const border = isLight ? 'rgba(15, 23, 42, 0.12)' : 'rgba(255, 255, 255, 0.12)'
  const mutedIcon = isLight ? 'rgba(15, 23, 42, 0.55)' : 'rgba(255, 255, 255, 0.55)'
  return { bg, text, isLight, border, mutedIcon }
}

export function getSemanticBadgeClass(rawValue: string): string {
  const val = String(rawValue || '').trim().toLowerCase()
  if (!val) return 'bg-slate-100 text-slate-700 border-slate-200'

  if (
    val.includes('تایید') ||
    val.includes('مختومه') ||
    val.includes('قطعی') ||
    val.includes('تکمیل') ||
    val.includes('وصول') ||
    val.includes('پرداخت') ||
    val.includes('فعال') ||
    val.includes('سالم') ||
    val.includes('مثبت') ||
    val.includes('موفق')
  ) {
    return 'bg-emerald-50 text-emerald-700 border-emerald-200'
  }

  if (
    val.includes('رد') ||
    val.includes('ابطال') ||
    val.includes('معوق') ||
    val.includes('بدهکار') ||
    val.includes('تخلف') ||
    val.includes('خطا') ||
    val.includes('بحرانی') ||
    val.includes('منقضی') ||
    val.includes('غیرفعال') ||
    val.includes('عدم')
  ) {
    return 'bg-rose-50 text-rose-700 border-rose-200'
  }

  if (
    val.includes('جاری') ||
    val.includes('بررسی') ||
    val.includes('انتظار') ||
    val.includes('در حال') ||
    val.includes('ابلاغ') ||
    val.includes('تجدید') ||
    val.includes('معلق')
  ) {
    return 'bg-sky-50 text-sky-700 border-sky-200'
  }

  if (val.includes('بالا') || val.includes('فوری') || val.includes('هشدار') || val.includes('اخیر')) {
    return 'bg-amber-50 text-amber-800 border-amber-200'
  }

  return 'bg-amber-50 text-amber-800 border-amber-200'
}
