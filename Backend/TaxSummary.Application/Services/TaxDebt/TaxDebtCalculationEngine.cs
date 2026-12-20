using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.TaxDebt;

namespace TaxSummary.Application.Services.TaxDebt;

/// <summary>
/// Deterministic calculation engine for Tax Statement normalization, credit classification,
/// grouping, sorting, and day-by-day/month-by-month late payment penalty calculations.
/// Matches the business logic in sample_data/new_module/main7.html.
/// </summary>
public class TaxDebtCalculationEngine
{
    private static readonly int[] PersianMonthDays = { 31, 31, 31, 31, 31, 31, 30, 30, 30, 30, 30, 29 };
    private static readonly PersianCalendar PersianCal = new();

    private static readonly Dictionary<string, string> DebtTypeRenames = new(StringComparer.Ordinal)
    {
        ["جریمه / خوش حسابی"] = "جریمه دیر کرد پرداخت",
        ["جریمه/خوش حسابی"] = "جریمه دیر کرد پرداخت",
        ["جریمه / خوش‌حسابی"] = "جریمه دیر کرد پرداخت",
        ["جریمه دیرکرد پرداخت"] = "جریمه دیر کرد پرداخت",
        ["جریمه دیرکرد عوارض"] = "جریمه دیر کرد پرداخت",
        ["جریمه دیر کرد عوارض"] = "جریمه دیر کرد پرداخت",
        ["هزینه رسیدگی موضوع تبصره 6 ماده 247"] = "هزینه رسیدگی موضوع تبصره 6 ماده 247",
        ["هزینه رسیدگی موضوع تبصره ۶ ماده ۲۴۷"] = "هزینه رسیدگی موضوع تبصره 6 ماده 247",
        ["هزینه رسیدگی موضوع تبصره 6 ماده 247 در ارتباط با عوارض"] = "هزینه رسیدگی موضوع تبصره 6 ماده 247",
        ["هزینه رسیدگی موضوع تبصره ۶ ماده ۲۴۷ در ارتباط با عوارض"] = "هزینه رسیدگی موضوع تبصره 6 ماده 247",
        ["جریمه دیرکرد تسلیم"] = "جریمه دیرکرد تسلیم اظهارنامه",
        ["جریمه دیرکرد تسلیم اظهارنامه"] = "جریمه دیرکرد تسلیم اظهارنامه",
        ["جریمه دیرکرد تسلیم اظهارنامه -عوارض"] = "جریمه دیرکرد تسلیم اظهارنامه",
        ["جریمه دیرکرد تسلیم اظهارنامه - عوارض"] = "جریمه دیرکرد تسلیم اظهارنامه",
        ["جریمه دیرکرد تسلیم اظهارنامه-عوارض"] = "جریمه دیرکرد تسلیم اظهارنامه",
        ["جریمه دیرکرد تسلیم اظهارنامه- عوارض"] = "جریمه دیرکرد تسلیم اظهارنامه"
    };

    public readonly record struct JalaliDate(int Y, int M, int D) : IComparable<JalaliDate>
    {
        public int CompareTo(JalaliDate other)
        {
            if (Y != other.Y) return Y.CompareTo(other.Y);
            if (M != other.M) return M.CompareTo(other.M);
            return D.CompareTo(other.D);
        }

        public string Format() => $"{Y}/{M:00}/{D:00}";
    }

    public static string Norm(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var cleaned = Regex.Replace(s, @"[\u200c\u200e\u200f\u202a-\u202e]", string.Empty);
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return cleaned.Replace('ي', 'ی').Replace('ك', 'ک');
    }

    public static string ToEnglishDigits(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    public static decimal ParseNum(object? raw)
    {
        if (raw == null || raw == DBNull.Value) return 0m;
        if (raw is decimal d) return d;
        if (raw is double dbl) return double.IsFinite(dbl) ? (decimal)dbl : 0m;
        if (raw is float flt) return float.IsFinite(flt) ? (decimal)flt : 0m;
        if (raw is long l) return l;
        if (raw is int i) return i;
        if (raw is short s) return s;

        var str = ToEnglishDigits(raw.ToString()).Trim();
        if (string.IsNullOrEmpty(str)) return 0m;
        str = Regex.Replace(str, @"[,٬،\s\u00a0]", string.Empty);
        return decimal.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0m;
    }

    public static decimal CeilNum(decimal n) => Math.Ceiling(n);

    public static string DisplayDebtType(string? t)
    {
        var n = Norm(t);
        if (DebtTypeRenames.TryGetValue(n, out var exact)) return exact;

        var nDigits = ToEnglishDigits(n);
        if (DebtTypeRenames.TryGetValue(nDigits, out var exactDigits)) return exactDigits;

        if (Regex.IsMatch(nDigits, @"^هزینه رسیدگی موضوع تبصره\s*6\s*ماده\s*247"))
            return "هزینه رسیدگی موضوع تبصره 6 ماده 247";

        if (Regex.IsMatch(nDigits, @"^جریمه دیر\s*کرد (پرداخت|عوارض)$"))
            return "جریمه دیر کرد پرداخت";

        if (Regex.IsMatch(nDigits, @"^جریمه دیر\s*کرد تسلیم(\s*اظهارنامه)?(\s*-\s*عوارض)?$"))
            return "جریمه دیرکرد تسلیم اظهارنامه";

        return string.IsNullOrEmpty(n) ? "-" : n;
    }

    public static bool HasSettlement(string? v)
    {
        var s = Norm(v);
        if (string.IsNullOrEmpty(s)) return false;
        return s.ToLowerInvariant() is not ("-" or "—" or "ندارد" or "خیر" or "0" or "false" or "نه" or "n" or "no");
    }

    public static string NormalizeDirection(string? raw, decimal amount)
    {
        var dNorm = Norm(raw);
        if (dNorm.Contains("بدهکار", StringComparison.Ordinal) ||
            dNorm.Equals("debit", StringComparison.OrdinalIgnoreCase) ||
            dNorm.Equals("dr", StringComparison.OrdinalIgnoreCase) ||
            dNorm.Equals("dt", StringComparison.OrdinalIgnoreCase))
            return "debit";

        if (dNorm.Contains("بستانکار", StringComparison.Ordinal) ||
            dNorm.Equals("credit", StringComparison.OrdinalIgnoreCase) ||
            dNorm.Equals("cr", StringComparison.OrdinalIgnoreCase) ||
            dNorm.Equals("ct", StringComparison.OrdinalIgnoreCase))
            return "credit";

        return amount >= 0m ? "debit" : "credit";
    }

    public static string ToJalaliString(DateTime dt) =>
        $"{PersianCal.GetYear(dt):0000}/{PersianCal.GetMonth(dt):00}/{PersianCal.GetDayOfMonth(dt):00}";

    public static string NormalizeDateToJalali(object? raw)
    {
        if (raw == null || raw == DBNull.Value) return "-";
        if (raw is DateTime dt) return ToJalaliString(dt);
        if (raw is DateTimeOffset dto) return ToJalaliString(dto.LocalDateTime);

        if (raw is double or float or decimal or long or int)
        {
            var num = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            if (double.IsFinite(num) && num >= 20000 && num <= 80000)
                return ToJalaliString(DateTime.FromOADate(num));
        }

        var str = ToEnglishDigits(raw.ToString()).Trim();
        if (string.IsNullOrEmpty(str) || str == "-" || str.Equals("nan", StringComparison.OrdinalIgnoreCase))
            return "-";

        if (ParseJalali(str) is { } jd) return jd.Format();

        if (DateTime.TryParse(str, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsedDt) &&
            parsedDt.Year >= 1900 && parsedDt.Year <= 2150)
            return ToJalaliString(parsedDt);

        if (double.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var serial) &&
            double.IsFinite(serial) && serial >= 20000 && serial <= 80000)
            return ToJalaliString(DateTime.FromOADate(serial));

        return str;
    }

    public static string ClassifyCredit(TaxStatementEntryDto r)
    {
        var t = Norm(r.TxnType) + " " + Norm(r.Desc);
        if (Regex.IsMatch(t, @"تخصیص\s*مجدد")) return "offset";
        if (t.Contains("تعدیلات", StringComparison.Ordinal)) return "offset";

        var isCheck = Regex.IsMatch(t, @"چک|چکی");
        var isBank = Regex.IsMatch(t, @"بارگذاری|انتقال\s*بانکی|واریز|پرداخت\s*نقدی|پرداخت\s*الکترونیکی|پرداخت\s*خارجی");

        if (isCheck)
            return (HasSettlement(r.SettleMark) || (!string.IsNullOrWhiteSpace(r.SettleDate) && r.SettleDate != "-"))
                ? "payment"
                : "offset";

        if (isBank) return "payment";
        return "offset";
    }

    public static string BestDate(TaxStatementEntryDto r)
    {
        if (!string.IsNullOrWhiteSpace(r.SettleDate) && r.SettleDate != "-") return Norm(r.SettleDate);
        if (!string.IsNullOrWhiteSpace(r.ApplyDate) && r.ApplyDate != "-") return Norm(r.ApplyDate);
        if (!string.IsNullOrWhiteSpace(r.ValueDate) && r.ValueDate != "-") return Norm(r.ValueDate);
        return string.Empty;
    }

    public static string PenaltyBaseDate(TaxStatementEntryDto r)
    {
        if (!string.IsNullOrWhiteSpace(r.ValueDate) && r.ValueDate != "-") return r.ValueDate;
        if (!string.IsNullOrWhiteSpace(r.ApplyDate) && r.ApplyDate != "-") return r.ApplyDate;
        return "-";
    }

    public static bool IsExistingPenalty(TaxStatementEntryDto r) =>
        Norm(r.TxnType).Contains("جریمه", StringComparison.Ordinal);

    public static (decimal Rate, string Label) PenaltyRateFor(TaxStatementEntryDto r)
    {
        var t = Norm(r.DebtType) + " " + Norm(r.TxnType);
        if (Regex.IsMatch(t, @"ارزش\s*افزوده"))
            return (0.02m, "۲٪ (ماده ۲۳/۳۷ ارزش افزوده)");
        return (0.025m, "۲/۵٪ (ماده ۱۹۰ ق.م.م)");
    }

    public static JalaliDate? ParseJalali(string? str)
    {
        if (string.IsNullOrWhiteSpace(str) || str is "-" or "—") return null;
        var s = Regex.Replace(ToEnglishDigits(str).Replace('/', '-'), @"[^\d-]", string.Empty);
        var parts = s.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => int.TryParse(p, out var v) ? v : -1)
            .ToArray();

        if (parts.Length < 3 || parts.Any(p => p < 0)) return null;
        if (parts[0] < 1200 || parts[0] > 1600) return null;
        if (parts[1] < 1 || parts[1] > 12) return null;
        if (parts[2] < 1 || parts[2] > 31) return null;
        return new JalaliDate(parts[0], parts[1], parts[2]);
    }

    public static JalaliDate AddDays(JalaliDate jd, int days)
    {
        int y = jd.Y, m = jd.M, d = jd.D;
        int remaining = days;
        while (remaining > 0)
        {
            int monthLen = PersianMonthDays[m - 1];
            if (d + remaining <= monthLen)
            {
                d += remaining;
                remaining = 0;
            }
            else
            {
                remaining -= (monthLen - d + 1);
                d = 1;
                m++;
                if (m > 12)
                {
                    m = 1;
                    y++;
                }
            }
        }
        return new JalaliDate(y, m, d);
    }

    public static int DiffDaysJalali(JalaliDate a, JalaliDate b)
    {
        int days = 0;
        var cur = a;
        while (cur.CompareTo(b) < 0)
        {
            const int step = 30;
            var next = AddDays(cur, step);
            if (next.CompareTo(b) > 0)
            {
                cur = AddDays(cur, 1);
                days++;
            }
            else
            {
                cur = next;
                days += step;
            }
            if (days > 100000) break;
        }
        return Math.Max(0, days);
    }

    public static JalaliDate GetTodayJalali(DateTime? utcNow = null)
    {
        var tehranTz = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows() ? "Iran Standard Time" : "Asia/Tehran");
        var local = TimeZoneInfo.ConvertTimeFromUtc(utcNow ?? DateTime.UtcNow, tehranTz);
        return new JalaliDate(
            PersianCal.GetYear(local),
            PersianCal.GetMonth(local),
            PersianCal.GetDayOfMonth(local));
    }

    public static int DebtPriority(string label)
    {
        var n = ToEnglishDigits(Norm(label));
        var firstPart = Norm(n.Split('/')[0]);

        if (firstPart == "مالیات" || (Regex.IsMatch(firstPart, @"^مالیات(\s|$)") && !Regex.IsMatch(firstPart, @"جریمه|هزینه|عوارض")))
            return 1;

        if ((firstPart == "عوارض" || firstPart.Contains("عوارض", StringComparison.Ordinal)) && !Regex.IsMatch(firstPart, @"جریمه|هزینه"))
            return 2;

        if (Regex.IsMatch(n, @"هزینه رسیدگی موضوع تبصره\s*6\s*ماده\s*247"))
            return 3;

        return 4;
    }

    public List<TaxDebtGroupSummaryDto> BuildGroups(
        IEnumerable<TaxStatementEntryDto> entries,
        string groupBy = "debtType",
        string? yearFilter = null,
        string? search = null,
        string sortBy = "customOrder")
    {
        var active = string.IsNullOrWhiteSpace(yearFilter)
            ? entries
            : entries.Where(r => string.Equals(r.Year, yearFilter, StringComparison.Ordinal));

        var fields = (string.IsNullOrWhiteSpace(groupBy) ? "debtType" : groupBy).Split('+');
        var map = new Dictionary<string, TaxDebtGroupSummaryDto>(StringComparer.Ordinal);

        static string GetField(TaxStatementEntryDto r, string field) => field switch
        {
            "debtType" => r.DebtType,
            "txnType" => r.TxnType,
            "year" => r.Year,
            "period" => r.Period,
            "desc" => r.Desc,
            "entity" => r.Entity,
            _ => r.DebtType
        };

        foreach (var r in active)
        {
            var keyParts = fields.Select(f =>
            {
                var v = Norm(GetField(r, f));
                return f == "debtType" ? DisplayDebtType(v) : v;
            });
            var key = string.Join(" ⟂ ", keyParts);

            if (!map.TryGetValue(key, out var g))
            {
                var displayParts = fields.Select(f =>
                {
                    var v = GetField(r, f);
                    return f == "debtType" ? DisplayDebtType(v) : (string.IsNullOrWhiteSpace(v) ? "-" : v);
                });
                g = new TaxDebtGroupSummaryDto
                {
                    Key = key,
                    DisplayName = string.Join(" / ", displayParts)
                };
                map[key] = g;
            }

            g.Count++;
            if (r.Debit > 0) g.Debit += r.Debit;
            if (r.Credit > 0)
            {
                g.Credit += r.Credit;
                var cat = ClassifyCredit(r);
                if (cat == "offset") g.CreditOffset += r.Credit;
                else
                {
                    g.CreditPayment += r.Credit;
                    var d = BestDate(r);
                    if (!string.IsNullOrEmpty(d) && string.CompareOrdinal(d, g.LastPaymentDate) > 0)
                        g.LastPaymentDate = d;
                }
            }
            g.Items.Add(r);
        }

        var list = map.Values.ToList();
        foreach (var g in list)
            g.Net = g.Debit - g.Credit;

        var q = Norm(search);
        if (!string.IsNullOrEmpty(q))
            list = list.Where(g => Norm(g.DisplayName).Contains(q, StringComparison.Ordinal)).ToList();

        var faCompare = StringComparer.Create(new CultureInfo("fa-IR"), ignoreCase: false);
        list.Sort((a, b) => sortBy switch
        {
            "customOrder" => CompareCustomOrder(a, b, faCompare),
            "netAsc" => a.Net.CompareTo(b.Net),
            "debitDesc" => b.Debit.CompareTo(a.Debit),
            "creditDesc" => b.Credit.CompareTo(a.Credit),
            "name" => faCompare.Compare(a.DisplayName, b.DisplayName),
            _ => b.Net.CompareTo(a.Net)
        });

        return list;
    }

    private static int CompareCustomOrder(TaxDebtGroupSummaryDto a, TaxDebtGroupSummaryDto b, StringComparer faCompare)
    {
        var pa = DebtPriority(a.DisplayName);
        var pb = DebtPriority(b.DisplayName);
        if (pa != pb) return pa.CompareTo(pb);
        if (b.Net != a.Net) return b.Net.CompareTo(a.Net);
        return faCompare.Compare(a.DisplayName, b.DisplayName);
    }

    public List<TaxDebtPenaltyGroupDto> ComputePenalties(
        IEnumerable<TaxStatementEntryDto> entries,
        DateTime? utcNow = null)
    {
        var result = new List<TaxDebtPenaltyGroupDto>();
        var buckets = new Dictionary<string, (string Year, string Period, string DebtType, List<TaxStatementEntryDto> Debits, List<TaxStatementEntryDto> Credits)>(StringComparer.Ordinal);

        foreach (var r in entries)
        {
            var dt = DisplayDebtType(r.DebtType);
            var key = $"{r.Year} ⟂ {r.Period} ⟂ {dt}";
            if (!buckets.TryGetValue(key, out var b))
            {
                b = (r.Year, r.Period, dt, new List<TaxStatementEntryDto>(), new List<TaxStatementEntryDto>());
                buckets[key] = b;
            }
            if (r.Debit > 0 && !IsExistingPenalty(r)) b.Debits.Add(r);
            if (r.Credit > 0) b.Credits.Add(r);
        }

        var today = GetTodayJalali(utcNow);

        foreach (var (_, b) in buckets)
        {
            if (b.Debits.Count == 0) continue;

            var debitDates = b.Debits
                .Select(r => ParseJalali(PenaltyBaseDate(r)))
                .Where(d => d.HasValue)
                .Select(d => d!.Value)
                .OrderBy(d => d)
                .ToList();

            if (debitDates.Count == 0) continue;
            var startDate = debitDates[0];

            var creditDates = b.Credits
                .Select(r => ParseJalali(PenaltyBaseDate(r)))
                .Where(d => d.HasValue)
                .Select(d => d!.Value)
                .OrderBy(d => d)
                .ToList();

            var endDate = creditDates.Count > 0 ? creditDates[0] : today;
            var delayDays = DiffDaysJalali(startDate, endDate);
            if (delayDays <= 0) continue;

            var baseAmount = b.Debits.Sum(r => r.Debit);
            var (rate, label) = PenaltyRateFor(b.Debits[0]);
            var dailyRate = rate / 30m;

            var monthlyRows = new List<TaxDebtPenaltyMonthDto>();
            var cur = startDate;
            int remaining = delayDays;
            int idx = 0;

            while (remaining > 0)
            {
                int step = Math.Min(30, remaining);
                var next = AddDays(cur, step);
                var monthPenalty = Math.Ceiling(baseAmount * dailyRate * step);
                monthlyRows.Add(new TaxDebtPenaltyMonthDto
                {
                    Index = idx + 1,
                    From = cur.Format(),
                    To = next.Format(),
                    Days = step,
                    Penalty = monthPenalty
                });
                cur = next;
                remaining -= step;
                idx++;
            }

            var penalty = Math.Ceiling(baseAmount * dailyRate * delayDays);
            result.Add(new TaxDebtPenaltyGroupDto
            {
                Year = b.Year,
                Period = b.Period,
                DebtType = b.DebtType,
                BaseAmount = baseAmount,
                StartDate = startDate.Format(),
                EndDate = endDate.Format(),
                EndDateIsToday = creditDates.Count == 0,
                DelayDays = delayDays,
                DelayMonths = delayDays / 30,
                RemainingDays = delayDays % 30,
                Rate = rate,
                RateLabel = label,
                Penalty = penalty,
                MonthlyRows = monthlyRows
            });
        }

        result.Sort((a, b) =>
        {
            var pa = DebtPriority(a.DebtType);
            var pb = DebtPriority(b.DebtType);
            if (pa != pb) return pa.CompareTo(pb);
            int.TryParse(ToEnglishDigits(a.Year), out var ya);
            int.TryParse(ToEnglishDigits(b.Year), out var yb);
            if (yb != ya) return yb.CompareTo(ya);
            return b.Penalty.CompareTo(a.Penalty);
        });

        return result;
    }

    public static string ComputeYearsSpan(IEnumerable<TaxStatementEntryDto> entries)
    {
        var years = entries
            .Select(e => e.Year?.Trim())
            .Where(y => !string.IsNullOrWhiteSpace(y) && y != "-")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(y => int.TryParse(ToEnglishDigits(y), out var n) ? n : int.MaxValue)
            .ThenBy(y => y, StringComparer.Ordinal)
            .ToList();

        if (years.Count == 0) return "—";
        if (years.Count == 1) return years[0]!;
        return $"{years[0]} تا {years[^1]}";
    }
}
