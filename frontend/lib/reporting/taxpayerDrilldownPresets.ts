import type { TaxpayerDrilldownConfig } from '@/types/reporting'

export interface DrilldownColumnCandidate {
  fieldName: string
  persianLabel: string
  originalHeader?: string
  dataType: string
  isVisible?: boolean
  displayOrder?: number
}

export const DEFAULT_GROUP_A_LABEL = 'قطعی صادر / ابلاغ شده'
export const DEFAULT_GROUP_B_LABEL = 'سایر وضعیت‌ها (دادرسی)'
export const DEFAULT_GROUP_A_KEYWORDS = ['قطعی صادر شده', 'قطعی ابلاغ شده']

export const SANIM_SUMMARY_HEADERS = [
  'نام اداره سنیم',
  'تین سنیم مودی',
  'نام مودی',
  'سال عملکرد',
  'منبع',
  'دوره',
  'وضعیت فعلی',
  'مانده از اصل',
  'کل مانده با ترتیب پرداخت',
]

export const SANIM_QATI_HEADERS = [
  'نام اداره سنیم',
  'وضعیت فعلی',
  'تین سنیم مودی',
  'نام مودی',
  'سال عملکرد',
  'منبع',
  'دوره',
  'مالیات ابرازی',
  'مالیات تشخیصی',
  'مالیات قطعی',
  'نام حسابرس',
  'شماره برگ تشخیص',
  'تاریخ صدور برگ تشخیص',
  'تاریخ صدور قطعی',
  'مانده از اصل',
  'کل مانده با ترتیب پرداخت',
  'شماره تلفن همراه',
]

export const SANIM_OTHER_HEADERS = [
  'وضعیت فعلی',
  'وضعیت بعدی',
  'تین سنیم مودی',
  'نام مودی',
  'سال عملکرد',
  'منبع',
  'دوره',
  'نام حسابرس',
  'شماره برگ تشخیص',
  'تاریخ صدور برگ تشخیص',
  'تاریخ ابلاغ برگ تشخیص',
  'اعتراض بدوی-نتیجه رای',
  'اعتراض بدوی-تاریخ ابلاغ رای بدوی',
  'اعتراض بدوی-نام نماینده سازمان در هیئت بدوی',
  'اعتراض تجدیدنظر-تاریخ دریافت مورد اعتراض و شکایت',
  'اعتراض تجدیدنظر-نتیجه رای',
  'اعتراض تجدیدنظر-تاریخ ابلاغ رای تجدید نظر',
  'اعتراض تجدیدنظر-نام نماینده سازمان',
  'سامانه دادرسی-تاریخ برگزاری جلسه',
  'سامانه دادرسی-تاریخ ثبت تعیین نوبت',
  'سامانه دادرسی-نتیجه جلسه',
  'سامانه دادرسی-وضعیت جلسه',
  'سامانه دادرسی-نام سرپرست مجری قرار',
  'سامانه دادرسی-تاریخ ثبت نتیجه جلسه',
  'سامانه دادرسی-تاریخ ثبت گزارش قرار',
  'سامانه دادرسی-تاریخ تخصیص قرار',
  'سامانه دادرسی-تاریخ تایید گزارش قرار',
  'سامانه دادرسی-مهلت ارسال گزارش',
  'سامانه دادرسی-عنوان نوع نتیجه جلسه',
]

export function normalizePersianHeader(str: string | null | undefined): string {
  if (!str) return ''
  return String(str)
    .replace(/\u200c/g, ' ')
    .replace(/\u200f/g, ' ')
    .replace(/ي/g, 'ی')
    .replace(/ك/g, 'ک')
    .replace(/ة/g, 'ه')
    .replace(/\s+/g, ' ')
    .trim()
}

function findColumnBySynonyms(
  columns: DrilldownColumnCandidate[],
  synonyms: string[],
  exclude: string[] = []
): string | null {
  const indexed = columns.map((c) => ({
    fieldName: c.fieldName,
    orig: normalizePersianHeader(c.originalHeader),
    label: normalizePersianHeader(c.persianLabel),
    field: normalizePersianHeader(c.fieldName),
  }))

  for (const syn of synonyms) {
    const norm = normalizePersianHeader(syn)
    const exact = indexed.find(
      (c) => c.orig === norm || c.label === norm || c.field === norm
    )
    if (exact) return exact.fieldName
  }

  for (const syn of synonyms) {
    const norm = normalizePersianHeader(syn)
    const partial = indexed.find((c) => {
      const hay = `${c.orig} ${c.label}`
      if (!hay.includes(norm)) return false
      if (exclude.some((ex) => hay.includes(normalizePersianHeader(ex)))) return false
      return true
    })
    if (partial) return partial.fieldName
  }

  return null
}

function matchPresetHeaders(
  columns: DrilldownColumnCandidate[],
  headers: string[]
): string[] {
  const indexed = columns.map((c) => ({
    fieldName: c.fieldName,
    orig: normalizePersianHeader(c.originalHeader),
    label: normalizePersianHeader(c.persianLabel),
    field: normalizePersianHeader(c.fieldName),
  }))

  const matched: string[] = []
  for (const header of headers) {
    const norm = normalizePersianHeader(header)
    const hit = indexed.find(
      (c) => c.orig === norm || c.label === norm || c.field === norm
    )
    if (hit && !matched.includes(hit.fieldName)) {
      matched.push(hit.fieldName)
    }
  }
  return matched
}

export function detectTaxpayerDrilldownConfig(
  columns: DrilldownColumnCandidate[]
): TaxpayerDrilldownConfig {
  const tinField = findColumnBySynonyms(
    columns,
    ['تین سنیم مودی', 'تین مودی', 'شناسه ملی مودی', 'شناسه ملی', 'کد اقتصادی', 'tin'],
    ['حسابرس', 'مجری', 'مدیر']
  )
  const taxpayerNameField = findColumnBySynonyms(
    columns,
    ['نام مودی', 'نام و نام خانوادگی مودی', 'نام شرکت', 'مودی'],
    ['تین', 'شناسه', 'کد', 'نوع', 'شخصیت']
  )
  const officeField = findColumnBySynonyms(
    columns,
    ['نام اداره سنیم', 'نام اداره امور سنیم', 'نام اداره', 'اداره امور مالیاتی', 'اداره مالیاتی', 'اداره'],
    ['کد', 'کل']
  )
  const taxSourceField = findColumnBySynonyms(
    columns,
    ['منبع', 'منبع مالیاتی', 'منبع اظهارنامه'],
    ['قطعیت']
  )
  const fiscalYearField =
    findColumnBySynonyms(columns, ['سال عملکرد', 'سال مالی', 'سال'], ['تاریخ', 'ارسال']) ??
    columns.find((c) => c.dataType === 'year')?.fieldName ??
    null
  const periodField = findColumnBySynonyms(columns, ['دوره', 'دوره عملکرد', 'دوره مالیاتی'])
  const statusField = findColumnBySynonyms(
    columns,
    ['وضعیت فعلی', 'وضعیت پرونده', 'وضعیت'],
    ['بعدی', 'جلسه']
  )
  const principalBalanceField = findColumnBySynonyms(columns, [
    'مانده از اصل',
    'مانده اصل مالیات',
    'مانده اصل',
  ])
  const totalBalanceField = findColumnBySynonyms(columns, [
    'کل مانده با ترتیب پرداخت',
    'کل مانده',
    'جمع مانده',
    'مانده کل',
  ])

  let summaryColumns = matchPresetHeaders(columns, SANIM_SUMMARY_HEADERS)
  if (summaryColumns.length < 3) {
    const roleDefaults = [
      officeField,
      tinField,
      taxpayerNameField,
      fiscalYearField,
      taxSourceField,
      periodField,
      statusField,
      principalBalanceField,
      totalBalanceField,
    ].filter((x): x is string => Boolean(x))
    for (const f of roleDefaults) {
      if (!summaryColumns.includes(f)) summaryColumns.push(f)
    }
    for (const c of columns.filter((col) => col.isVisible !== false)) {
      if (summaryColumns.length >= 10) break
      if (!summaryColumns.includes(c.fieldName)) summaryColumns.push(c.fieldName)
    }
  }

  let groupAColumns = matchPresetHeaders(columns, SANIM_QATI_HEADERS)
  if (groupAColumns.length === 0) {
    groupAColumns = columns.filter((col) => col.isVisible !== false).map((col) => col.fieldName)
  }

  let groupBColumns = matchPresetHeaders(columns, SANIM_OTHER_HEADERS)
  if (groupBColumns.length === 0) {
    groupBColumns = columns.filter((col) => col.isVisible !== false).map((col) => col.fieldName)
  }

  return {
    tinField,
    taxpayerNameField,
    officeField,
    taxSourceField,
    fiscalYearField,
    periodField,
    statusField,
    principalBalanceField,
    totalBalanceField,
    groupALabel: DEFAULT_GROUP_A_LABEL,
    groupBLabel: DEFAULT_GROUP_B_LABEL,
    groupAStatusKeywords: [...DEFAULT_GROUP_A_KEYWORDS],
    summaryColumns,
    groupAColumns,
    groupBColumns,
  }
}

export function countMatchedRoleFields(cfg: TaxpayerDrilldownConfig | null | undefined): number {
  if (!cfg) return 0
  return [
    cfg.tinField,
    cfg.taxpayerNameField,
    cfg.officeField,
    cfg.taxSourceField,
    cfg.fiscalYearField,
    cfg.periodField,
    cfg.statusField,
    cfg.principalBalanceField,
    cfg.totalBalanceField,
  ].filter(Boolean).length
}
