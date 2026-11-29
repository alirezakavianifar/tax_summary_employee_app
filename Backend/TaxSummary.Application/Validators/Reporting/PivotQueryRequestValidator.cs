using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Application.Validators.Reporting;

public class PivotQueryRequestValidator : AbstractValidator<PivotQueryRequestDto>
{
    private static readonly HashSet<string> AllowedAggregations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Count", "CountDistinct", "Sum", "Average", "Min", "Max"
    };

    private static readonly HashSet<string> AllowedShowAs = new(StringComparer.OrdinalIgnoreCase)
    {
        "Value", "PercentOfGrandTotal", "PercentOfRowTotal", "PercentOfColumnTotal"
    };

    private static readonly HashSet<string> AllowedGranularities = new(StringComparer.OrdinalIgnoreCase)
    {
        "exact", "year", "yearMonth"
    };

    private static readonly HashSet<string> AllowedSortDirections = new(StringComparer.OrdinalIgnoreCase)
    {
        "asc", "desc", "metric_desc", "metric_asc"
    };

    private static readonly HashSet<string> AllowedPostSortTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        "RowDimension", "RowTotal", "Cell"
    };

    private static readonly HashSet<string> AllowedPostSortDirections = new(StringComparer.OrdinalIgnoreCase)
    {
        "asc", "desc"
    };

    public PivotQueryRequestValidator()
    {
        RuleFor(x => x.RowFields)
            .Must(r => r == null || r.Count <= 3)
            .WithMessage("حداکثر ۳ فیلد در ناحیه سطرها قابل انتخاب است.");

        RuleFor(x => x.ColumnFields)
            .Must(c => c == null || c.Count <= 2)
            .WithMessage("حداکثر ۲ فیلد در ناحیه ستون‌ها قابل انتخاب است.");

        RuleFor(x => x)
            .Must(x => (x.RowFields?.Count ?? 0) + (x.ColumnFields?.Count ?? 0) >= 1)
            .WithMessage("لطفاً حداقل یک فیلد در بخش سطرها یا ستون‌ها قرار دهید.");

        RuleFor(x => x)
            .Must(NoOverlappingRowAndColumnFields)
            .WithMessage("یک فیلد نمی‌تواند هم‌زمان در سطرها و ستون‌ها قرار بگیرد.");

        RuleFor(x => x.ValueFields)
            .NotEmpty().WithMessage("حداقل یک مقدار (Measure) برای محاسبه جدول محوری الزامی است.")
            .Must(v => v.Count <= 4).WithMessage("حداکثر ۴ مقدار به صورت هم‌زمان قابل محاسبه است.");

        RuleFor(x => x.MaxRowGroups)
            .InclusiveBetween(1, 2000)
            .WithMessage("حداکثر گروه‌های سطری باید بین ۱ تا ۲۰۰۰ باشد.");

        RuleFor(x => x.MaxColumnBuckets)
            .InclusiveBetween(1, 60)
            .WithMessage("حداکثر دسته‌های ستونی باید بین ۱ تا ۶۰ باشد.");

        RuleForEach(x => x.RowFields).ChildRules(dim =>
        {
            dim.RuleFor(d => d.FieldName)
                .NotEmpty().WithMessage("نام فیلد سطر الزامی است.");
            dim.RuleFor(d => d.DateGranularity)
                .Must(g => string.IsNullOrWhiteSpace(g) || AllowedGranularities.Contains(g))
                .WithMessage("سطح تجمیع تاریخ نامعتبر است.");
            dim.RuleFor(d => d.SortDirection)
                .Must(s => string.IsNullOrWhiteSpace(s) || AllowedSortDirections.Contains(s))
                .WithMessage("جهت مرتب‌سازی نامعتبر است.");
        });

        RuleForEach(x => x.ColumnFields).ChildRules(dim =>
        {
            dim.RuleFor(d => d.FieldName)
                .NotEmpty().WithMessage("نام فیلد ستون الزامی است.");
            dim.RuleFor(d => d.DateGranularity)
                .Must(g => string.IsNullOrWhiteSpace(g) || AllowedGranularities.Contains(g))
                .WithMessage("سطح تجمیع تاریخ نامعتبر است.");
            dim.RuleFor(d => d.SortDirection)
                .Must(s => string.IsNullOrWhiteSpace(s) || AllowedSortDirections.Contains(s))
                .WithMessage("جهت مرتب‌سازی نامعتبر است.");
        });

        RuleForEach(x => x.ValueFields).ChildRules(val =>
        {
            val.RuleFor(v => v.FieldName)
                .NotEmpty().WithMessage("نام فیلد مقدار الزامی است.");
            val.RuleFor(v => v.Aggregation)
                .Must(a => !string.IsNullOrWhiteSpace(a) && AllowedAggregations.Contains(a))
                .WithMessage("نوع محاسبه تجمعی نامعتبر است.");
            val.RuleFor(v => v.ShowAs)
                .Must(s => string.IsNullOrWhiteSpace(s) || AllowedShowAs.Contains(s))
                .WithMessage("حالت نمایش مقدار نامعتبر است.");
        });

        RuleForEach(x => x.PivotFilters).ChildRules(flt =>
        {
            flt.RuleFor(f => f.FieldName)
                .NotEmpty().WithMessage("نام فیلد فیلتر الزامی است.");
        });

        When(x => x.SortBy != null, () =>
        {
            RuleFor(x => x.SortBy!.TargetType)
                .Must(t => !string.IsNullOrWhiteSpace(t) && AllowedPostSortTargets.Contains(t))
                .WithMessage("نوع ستون مرتب‌سازی نامعتبر است.");

            RuleFor(x => x.SortBy!.Direction)
                .Must(d => !string.IsNullOrWhiteSpace(d) && AllowedPostSortDirections.Contains(d))
                .WithMessage("جهت مرتب‌سازی ستون باید صعودی (asc) یا نزولی (desc) باشد.");

            When(x => string.Equals(x.SortBy!.TargetType, "Cell", StringComparison.OrdinalIgnoreCase), () =>
            {
                RuleFor(x => x.SortBy!.BucketKey)
                    .NotEmpty().WithMessage("شناسه ستون ماتریس جهت مرتب‌سازی الزامی است.");
                RuleFor(x => x.SortBy!.MeasureKey)
                    .NotEmpty().WithMessage("شناسه شاخص جهت مرتب‌سازی الزامی است.");
            });

            When(x => string.Equals(x.SortBy!.TargetType, "RowTotal", StringComparison.OrdinalIgnoreCase), () =>
            {
                RuleFor(x => x.SortBy!.MeasureKey)
                    .NotEmpty().WithMessage("شناسه شاخص جمع سطر جهت مرتب‌سازی الزامی است.");
            });
        });
    }

    private static bool NoOverlappingRowAndColumnFields(PivotQueryRequestDto req)
    {
        var rowNames = (req.RowFields ?? new List<PivotDimensionSpecDto>())
            .Select(r => $"{r.FieldName}::{r.DateGranularity ?? "exact"}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var col in req.ColumnFields ?? new List<PivotDimensionSpecDto>())
        {
            if (rowNames.Contains($"{col.FieldName}::{col.DateGranularity ?? "exact"}"))
                return false;
        }
        return true;
    }
}

public class PivotFieldValuesRequestValidator : AbstractValidator<PivotFieldValuesRequestDto>
{
    public PivotFieldValuesRequestValidator()
    {
        RuleFor(x => x.FieldName)
            .NotEmpty().WithMessage("نام فیلد برای دریافت مقادیر یکتا الزامی است.");

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 500)
            .WithMessage("تعداد مقادیر یکتا باید بین ۱ تا ۵۰۰ باشد.");
    }
}
