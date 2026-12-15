using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Infrastructure.Services.Reporting;

internal static class TaxpayerDrilldownFieldResolver
{
    public const string DefaultGroupALabel = "قطعی صادر / ابلاغ شده";
    public const string DefaultGroupBLabel = "سایر وضعیت‌ها (دادرسی)";
    public static readonly string[] DefaultGroupAKeywords = { "قطعی صادر شده", "قطعی ابلاغ شده" };

    public static readonly string[] SummaryPresetHeaders =
    {
        "نام اداره سنیم",
        "تین سنیم مودی",
        "نام مودی",
        "سال عملکرد",
        "منبع",
        "دوره",
        "وضعیت فعلی",
        "مانده از اصل",
        "کل مانده با ترتیب پرداخت"
    };

    public static readonly string[] QatiPresetHeaders =
    {
        "نام اداره سنیم",
        "وضعیت فعلی",
        "تین سنیم مودی",
        "نام مودی",
        "سال عملکرد",
        "منبع",
        "دوره",
        "مالیات ابرازی",
        "مالیات تشخیصی",
        "مالیات قطعی",
        "نام حسابرس",
        "شماره برگ تشخیص",
        "تاریخ صدور برگ تشخیص",
        "تاریخ صدور قطعی",
        "مانده از اصل",
        "کل مانده با ترتیب پرداخت",
        "شماره تلفن همراه"
    };

    public static readonly string[] OtherPresetHeaders =
    {
        "وضعیت فعلی",
        "وضعیت بعدی",
        "تین سنیم مودی",
        "نام مودی",
        "سال عملکرد",
        "منبع",
        "دوره",
        "نام حسابرس",
        "شماره برگ تشخیص",
        "تاریخ صدور برگ تشخیص",
        "تاریخ ابلاغ برگ تشخیص",
        "اعتراض بدوی-نتیجه رای",
        "اعتراض بدوی-تاریخ ابلاغ رای بدوی",
        "اعتراض بدوی-نام نماینده سازمان در هیئت بدوی",
        "اعتراض تجدیدنظر-تاریخ دریافت مورد اعتراض و شکایت",
        "اعتراض تجدیدنظر-نتیجه رای",
        "اعتراض تجدیدنظر-تاریخ ابلاغ رای تجدید نظر",
        "اعتراض تجدیدنظر-نام نماینده سازمان",
        "سامانه دادرسی-تاریخ برگزاری جلسه",
        "سامانه دادرسی-تاریخ ثبت تعیین نوبت",
        "سامانه دادرسی-نتیجه جلسه",
        "سامانه دادرسی-وضعیت جلسه",
        "سامانه دادرسی-نام سرپرست مجری قرار",
        "سامانه دادرسی-تاریخ ثبت نتیجه جلسه",
        "سامانه دادرسی-تاریخ ثبت گزارش قرار",
        "سامانه دادرسی-تاریخ تخصیص قرار",
        "سامانه دادرسی-تاریخ تایید گزارش قرار",
        "سامانه دادرسی-مهلت ارسال گزارش",
        "سامانه دادرسی-عنوان نوع نتیجه جلسه"
    };

    public static string NormalizePersian(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var s = CustomDatasetFieldHelper.ToEnglishDigits(input)
            .Replace("\u200c", " ")
            .Replace("\u200f", " ")
            .Replace("ي", "ی")
            .Replace("ك", "ک")
            .Replace("ة", "ه");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    public static bool IsGroupAStatus(string? statusValue, IReadOnlyList<string>? keywords)
    {
        var norm = NormalizePersian(statusValue);
        if (string.IsNullOrEmpty(norm))
            return false;

        var effectiveKeywords = keywords != null && keywords.Count > 0
            ? keywords
            : DefaultGroupAKeywords;

        foreach (var kw in effectiveKeywords)
        {
            var normKw = NormalizePersian(kw);
            if (!string.IsNullOrEmpty(normKw) && norm.Contains(normKw, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static decimal ParseDecimal(object? raw)
    {
        if (raw == null || raw == DBNull.Value)
            return 0m;

        if (raw is decimal d) return d;
        if (raw is double dbl) return (decimal)dbl;
        if (raw is float flt) return (decimal)flt;
        if (raw is long l) return l;
        if (raw is int i) return i;
        if (raw is short s) return s;

        var text = CustomDatasetFieldHelper.ToEnglishDigits(raw.ToString() ?? string.Empty);
        text = Regex.Replace(text, @"[,،٬\s]", "");
        text = Regex.Replace(text, @"[^\d.\-]", "");
        return decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0m;
    }

    public static string FormatCellString(object? raw)
    {
        if (raw == null || raw == DBNull.Value)
            return string.Empty;
        return raw.ToString()?.Trim() ?? string.Empty;
    }

    public static TaxpayerDrilldownConfigDto ResolveConfig(
        IReadOnlyList<CustomDatasetColumnDto> columns,
        TaxpayerDrilldownConfigDto? userConfig)
    {
        var validFields = columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

        string? ValidOrNull(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return null;
            return validFields.TryGetValue(candidate.Trim(), out var col) ? col.FieldName : null;
        }

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        var tinField = ValidOrNull(userConfig?.TinField)
            ?? mapper.TaxpayerTinField
            ?? FindColumnBySynonyms(columns, new[] { "تین سنیم مودی", "تین مودی", "شناسه ملی مودی", "شناسه ملی", "کد اقتصادی", "tin" });

        var nameField = ValidOrNull(userConfig?.TaxpayerNameField)
            ?? FindColumnBySynonyms(columns, new[] { "نام مودی", "نام و نام خانوادگی مودی", "نام شرکت", "مودی" }, exclude: new[] { "تین", "شناسه", "کد", "نوع", "شخصیت" });

        var officeField = ValidOrNull(userConfig?.OfficeField)
            ?? mapper.OfficeNameField
            ?? FindColumnBySynonyms(columns, new[] { "نام اداره سنیم", "نام اداره امور سنیم", "نام اداره", "اداره امور مالیاتی", "اداره مالیاتی", "اداره" }, exclude: new[] { "کد", "کل" });

        var taxSourceField = ValidOrNull(userConfig?.TaxSourceField)
            ?? mapper.TaxSourceField
            ?? FindColumnBySynonyms(columns, new[] { "منبع", "منبع مالیاتی", "منبع اظهارنامه" }, exclude: new[] { "قطعیت" });

        var fiscalYearField = ValidOrNull(userConfig?.FiscalYearField)
            ?? FindColumnBySynonyms(columns, new[] { "سال عملکرد", "سال مالی", "سال" }, exclude: new[] { "تاریخ", "ارسال" })
            ?? columns.FirstOrDefault(c => string.Equals(c.DataType, "year", StringComparison.OrdinalIgnoreCase))?.FieldName;

        var periodField = ValidOrNull(userConfig?.PeriodField)
            ?? FindColumnBySynonyms(columns, new[] { "دوره", "دوره عملکرد", "دوره مالیاتی" });

        var statusField = ValidOrNull(userConfig?.StatusField)
            ?? mapper.CurrentStatusField
            ?? FindColumnBySynonyms(columns, new[] { "وضعیت فعلی", "وضعیت پرونده", "وضعیت" }, exclude: new[] { "بعدی", "جلسه" });

        var principalField = ValidOrNull(userConfig?.PrincipalBalanceField)
            ?? FindColumnBySynonyms(columns, new[] { "مانده از اصل", "مانده اصل مالیات", "مانده اصل" });

        var totalBalanceField = ValidOrNull(userConfig?.TotalBalanceField)
            ?? FindColumnBySynonyms(columns, new[] { "کل مانده با ترتیب پرداخت", "کل مانده", "جمع مانده", "مانده کل" });

        var keywords = (userConfig?.GroupAStatusKeywords ?? new List<string>())
            .Select(k => k?.Trim())
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (keywords.Count == 0)
            keywords = DefaultGroupAKeywords.ToList();

        var groupALabel = string.IsNullOrWhiteSpace(userConfig?.GroupALabel)
            ? DefaultGroupALabel
            : userConfig.GroupALabel.Trim();

        var groupBLabel = string.IsNullOrWhiteSpace(userConfig?.GroupBLabel)
            ? DefaultGroupBLabel
            : userConfig.GroupBLabel.Trim();

        var summaryCols = FilterValidFieldNames(userConfig?.SummaryColumns, validFields);
        if (summaryCols.Count == 0)
        {
            summaryCols = MatchPresetHeaders(columns, SummaryPresetHeaders);
            if (summaryCols.Count < 3)
            {
                var roleDefaults = new[] { officeField, tinField, nameField, fiscalYearField, taxSourceField, periodField, statusField, principalField, totalBalanceField }
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .Cast<string>();
                foreach (var f in roleDefaults)
                {
                    if (!summaryCols.Contains(f, StringComparer.OrdinalIgnoreCase))
                        summaryCols.Add(f);
                }
                foreach (var c in columns.Where(c => c.IsVisible).OrderBy(c => c.DisplayOrder))
                {
                    if (summaryCols.Count >= 10) break;
                    if (!summaryCols.Contains(c.FieldName, StringComparer.OrdinalIgnoreCase))
                        summaryCols.Add(c.FieldName);
                }
            }
        }

        var groupACols = FilterValidFieldNames(userConfig?.GroupAColumns, validFields);
        if (groupACols.Count == 0)
        {
            groupACols = MatchPresetHeaders(columns, QatiPresetHeaders);
            if (groupACols.Count == 0)
            {
                groupACols = columns.Where(c => c.IsVisible).OrderBy(c => c.DisplayOrder).Select(c => c.FieldName).ToList();
            }
        }

        var groupBCols = FilterValidFieldNames(userConfig?.GroupBColumns, validFields);
        if (groupBCols.Count == 0)
        {
            groupBCols = MatchPresetHeaders(columns, OtherPresetHeaders);
            if (groupBCols.Count == 0)
            {
                groupBCols = columns.Where(c => c.IsVisible).OrderBy(c => c.DisplayOrder).Select(c => c.FieldName).ToList();
            }
        }

        return new TaxpayerDrilldownConfigDto
        {
            TinField = tinField,
            TaxpayerNameField = nameField,
            OfficeField = officeField,
            TaxSourceField = taxSourceField,
            FiscalYearField = fiscalYearField,
            PeriodField = periodField,
            StatusField = statusField,
            PrincipalBalanceField = principalField,
            TotalBalanceField = totalBalanceField,
            GroupALabel = groupALabel,
            GroupBLabel = groupBLabel,
            GroupAStatusKeywords = keywords,
            SummaryColumns = summaryCols,
            GroupAColumns = groupACols,
            GroupBColumns = groupBCols
        };
    }

    public static List<ReportColumnMetadataDto> ToColumnMetadataList(
        IReadOnlyList<CustomDatasetColumnDto> allColumns,
        IReadOnlyList<string> fieldNames)
    {
        var byField = allColumns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);
        var result = new List<ReportColumnMetadataDto>();
        int order = 1;
        foreach (var field in fieldNames)
        {
            if (byField.TryGetValue(field, out var c))
            {
                result.Add(new ReportColumnMetadataDto
                {
                    FieldName = c.FieldName,
                    PersianLabel = string.IsNullOrWhiteSpace(c.PersianLabel) ? c.OriginalHeader : c.PersianLabel,
                    DataType = c.DataType,
                    IsVisible = true,
                    IsSortable = c.IsSortable,
                    HasAggregateSum = c.HasAggregateSum,
                    Aggregate = c.Aggregate,
                    Alignment = c.Alignment,
                    DisplayOrder = order++
                });
            }
        }
        return result;
    }

    private static List<string> FilterValidFieldNames(
        IReadOnlyList<string>? requested,
        Dictionary<string, CustomDatasetColumnDto> validFields)
    {
        var result = new List<string>();
        if (requested == null) return result;
        foreach (var item in requested)
        {
            if (string.IsNullOrWhiteSpace(item)) continue;
            if (validFields.TryGetValue(item.Trim(), out var col) &&
                !result.Contains(col.FieldName, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(col.FieldName);
            }
        }
        return result;
    }

    private static List<string> MatchPresetHeaders(
        IReadOnlyList<CustomDatasetColumnDto> columns,
        IReadOnlyList<string> presetHeaders)
    {
        var matched = new List<string>();
        var indexed = columns.Select(c => new
        {
            Col = c,
            NormOrig = NormalizePersian(c.OriginalHeader),
            NormLabel = NormalizePersian(c.PersianLabel),
            NormField = NormalizePersian(c.FieldName)
        }).ToList();

        foreach (var preset in presetHeaders)
        {
            var normPreset = NormalizePersian(preset);
            var hit = indexed.FirstOrDefault(x =>
                x.NormOrig == normPreset ||
                x.NormLabel == normPreset ||
                x.NormField == normPreset);

            if (hit != null && !matched.Contains(hit.Col.FieldName, StringComparer.OrdinalIgnoreCase))
            {
                matched.Add(hit.Col.FieldName);
            }
        }
        return matched;
    }

    private static string? FindColumnBySynonyms(
        IReadOnlyList<CustomDatasetColumnDto> columns,
        IReadOnlyList<string> synonyms,
        IReadOnlyList<string>? exclude = null)
    {
        var normalizedCols = columns.Select(c => new
        {
            c.FieldName,
            Orig = NormalizePersian(c.OriginalHeader),
            Label = NormalizePersian(c.PersianLabel),
            Field = NormalizePersian(c.FieldName)
        }).ToList();

        // Pass 1: exact match in priority order of synonyms
        foreach (var syn in synonyms)
        {
            var normSyn = NormalizePersian(syn);
            var exact = normalizedCols.FirstOrDefault(c =>
                c.Orig == normSyn || c.Label == normSyn || c.Field == normSyn);
            if (exact != null)
                return exact.FieldName;
        }

        // Pass 2: substring match respecting exclusions
        foreach (var syn in synonyms)
        {
            var normSyn = NormalizePersian(syn);
            var partial = normalizedCols.FirstOrDefault(c =>
            {
                var hay = $"{c.Orig} {c.Label}";
                if (!hay.Contains(normSyn, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (exclude != null && exclude.Any(ex => hay.Contains(NormalizePersian(ex), StringComparison.OrdinalIgnoreCase)))
                    return false;
                return true;
            });
            if (partial != null)
                return partial.FieldName;
        }

        return null;
    }
}
