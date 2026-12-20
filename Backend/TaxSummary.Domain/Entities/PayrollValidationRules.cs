namespace TaxSummary.Domain.Entities;

/// <summary>
/// Admin-configurable validation rules for payroll department inputs (overtime hours & welfare percentage).
/// تنظیمات پویای قوانین و محدودیت‌های اعتبارسنجی حقوق، اضافه کار و رفاهی
/// </summary>
public class PayrollValidationRules
{
    public Guid Id { get; private set; }

    public double MaxOvertimeHoursStandard { get; private set; } = PayrollBusinessRules.MaxOvertimeHoursStandard;
    public double MaxOvertimeHoursLabor { get; private set; } = PayrollBusinessRules.MaxOvertimeHoursLabor;
    public bool EnableMinOvertimeThreshold { get; private set; }
    public double MinOvertimeHoursThreshold { get; private set; } = 30.0;
    public bool RequireIntegerOvertime { get; private set; }

    public double MaxWelfarePercentage { get; private set; } = PayrollBusinessRules.MaxWelfarePercentage;
    public bool EnableMinWelfareThreshold { get; private set; }
    public double MinWelfarePercentageThreshold { get; private set; } = 30.0;

    public Guid? UpdatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private PayrollValidationRules() { }

    public static PayrollValidationRules CreateDefault()
    {
        var now = DateTime.UtcNow;
        return new PayrollValidationRules
        {
            Id = Guid.NewGuid(),
            MaxOvertimeHoursStandard = PayrollBusinessRules.MaxOvertimeHoursStandard,
            MaxOvertimeHoursLabor = PayrollBusinessRules.MaxOvertimeHoursLabor,
            EnableMinOvertimeThreshold = false,
            MinOvertimeHoursThreshold = 30.0,
            RequireIntegerOvertime = false,
            MaxWelfarePercentage = PayrollBusinessRules.MaxWelfarePercentage,
            EnableMinWelfareThreshold = false,
            MinWelfarePercentageThreshold = 30.0,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        double maxOvertimeHoursStandard,
        double maxOvertimeHoursLabor,
        bool enableMinOvertimeThreshold,
        double minOvertimeHoursThreshold,
        bool requireIntegerOvertime,
        double maxWelfarePercentage,
        bool enableMinWelfareThreshold,
        double minWelfarePercentageThreshold,
        Guid? updatedByUserId = null)
    {
        if (maxOvertimeHoursStandard <= 0)
            throw new ArgumentException("حداکثر سقف ساعت اضافه کار سایر کارکنان باید بزرگتر از صفر باشد.");
        if (maxOvertimeHoursLabor <= 0)
            throw new ArgumentException("حداکثر سقف ساعت اضافه کار مشاغل کارگری باید بزرگتر از صفر باشد.");
        if (maxWelfarePercentage <= 0 || maxWelfarePercentage > 100)
            throw new ArgumentException("حداکثر درصد رفاهی مجاز باید بین ۱ تا ۱۰۰ باشد.");

        if (enableMinOvertimeThreshold)
        {
            var minCap = Math.Min(maxOvertimeHoursStandard, maxOvertimeHoursLabor);
            if (minOvertimeHoursThreshold <= 0 || minOvertimeHoursThreshold > minCap)
                throw new ArgumentException($"حداقل آستانه غیرصفر اضافه کار باید بین ۱ تا {minCap} ساعت باشد.");
        }

        if (enableMinWelfareThreshold)
        {
            if (minWelfarePercentageThreshold <= 0 || minWelfarePercentageThreshold > maxWelfarePercentage)
                throw new ArgumentException($"حداقل آستانه غیرصفر رفاهی باید بین ۱ تا {maxWelfarePercentage} درصد باشد.");
        }

        MaxOvertimeHoursStandard = maxOvertimeHoursStandard;
        MaxOvertimeHoursLabor = maxOvertimeHoursLabor;
        EnableMinOvertimeThreshold = enableMinOvertimeThreshold;
        MinOvertimeHoursThreshold = minOvertimeHoursThreshold;
        RequireIntegerOvertime = requireIntegerOvertime;

        MaxWelfarePercentage = maxWelfarePercentage;
        EnableMinWelfareThreshold = enableMinWelfareThreshold;
        MinWelfarePercentageThreshold = minWelfarePercentageThreshold;

        UpdatedByUserId = updatedByUserId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ResetToDefaults(Guid? updatedByUserId = null)
    {
        MaxOvertimeHoursStandard = PayrollBusinessRules.MaxOvertimeHoursStandard;
        MaxOvertimeHoursLabor = PayrollBusinessRules.MaxOvertimeHoursLabor;
        EnableMinOvertimeThreshold = false;
        MinOvertimeHoursThreshold = 30.0;
        RequireIntegerOvertime = false;
        MaxWelfarePercentage = PayrollBusinessRules.MaxWelfarePercentage;
        EnableMinWelfareThreshold = false;
        MinWelfarePercentageThreshold = 30.0;
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = DateTime.UtcNow;
    }
}
