---
name: tax-persian-rtl-print
description: >-
  Standards and utilities for Persian/Farsi RTL UI, Shamsi (Jalali) dates, number/currency formatting, and exact physical A4 print layouts. Use whenever editing date pickers, Iranian tax forms, currency displays, or printable reports/tables.
---

# Persian RTL, Jalali Dates & A4 Print Layouts

## 1. Jalali Dates (`frontend/lib/jalali.ts`)
- **Single source of truth**: NEVER install external date packages (`moment-jalaali`, `dayjs`, `jalaali-js`).
- **Functions**: `gregorianToJalali(y,m,d)`, `isoStringToJalali(iso)`, `formatIsoToJalali(iso, showTime)`, `jalaliToGregorian(y,m,d)`, `jalaliToIsoString(y,m,d)`, `isValidJalaliDate`, `compareJalaliDates`, `isJalaliLeapYear`.
- **Component**: Use `<ShamsiDatePicker />` for all interactive date inputs.

## 2. Digits, Tracking Numbers & Currency
- **Backend inputs**: Always normalize with `toEnglishDigits()` before API submission.
- **UI display**: Use `toPersianDigits()` and `formatRial(amount)` (`toLocaleString('en-US') + ' ریال'`, `'۰ ریال'` when null).
- **Tracking numbers**: `formatCaseTrackingNumber(trackingNumber, true)` strips internal prefixes (`REF-`, `TRC-`).

## 3. Physical A4 Print (`@media print`)
- Hide chrome with `.no-print` / `print:hidden`; show letterheads/seals/signatures with `.print-only` / `print:block`.
- `.print-table`: `thead { display: table-header-group; }`, `tfoot { display: table-footer-group; }`, `tr { break-inside: avoid; page-break-inside: avoid; }`.
- Preserve borders/fills: `-webkit-print-color-adjust: exact !important; print-color-adjust: exact !important;`.
- `@page`: `size: A4 portrait; margin: 12mm 15mm 15mm 15mm;` (forms) or `size: A4 landscape; margin: 10mm;` (wide grids).
- Checklist: `dir="rtl"` + Vazirmatn font, `jalali.ts` only, `toEnglishDigits()` on inputs, `.no-print` hides nav/buttons, `break-inside: avoid` on rows, signature blocks anchored together.
