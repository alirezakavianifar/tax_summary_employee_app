using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Shared field inference, digit normalization, and cell formatting helpers for Excel &amp; SQL Server custom datasets
/// </summary>
internal static class CustomDatasetFieldHelper
{
    private static readonly PersianCalendar PersianCalendar = new();

    public static string ToEnglishDigits(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else if (ch == 'ي') sb.Append('ی');
            else if (ch == 'ك') sb.Append('ک');
            else sb.Append(ch);
        }
        return sb.ToString().Trim();
    }

    public static string ToPersianDigits(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch >= '0' && ch <= '9') sb.Append((char)('۰' + (ch - '0')));
            else if (ch == 'ي') sb.Append('ی');
            else if (ch == 'ك') sb.Append('ک');
            else sb.Append(ch);
        }
        return sb.ToString().Trim();
    }

    public static object? FormatTypedValue(object? rawVal, string dataType)
    {
        if (rawVal == null || rawVal == DBNull.Value) return null;

        switch (dataType.ToLowerInvariant())
        {
            case "currency":
            case "number":
                if (rawVal is decimal d) return d;
                if (rawVal is double dbl) return (decimal)dbl;
                if (rawVal is float flt) return (decimal)flt;
                if (rawVal is long l) return (decimal)l;
                if (rawVal is int i) return (decimal)i;
                if (rawVal is short s) return (decimal)s;
                if (rawVal is byte b) return (decimal)b;
                var cleanNum = Regex.Replace(ToEnglishDigits(rawVal.ToString() ?? string.Empty), @"[,،٬\s]", "");
                if (decimal.TryParse(cleanNum, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDec))
                    return parsedDec;
                return rawVal;

            case "year":
                if (rawVal is int y) return y;
                if (rawVal is long yl) return (int)yl;
                if (rawVal is short ys) return (int)ys;
                var cleanYear = Regex.Replace(ToEnglishDigits(rawVal.ToString() ?? string.Empty), @"[,،٬\s]", "");
                if (int.TryParse(cleanYear, out var py)) return py;
                return rawVal;

            case "date":
                if (rawVal is DateTime dt)
                    return FormatDateTimeToShamsi(dt);
                if (rawVal is DateTimeOffset dto)
                    return FormatDateTimeToShamsi(dto.LocalDateTime);
                if (rawVal is DateOnly dateOnly)
                    return FormatDateTimeToShamsi(dateOnly.ToDateTime(TimeOnly.MinValue));
                return rawVal.ToString();

            default:
                if (rawVal is DateTime dtDef)
                    return FormatDateTimeToShamsi(dtDef);
                if (rawVal is DateTimeOffset dtoDef)
                    return FormatDateTimeToShamsi(dtoDef.LocalDateTime);
                if (rawVal is bool boolVal)
                    return boolVal ? "بله" : "خیر";
                return rawVal.ToString();
        }
    }

    public static object? FormatSampleCellValue(object? val, string dataType)
    {
        if (val == null || val == DBNull.Value) return null;

        if (val is DateTime || val is DateTimeOffset || val is DateOnly || val is bool)
            return FormatTypedValue(val, dataType);

        var s = val.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(s)) return null;

        if (dataType == "currency" || dataType == "number")
        {
            var clean = Regex.Replace(ToEnglishDigits(s), @"[,،٬\s]", "");
            if (decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out var dec)) return dec;
        }

        if (dataType == "year")
        {
            var clean = Regex.Replace(ToEnglishDigits(s), @"[,،٬\s]", "");
            if (int.TryParse(clean, out var yr)) return yr;
        }

        return s;
    }

    public static string InferDataType(string header, List<string> sampleValues, string? sqlDataType = null)
    {
        var lowerSql = sqlDataType?.Trim().ToLowerInvariant();
        if (lowerSql is "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset")
            return "date";

        if (lowerSql == "bit")
            return "badge";

        var inferred = InferDataTypeFromHeaderAndSamples(header, sampleValues);

        // If header/sample heuristic fell back to string on a strongly-typed SQL numeric column, refine to number/currency
        if (inferred == "string" && !string.IsNullOrEmpty(lowerSql))
        {
            if (lowerSql is "money" or "smallmoney")
                return "currency";
            if (lowerSql is "decimal" or "numeric" or "float" or "real" or "int" or "bigint" or "smallint" or "tinyint")
                return "number";
        }

        return inferred;
    }

    private static string InferDataTypeFromHeaderAndSamples(string header, List<string> sampleValues)
    {
        var lowerHeader = header.Trim().ToLowerInvariant();

        // 1. Year
        if (lowerHeader.Contains("سال") || lowerHeader.Contains("fiscal") || lowerHeader.Contains("year"))
            return "year";

        // 2. Date
        if (lowerHeader.Contains("تاریخ") || lowerHeader.Contains("date") || lowerHeader.Contains("صدور") || lowerHeader.Contains("سررسید") || lowerHeader.Contains("مهلت"))
            return "date";

        // 3. Explicit Person Name / Full Name
        if ((lowerHeader.Contains("نام و نام خانوادگی") || lowerHeader.Contains("نام خانوادگی") || lowerHeader.StartsWith("نام ") || lowerHeader.Contains(" نام ")) &&
            !lowerHeader.Contains("ثبت نام") && !lowerHeader.Contains("سامانه"))
        {
            return "string";
        }

        // 4. Explicit Currency Amounts
        if (lowerHeader.Contains("مبلغ") ||
            lowerHeader.Contains("درآمد") ||
            lowerHeader.Contains("درامد") ||
            lowerHeader.Contains("مأخذ") ||
            lowerHeader.Contains("ماخذ") ||
            lowerHeader.Contains("ریال") ||
            lowerHeader.Contains("حقوق") ||
            lowerHeader.Contains("هزینه") ||
            lowerHeader.Contains("جریمه") ||
            lowerHeader.Contains("عوارض") ||
            lowerHeader.Contains("بدهی") ||
            lowerHeader.Contains("تعدیل") ||
            lowerHeader.Contains("amount") ||
            lowerHeader.Contains("salary"))
        {
            return "currency";
        }

        // 5. Validation flag / status
        if (lowerHeader.Contains("اعتبارسنجی") || lowerHeader.Contains("اعتبار سنجی"))
            return "badge";

        // 6. ID / Tracking / Declaration / National Code / Docket / Key / Code
        if (lowerHeader.StartsWith("کد") ||
            lowerHeader.Contains(" کد ") ||
            lowerHeader.Contains("کد ") ||
            lowerHeader.Contains("_کد") ||
            lowerHeader.Contains("کد_") ||
            lowerHeader.Contains("شناسه") ||
            lowerHeader.Contains("کدملی") ||
            lowerHeader.Contains("کد ملی") ||
            lowerHeader.Contains("کلاسه") ||
            lowerHeader.Contains("پرونده") ||
            lowerHeader.Contains("کلید") ||
            lowerHeader.Contains("شماره") ||
            lowerHeader.Contains("ردیف") ||
            lowerHeader.Contains("سریال") ||
            lowerHeader.Contains("بارکد") ||
            lowerHeader.Contains("تین") ||
            lowerHeader.Contains("شبا") ||
            lowerHeader.Contains("پستی") ||
            lowerHeader.Contains("tracking") ||
            lowerHeader.Contains("nationalid") ||
            lowerHeader.Contains("tin") ||
            lowerHeader.Contains("dossier") ||
            lowerHeader.Contains("key") ||
            lowerHeader.Contains("code") ||
            lowerHeader.Contains("personnel") ||
            lowerHeader.Contains("serial") ||
            lowerHeader.EndsWith("number") ||
            lowerHeader.EndsWith("_no") ||
            lowerHeader.EndsWith(" id") ||
            lowerHeader.EndsWith("_id") ||
            lowerHeader == "id")
        {
            return "id";
        }

        // 7. Name / Title / Department / Description
        if (lowerHeader.Contains("عنوان") ||
            lowerHeader.Contains("شرح") ||
            lowerHeader.Contains("توضیح") ||
            lowerHeader.Contains("متن") ||
            lowerHeader.Contains("آدرس") ||
            lowerHeader.Contains("واحد") ||
            lowerHeader.Contains("اداره") ||
            lowerHeader.Contains("ثبت نام"))
        {
            return "string";
        }

        // 8. Badge / Category / Status
        if (lowerHeader.Contains("وضعیت") ||
            lowerHeader.Contains("نوع") ||
            lowerHeader.Contains("منبع") ||
            lowerHeader.Contains("مرحله") ||
            lowerHeader.Contains("status") ||
            lowerHeader.Contains("state"))
        {
            return "badge";
        }

        // 9. General Tax mentions
        if (lowerHeader.Contains("مالیات") || lowerHeader.Contains("tax"))
            return "currency";

        // 10. Value-based heuristic across samples
        if (sampleValues.Count > 0)
        {
            bool allNumeric = true;
            bool hasLargeCurrencyLike = false;
            bool isNationalIdOrDossier = false;
            bool allYearRange = true;

            foreach (var val in sampleValues)
            {
                var clean = Regex.Replace(ToEnglishDigits(val), @"[,،٬\s]", "");
                if (decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out var dec))
                {
                    if (clean.Length >= 10 && !clean.Contains('.'))
                        isNationalIdOrDossier = true;
                    else if (dec > 100000)
                        hasLargeCurrencyLike = true;

                    if (dec < 1300 || dec > 1450) allYearRange = false;
                }
                else
                {
                    allNumeric = false;
                    allYearRange = false;
                    break;
                }
            }

            if (allNumeric)
            {
                if (allYearRange) return "year";
                if (isNationalIdOrDossier) return "id";
                if (hasLargeCurrencyLike) return "currency";
                return "number";
            }
        }

        return "string";
    }

    public static string GenerateSafeReportCode(string baseName, string prefix = "REP_")
    {
        var clean = Regex.Replace(baseName, @"[^a-zA-Z0-9_]", "_");
        clean = Regex.Replace(clean, @"_+", "_").Trim('_');
        if (string.IsNullOrWhiteSpace(clean)) clean = "CUSTOM_REPORT";
        if (!clean.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            !clean.StartsWith("REP_", StringComparison.OrdinalIgnoreCase))
        {
            clean = prefix + clean;
        }

        if (clean.Length > 50) clean = clean[..50];
        return clean.ToUpperInvariant();
    }

    private static string FormatDateTimeToShamsi(DateTime dt)
    {
        if (dt.Year < 622)
            return dt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

        return $"{PersianCalendar.GetYear(dt):0000}/{PersianCalendar.GetMonth(dt):00}/{PersianCalendar.GetDayOfMonth(dt):00}";
    }
}
