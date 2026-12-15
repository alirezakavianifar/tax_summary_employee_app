import { getTodayJalali as jalaliTodayTuple, toEnglishDigits, toPersianDigits } from '@/lib/jalali'
import type {
  TaxDebtGroupByOption,
  TaxDebtGroupSummary,
  TaxDebtPenaltyGroup,
  TaxDebtPenaltyMonth,
  TaxDebtSortByOption,
  TaxDebtYearSummary,
  TaxStatementEntry,
} from '@/types/taxDebt'

const PERSIAN_MONTH_DAYS = [31, 31, 31, 31, 31, 31, 30, 30, 30, 30, 30, 29]

export interface JalaliTuple {
  y: number
  m: number
  d: number
}

export function normText(s: string | null | undefined): string {
  return String(s ?? '')
    .replace(/[\u200c\u200e\u200f\u202a-\u202e]/g, '')
    .replace(/\s+/g, ' ')
    .trim()
    .replace(/ي/g, 'ی')
    .replace(/ك/g, 'ک')
}

export function ceilNum(n: number | string | null | undefined): number {
  return Math.ceil(Number(n) || 0)
}

export function fmtFaNum(n: number | string | null | undefined): string {
  return toPersianDigits(ceilNum(n).toLocaleString('en-US', { maximumFractionDigits: 0 }))
}

export function fmtFaDate(d: string | null | undefined): string {
  if (!d || d === '-' || d === '—' || d.trim() === '') return '—'
  return toPersianDigits(String(d).trim().replace(/-/g, '/'))
}

const DEBT_TYPE_RENAME: Record<string, string> = {
  'جریمه / خوش حسابی': 'جریمه دیر کرد پرداخت',
  'جریمه/خوش حسابی': 'جریمه دیر کرد پرداخت',
  'جریمه / خوش‌حسابی': 'جریمه دیر کرد پرداخت',
  'جریمه دیرکرد پرداخت': 'جریمه دیر کرد پرداخت',
  'جریمه دیرکرد عوارض': 'جریمه دیر کرد پرداخت',
  'جریمه دیر کرد عوارض': 'جریمه دیر کرد پرداخت',
  'هزینه رسیدگی موضوع تبصره 6 ماده 247': 'هزینه رسیدگی موضوع تبصره 6 ماده 247',
  'هزینه رسیدگی موضوع تبصره ۶ ماده ۲۴۷': 'هزینه رسیدگی موضوع تبصره 6 ماده 247',
  'هزینه رسیدگی موضوع تبصره 6 ماده 247 در ارتباط با عوارض': 'هزینه رسیدگی موضوع تبصره 6 ماده 247',
  'هزینه رسیدگی موضوع تبصره ۶ ماده ۲۴۷ در ارتباط با عوارض': 'هزینه رسیدگی موضوع تبصره 6 ماده 247',
  'جریمه دیرکرد تسلیم': 'جریمه دیرکرد تسلیم اظهارنامه',
  'جریمه دیرکرد تسلیم اظهارنامه': 'جریمه دیرکرد تسلیم اظهارنامه',
  'جریمه دیرکرد تسلیم اظهارنامه -عوارض': 'جریمه دیرکرد تسلیم اظهارنامه',
  'جریمه دیرکرد تسلیم اظهارنامه - عوارض': 'جریمه دیرکرد تسلیم اظهارنامه',
  'جریمه دیرکرد تسلیم اظهارنامه-عوارض': 'جریمه دیرکرد تسلیم اظهارنامه',
  'جریمه دیرکرد تسلیم اظهارنامه- عوارض': 'جریمه دیرکرد تسلیم اظهارنامه',
}

export function displayDebtType(t: string | null | undefined): string {
  const n = normText(t)
  if (DEBT_TYPE_RENAME[n]) return DEBT_TYPE_RENAME[n]
  const nDigits = toEnglishDigits(n)
  if (DEBT_TYPE_RENAME[nDigits]) return DEBT_TYPE_RENAME[nDigits]
  if (/^هزینه رسیدگی موضوع تبصره\s*[6۶]\s*ماده\s*[2۲][4۴][7۷]/.test(nDigits)) {
    return 'هزینه رسیدگی موضوع تبصره 6 ماده 247'
  }
  if (/^جریمه دیر\s*کرد (پرداخت|عوارض)$/.test(nDigits)) {
    return 'جریمه دیر کرد پرداخت'
  }
  if (/^جریمه دیر\s*کرد تسلیم(\s*اظهارنامه)?(\s*-\s*عوارض)?$/.test(nDigits)) {
    return 'جریمه دیرکرد تسلیم اظهارنامه'
  }
  return n || '-'
}

export function hasSettlement(v: string | null | undefined): boolean {
  const s = normText(v)
  if (!s) return false
  return !['-', '—', 'ندارد', 'خیر', '0', 'false', 'نه'].includes(s)
}

export function classifyCredit(r: TaxStatementEntry): 'offset' | 'payment' {
  const t = normText(r.txnType) + ' ' + normText(r.desc)
  if (/تخصیص\s*مجدد/.test(t)) return 'offset'
  if (/تعدیلات/.test(t)) return 'offset'
  const isCheck = /چک|چکی/.test(t)
  const isBank = /بارگذاری|انتقال\s*بانکی|واریز|پرداخت\s*نقدی|پرداخت\s*الکترونیکی|پرداخت\s*خارجی/.test(t)
  if (isCheck) return hasSettlement(r.settleMark) || (r.settleDate && r.settleDate !== '-') ? 'payment' : 'offset'
  if (isBank) return 'payment'
  return 'offset'
}

export function bestDate(r: TaxStatementEntry): string {
  if (r.settleDate && r.settleDate !== '-') return normText(r.settleDate)
  if (r.applyDate && r.applyDate !== '-') return normText(r.applyDate)
  if (r.valueDate && r.valueDate !== '-') return normText(r.valueDate)
  return ''
}

export function penaltyBaseDate(r: TaxStatementEntry): string {
  if (r.valueDate && r.valueDate !== '-') return r.valueDate
  if (r.applyDate && r.applyDate !== '-') return r.applyDate
  return '-'
}

export function parseJalali(str: string | null | undefined): JalaliTuple | null {
  if (!str || str === '-' || str === '—') return null
  const s = toEnglishDigits(String(str)).replace(/\//g, '-').replace(/[^\d-]/g, '')
  const parts = s.split('-').filter(Boolean).map(Number)
  if (parts.length < 3 || parts.some(isNaN)) return null
  if (parts[0] < 1200 || parts[0] > 1600) return null
  if (parts[1] < 1 || parts[1] > 12) return null
  if (parts[2] < 1 || parts[2] > 31) return null
  return { y: parts[0], m: parts[1], d: parts[2] }
}

export function formatJalaliTuple(jd: JalaliTuple): string {
  return `${jd.y}/${String(jd.m).padStart(2, '0')}/${String(jd.d).padStart(2, '0')}`
}

export function addJalaliDays(jd: JalaliTuple, days: number): JalaliTuple {
  let { y, m, d } = jd
  let remaining = days
  while (remaining > 0) {
    const monthLen = PERSIAN_MONTH_DAYS[m - 1]
    if (d + remaining <= monthLen) {
      d += remaining
      remaining = 0
    } else {
      remaining -= monthLen - d + 1
      d = 1
      m++
      if (m > 12) {
        m = 1
        y++
      }
    }
  }
  return { y, m, d }
}

export function diffDaysJalali(a: JalaliTuple, b: JalaliTuple): number {
  let days = 0
  let cur = { ...a }
  while (cur.y < b.y || (cur.y === b.y && cur.m < b.m) || (cur.y === b.y && cur.m === b.m && cur.d < b.d)) {
    const step = 30
    const next = addJalaliDays(cur, step)
    if (next.y > b.y || (next.y === b.y && next.m > b.m) || (next.y === b.y && next.m === b.m && next.d > b.d)) {
      cur = addJalaliDays(cur, 1)
      days++
    } else {
      cur = next
      days += step
    }
    if (days > 100000) break
  }
  return Math.max(0, days)
}

export function getTodayJalaliTuple(): JalaliTuple {
  const { jy, jm, jd } = jalaliTodayTuple()
  return { y: jy, m: jm, d: jd }
}

export function debtPriority(label: string): number {
  const n = toEnglishDigits(normText(label))
  const firstPart = normText(n.split('/')[0])
  if (firstPart === 'مالیات' || (/^مالیات(\s|$)/.test(firstPart) && !/جریمه|هزینه|عوارض/.test(firstPart))) return 1
  if ((firstPart === 'عوارض' || /عوارض/.test(firstPart)) && !/جریمه|هزینه/.test(firstPart)) return 2
  if (/هزینه رسیدگی موضوع تبصره\s*6\s*ماده\s*247/.test(n)) return 3
  return 4
}

export function buildGroups(
  entries: TaxStatementEntry[],
  groupBy: TaxDebtGroupByOption,
  yearFilter: string,
  search: string,
  sortBy: TaxDebtSortByOption
): TaxDebtGroupSummary[] {
  const active = yearFilter ? entries.filter((r) => r.year === yearFilter) : entries
  const fields = groupBy.split('+') as Array<keyof TaxStatementEntry>
  const map = new Map<string, TaxDebtGroupSummary>()

  for (const r of active) {
    const keyParts = fields.map((f) => {
      const v = normText(String(r[f] ?? ''))
      return f === 'debtType' ? displayDebtType(v) : v
    })
    const key = keyParts.join(' ⟂ ')
    let g = map.get(key)
    if (!g) {
      g = {
        key,
        displayName: fields
          .map((f) => {
            const v = String(r[f] ?? '-')
            return f === 'debtType' ? displayDebtType(v) : v
          })
          .join(' / '),
        count: 0,
        debit: 0,
        credit: 0,
        creditOffset: 0,
        creditPayment: 0,
        net: 0,
        lastPaymentDate: '',
        items: [],
      }
      map.set(key, g)
    }

    g.count++
    if (r.debit > 0) g.debit += r.debit
    if (r.credit > 0) {
      g.credit += r.credit
      const cat = classifyCredit(r)
      if (cat === 'offset') {
        g.creditOffset += r.credit
      } else {
        g.creditPayment += r.credit
        const d = bestDate(r)
        if (d && d > g.lastPaymentDate) g.lastPaymentDate = d
      }
    }
    g.items.push(r)
  }

  let list = Array.from(map.values()).map((g) => ({ ...g, net: g.debit - g.credit }))

  const q = normText(search)
  if (q) {
    list = list.filter((g) => normText(g.displayName).includes(q))
  }

  list.sort((a, b) => {
    if (sortBy === 'customOrder') {
      const pa = debtPriority(a.displayName)
      const pb = debtPriority(b.displayName)
      if (pa !== pb) return pa - pb
      if (b.net !== a.net) return b.net - a.net
      return a.displayName.localeCompare(b.displayName, 'fa')
    }
    if (sortBy === 'netAsc') return a.net - b.net
    if (sortBy === 'debitDesc') return b.debit - a.debit
    if (sortBy === 'creditDesc') return b.credit - a.credit
    if (sortBy === 'name') return a.displayName.localeCompare(b.displayName, 'fa')
    return b.net - a.net
  })

  return list
}

export function buildYearSummaries(entries: TaxStatementEntry[]): TaxDebtYearSummary[] {
  const yearMap = new Map<string, TaxDebtYearSummary>()
  for (const r of entries) {
    const y = r.year || '-'
    let item = yearMap.get(y)
    if (!item) {
      item = { year: y, count: 0, debit: 0, offset: 0, payment: 0, net: 0 }
      yearMap.set(y, item)
    }
    item.count++
    if (r.debit > 0) item.debit += r.debit
    if (r.credit > 0) {
      if (classifyCredit(r) === 'offset') item.offset += r.credit
      else item.payment += r.credit
    }
  }

  const list = Array.from(yearMap.values()).map((y) => ({
    ...y,
    net: y.debit - (y.offset + y.payment),
  }))

  list.sort((a, b) => String(a.year).localeCompare(String(b.year), 'fa', { numeric: true }))
  return list
}

export function computePenalties(entries: TaxStatementEntry[]): TaxDebtPenaltyGroup[] {
  const buckets = new Map<
    string,
    { year: string; period: string; debtType: string; debits: TaxStatementEntry[]; credits: TaxStatementEntry[] }
  >()

  for (const r of entries) {
    const dt = displayDebtType(r.debtType)
    const key = [r.year, r.period, dt].join(' ⟂ ')
    let b = buckets.get(key)
    if (!b) {
      b = { year: r.year, period: r.period, debtType: dt, debits: [], credits: [] }
      buckets.set(key, b)
    }
    const isExistingPenalty = /جریمه/.test(normText(r.txnType))
    if (r.debit > 0 && !isExistingPenalty) b.debits.push(r)
    if (r.credit > 0) b.credits.push(r)
  }

  const today = getTodayJalaliTuple()
  const result: TaxDebtPenaltyGroup[] = []

  for (const b of Array.from(buckets.values())) {
    if (!b.debits.length) continue
    const debitDates = b.debits
      .map((r) => parseJalali(penaltyBaseDate(r)))
      .filter((d): d is JalaliTuple => d !== null)
    if (!debitDates.length) continue
    debitDates.sort((a, c) => a.y - c.y || a.m - c.m || a.d - c.d)
    const startDate = debitDates[0]

    const creditDates = b.credits
      .map((r) => parseJalali(penaltyBaseDate(r)))
      .filter((d): d is JalaliTuple => d !== null)
    creditDates.sort((a, c) => a.y - c.y || a.m - c.m || a.d - c.d)
    const endDate = creditDates.length ? creditDates[0] : today

    const delayDays = diffDaysJalali(startDate, endDate)
    if (delayDays <= 0) continue

    const baseAmount = b.debits.reduce((s, r) => s + r.debit, 0)
    const first = b.debits[0]
    const isVat = /ارزش\s*افزوده/.test(normText(first.debtType) + ' ' + normText(first.txnType))
    const rate = isVat ? 0.02 : 0.025
    const rateLabel = isVat ? '۲٪ (ماده ۲۳/۳۷ ارزش افزوده)' : '۲/۵٪ (ماده ۱۹۰ ق.م.م)'
    const dailyRate = rate / 30

    const monthlyRows: TaxDebtPenaltyMonth[] = []
    let cur = { ...startDate }
    let remaining = delayDays
    let idx = 0
    while (remaining > 0) {
      const step = Math.min(30, remaining)
      const next = addJalaliDays(cur, step)
      monthlyRows.push({
        index: idx + 1,
        from: formatJalaliTuple(cur),
        to: formatJalaliTuple(next),
        days: step,
        penalty: Math.ceil(baseAmount * dailyRate * step),
      })
      cur = next
      remaining -= step
      idx++
    }

    result.push({
      year: b.year,
      period: b.period,
      debtType: b.debtType,
      baseAmount,
      startDate: formatJalaliTuple(startDate),
      endDate: formatJalaliTuple(endDate),
      endDateIsToday: !creditDates.length,
      delayDays,
      delayMonths: Math.floor(delayDays / 30),
      remainingDays: delayDays % 30,
      rate,
      rateLabel,
      penalty: Math.ceil(baseAmount * dailyRate * delayDays),
      monthlyRows,
    })
  }

  result.sort(
    (a, b) =>
      debtPriority(a.debtType) - debtPriority(b.debtType) ||
      Number(toEnglishDigits(b.year) || 0) - Number(toEnglishDigits(a.year) || 0) ||
      b.penalty - a.penalty
  )
  return result
}
