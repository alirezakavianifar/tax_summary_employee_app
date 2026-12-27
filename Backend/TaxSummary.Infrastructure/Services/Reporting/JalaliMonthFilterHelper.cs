using System.Globalization;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// ابزار کمکی تجزیه، تطبیق و قالب‌بندی ماه‌های شمسی (ایرانی) برای گزارش‌گیری ماهانه عملکرد حسابرسان
/// </summary>
public static class JalaliMonthFilterHelper
{
    private static readonly PersianCalendar PersianCal = new();

    public static readonly string[] PersianMonthNames =
    {
        "فروردین",
        "اردیبهشت",
        "خرداد",
        "تیر",
        "مرداد",
        "شهریور",
        "مهر",
        "آبان",
        "آذر",
        "دی",
        "بهمن",
        "اسفند"
    };

    /// <summary>
    /// استخراج سال و ماه شمسی از رشته‌های تاریخ شمسی (با جداکننده / یا - و ارقام فارسی/انگلیسی)
    /// یا تبدیل تاریخ میلادی به شمسی در صورت تشخیص سال میلادی
    /// </summary>
    public static bool TryParseJalaliYearMonth(string? rawDate, out int year, out int month)
    {
        year = 0;
        month = 0;
        if (string.IsNullOrWhiteSpace(rawDate))
            return false;

        var bucket = PivotMatrixBuilder.ExtractShamsiDateBucket(rawDate, "yearmonth");
        if (string.IsNullOrWhiteSpace(bucket))
            return false;

        var parts = bucket.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 &&
            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) &&
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int m))
        {
            // Valid Jalali year-month
            if (y is >= 1300 and <= 1500 && m is >= 1 and <= 12)
            {
                year = y;
                month = m;
                return true;
            }

            // Gregorian date fallback -> convert to Jalali
            if (y is >= 1970 and <= 2100 && m is >= 1 and <= 12)
            {
                var normalized = CustomDatasetFieldHelper.ToEnglishDigits(rawDate).Replace('-', '/').Trim();
                var spaceIdx = normalized.IndexOfAny(new[] { ' ', 'T' });
                if (spaceIdx > 0)
                    normalized = normalized[..spaceIdx];

                if (DateTime.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                {
                    year = PersianCal.GetYear(dt);
                    month = PersianCal.GetMonth(dt);
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// بررسی انطباق تاریخ با فیلتر سال و/یا ماه شمسی انتخاب‌شده
    /// </summary>
    public static bool MatchesPeriod(string? rawDate, int? shamsiYear, int? shamsiMonth)
    {
        if (!shamsiYear.HasValue && !shamsiMonth.HasValue)
            return true;

        if (!TryParseJalaliYearMonth(rawDate, out int y, out int m))
            return false;

        if (shamsiYear.HasValue && y != shamsiYear.Value)
            return false;

        if (shamsiMonth.HasValue && m != shamsiMonth.Value)
            return false;

        return true;
    }

    public static bool HasPeriodFilter(int? shamsiYear, int? shamsiMonth) =>
        shamsiYear.HasValue || shamsiMonth.HasValue;

    public static string GetPersianMonthName(int month) =>
        month is >= 1 and <= 12 ? PersianMonthNames[month - 1] : string.Empty;

    public static string FormatYearMonthKey(int year, int month) =>
        $"{year:0000}/{month:00}";

    public static string FormatPeriodLabelFa(int? shamsiYear, int? shamsiMonth)
    {
        if (shamsiYear.HasValue && shamsiMonth.HasValue)
            return $"{GetPersianMonthName(shamsiMonth.Value)} {ToPersianDigits(shamsiYear.Value.ToString(CultureInfo.InvariantCulture))}";

        if (shamsiYear.HasValue)
            return $"سال {ToPersianDigits(shamsiYear.Value.ToString(CultureInfo.InvariantCulture))}";

        if (shamsiMonth.HasValue)
            return $"{GetPersianMonthName(shamsiMonth.Value)} (همه سال‌ها)";

        return "کل دوره";
    }

    public static (string DateFrom, string DateTo) GetMonthDateRange(int shamsiYear, int shamsiMonth)
    {
        int days = PersianCal.GetDaysInMonth(shamsiYear, shamsiMonth);
        return ($"{shamsiYear:0000}/{shamsiMonth:00}/01", $"{shamsiYear:0000}/{shamsiMonth:00}/{days:00}");
    }

    public static string ToPersianDigits(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        return input
            .Replace('0', '۰')
            .Replace('1', '۱')
            .Replace('2', '۲')
            .Replace('3', '۳')
            .Replace('4', '۴')
            .Replace('5', '۵')
            .Replace('6', '۶')
            .Replace('7', '۷')
            .Replace('8', '۸')
            .Replace('9', '۹');
    }
}
