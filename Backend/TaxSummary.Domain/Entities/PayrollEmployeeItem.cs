namespace TaxSummary.Domain.Entities;

/// <summary>
/// Represents an individual employee record within a department payroll entry
/// </summary>
public class PayrollEmployeeItem
{
    public Guid Id { get; private set; }
    public Guid DepartmentEntryId { get; private set; }
    public string PersonnelNumber { get; private set; } = string.Empty;
    public string EmployeeName { get; private set; } = string.Empty;

    // Overtime
    public double? InitialOvertimeRate { get; private set; }
    public double? AdjustedOvertimeRate { get; private set; }
    public double? BaseOvertimeAmount { get; private set; }
    public long? CalculatedOvertimeAmount { get; private set; }

    // Welfare
    public double? InitialWelfareRate { get; private set; }
    public double? AdjustedWelfareRate { get; private set; }
    public double? BaseWelfareAmount { get; private set; }
    public long? CalculatedWelfareAmount { get; private set; }

    // Bonus (Half percent)
    public double? BaseBonusAmount { get; private set; }
    public double? AdjustedBonusAmount { get; private set; }

    // Position & Limit classifications
    public bool IsLaborPosition { get; private set; }
    public string PositionTier { get; private set; } = Domain.Entities.PositionTier.OtherStaff;
    public string? PositionTitle { get; private set; }
    public double? MaxOvertimeLimit { get; private set; }
    public double? MaxBonusLimit { get; private set; }

    public string? OfficerNotes { get; private set; }
    public bool IsExcluded { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    // Navigation property
    public PayrollDepartmentEntry? DepartmentEntry { get; private set; }

    private PayrollEmployeeItem() { }

    public static PayrollEmployeeItem Create(
        Guid departmentEntryId,
        string personnelNumber,
        string employeeName,
        double? initialOvertimeRate = null,
        double? initialWelfareRate = null,
        double? baseOvertimeAmount = null,
        double? baseWelfareAmount = null,
        double? baseBonusAmount = null,
        long? calculatedOvertimeAmount = null,
        long? calculatedWelfareAmount = null,
        bool isLaborPosition = false,
        string? positionTier = null,
        double? maxOvertimeLimit = null,
        double? maxBonusLimit = null,
        string? positionTitle = null)
    {
        if (string.IsNullOrWhiteSpace(personnelNumber))
            throw new ArgumentException("شماره کارمند نمی‌تواند خالی باشد", nameof(personnelNumber));

        var now = DateTime.UtcNow;
        var resolvedTier = string.IsNullOrWhiteSpace(positionTier)
            ? Domain.Entities.PositionTier.OtherStaff
            : positionTier.Trim();

        var resolvedOvertimeLimit = maxOvertimeLimit ?? (isLaborPosition
            ? PayrollBusinessRules.MaxOvertimeHoursLabor
            : PayrollBusinessRules.MaxOvertimeHoursStandard);

        return new PayrollEmployeeItem
        {
            Id = Guid.NewGuid(),
            DepartmentEntryId = departmentEntryId,
            PersonnelNumber = personnelNumber.Trim(),
            EmployeeName = employeeName?.Trim() ?? string.Empty,
            InitialOvertimeRate = initialOvertimeRate,
            AdjustedOvertimeRate = null, // empty by default as requested
            InitialWelfareRate = initialWelfareRate,
            AdjustedWelfareRate = null,   // empty by default as requested
            BaseOvertimeAmount = baseOvertimeAmount,
            BaseWelfareAmount = baseWelfareAmount,
            BaseBonusAmount = baseBonusAmount,
            AdjustedBonusAmount = null,     // empty by default
            CalculatedOvertimeAmount = calculatedOvertimeAmount ?? 0,
            CalculatedWelfareAmount = calculatedWelfareAmount ?? 0,
            IsLaborPosition = isLaborPosition,
            PositionTier = resolvedTier,
            PositionTitle = positionTitle?.Trim(),
            MaxOvertimeLimit = resolvedOvertimeLimit,
            MaxBonusLimit = maxBonusLimit,
            IsExcluded = false,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void UpdateAdjustments(
        double? adjustedOvertimeRate,
        double? adjustedWelfareRate,
        string? officerNotes,
        bool isExcluded,
        bool isRatedProcess,
        double? adjustedBonusAmount = null,
        PayrollValidationRules? rules = null)
    {
        var maxWelfare = rules?.MaxWelfarePercentage ?? PayrollBusinessRules.MaxWelfarePercentage;
        var maxOtStandard = rules?.MaxOvertimeHoursStandard ?? PayrollBusinessRules.MaxOvertimeHoursStandard;
        var maxOtLabor = rules?.MaxOvertimeHoursLabor ?? PayrollBusinessRules.MaxOvertimeHoursLabor;

        // 1. Validation for Welfare Rate
        if (adjustedWelfareRate.HasValue)
        {
            if (adjustedWelfareRate.Value < 0 || adjustedWelfareRate.Value > maxWelfare)
            {
                throw new ArgumentException(
                    $"حداکثر درصد رفاهی مجاز {maxWelfare}٪ می‌باشد. مقدار وارد شده: {adjustedWelfareRate.Value}٪",
                    nameof(adjustedWelfareRate));
            }

            if (rules?.EnableMinWelfareThreshold == true &&
                adjustedWelfareRate.Value > 0 &&
                adjustedWelfareRate.Value < rules.MinWelfarePercentageThreshold)
            {
                throw new ArgumentException(
                    $"درصد رفاهی نمی‌تواند بین ۱ تا {rules.MinWelfarePercentageThreshold - 1} باشد. مقدار مجاز صفر یا حداقل {rules.MinWelfarePercentageThreshold}٪ می‌باشد. مقدار وارد شده: {adjustedWelfareRate.Value}٪",
                    nameof(adjustedWelfareRate));
            }
        }

        // 2. Validation for Overtime
        if (adjustedOvertimeRate.HasValue)
        {
            var maxAllowedOvertime = IsLaborPosition ? maxOtLabor : maxOtStandard;
            if (rules == null && MaxOvertimeLimit.HasValue)
            {
                maxAllowedOvertime = MaxOvertimeLimit.Value;
            }

            if (adjustedOvertimeRate.Value < 0 || adjustedOvertimeRate.Value > maxAllowedOvertime)
            {
                var roleLabel = IsLaborPosition ? "مشاغل کارگری" : "سایر کارکنان";
                throw new ArgumentException(
                    $"حداکثر سقف ساعت اضافه کار برای {roleLabel} {maxAllowedOvertime} ساعت می‌باشد. مقدار وارد شده: {adjustedOvertimeRate.Value}",
                    nameof(adjustedOvertimeRate));
            }

            if (rules?.RequireIntegerOvertime == true &&
                Math.Abs(adjustedOvertimeRate.Value - Math.Truncate(adjustedOvertimeRate.Value)) > 1e-9)
            {
                throw new ArgumentException(
                    $"ساعت اضافه کار باید عدد صحیح باشد. مقدار وارد شده: {adjustedOvertimeRate.Value}",
                    nameof(adjustedOvertimeRate));
            }

            if (rules?.EnableMinOvertimeThreshold == true &&
                adjustedOvertimeRate.Value > 0 &&
                adjustedOvertimeRate.Value < rules.MinOvertimeHoursThreshold)
            {
                throw new ArgumentException(
                    $"ساعت اضافه کار نمی‌تواند بین ۱ تا {rules.MinOvertimeHoursThreshold - 1} باشد. مقدار مجاز صفر یا حداقل {rules.MinOvertimeHoursThreshold} ساعت می‌باشد. مقدار وارد شده: {adjustedOvertimeRate.Value}",
                    nameof(adjustedOvertimeRate));
            }
        }

        // 3. Validation for Bonus (Half-Percent)
        if (adjustedBonusAmount.HasValue && MaxBonusLimit.HasValue && adjustedBonusAmount.Value > MaxBonusLimit.Value)
        {
            var tierName = Domain.Entities.PositionTier.GetDisplayName(PositionTier);
            throw new ArgumentException(
                $"مبلغ پاداش برای سمت «{tierName}» نمی‌تواند بیش از سقف مجاز تعیین شده ({MaxBonusLimit.Value:N0} ریال) باشد.",
                nameof(adjustedBonusAmount));
        }

        AdjustedOvertimeRate = adjustedOvertimeRate;
        AdjustedWelfareRate = adjustedWelfareRate;
        if (adjustedBonusAmount.HasValue)
        {
            AdjustedBonusAmount = adjustedBonusAmount;
        }
        OfficerNotes = officerNotes?.Trim();
        IsExcluded = isExcluded;

        if (isExcluded)
        {
            AdjustedOvertimeRate = 0;
            AdjustedWelfareRate = 0;
            if (adjustedBonusAmount.HasValue || AdjustedBonusAmount.HasValue)
            {
                AdjustedBonusAmount = 0;
            }
            CalculatedOvertimeAmount = 0;
            CalculatedWelfareAmount = 0;
        }
        else if (isRatedProcess)
        {
            if (AdjustedOvertimeRate.HasValue && AdjustedOvertimeRate.Value > 0)
            {
                var hourlyRate = (BaseOvertimeAmount.HasValue && BaseOvertimeAmount.Value > 1000)
                    ? BaseOvertimeAmount.Value
                    : (InitialOvertimeRate.HasValue && InitialOvertimeRate.Value > 1000 ? InitialOvertimeRate.Value : (BaseOvertimeAmount ?? InitialOvertimeRate ?? 0));

                CalculatedOvertimeAmount = (long)Math.Ceiling(hourlyRate * AdjustedOvertimeRate.Value);
            }
            else
            {
                CalculatedOvertimeAmount = 0;
            }

            if (AdjustedWelfareRate.HasValue && AdjustedWelfareRate.Value > 0)
            {
                var baseWelfare = (BaseWelfareAmount.HasValue && BaseWelfareAmount.Value > 1000)
                    ? BaseWelfareAmount.Value
                    : (InitialWelfareRate.HasValue && InitialWelfareRate.Value > 1000 ? InitialWelfareRate.Value : (BaseWelfareAmount ?? InitialWelfareRate ?? 0));

                CalculatedWelfareAmount = (long)Math.Ceiling(baseWelfare * AdjustedWelfareRate.Value / 100.0);
            }
            else
            {
                CalculatedWelfareAmount = 0;
            }
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void ScaleAmounts(double overtimeFactor, double welfareFactor, bool isRatedProcess)
    {
        if (IsExcluded) return;

        if (overtimeFactor > 0)
        {
            if (CalculatedOvertimeAmount.HasValue)
            {
                CalculatedOvertimeAmount = (long)Math.Round(CalculatedOvertimeAmount.Value * overtimeFactor);
            }
            if (BaseOvertimeAmount.HasValue)
            {
                BaseOvertimeAmount = Math.Round(BaseOvertimeAmount.Value * overtimeFactor, 2);
            }
        }

        if (welfareFactor > 0)
        {
            if (CalculatedWelfareAmount.HasValue)
            {
                CalculatedWelfareAmount = (long)Math.Round(CalculatedWelfareAmount.Value * welfareFactor);
            }
            if (BaseWelfareAmount.HasValue)
            {
                BaseWelfareAmount = Math.Round(BaseWelfareAmount.Value * welfareFactor, 2);
            }
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void DirectSetAmounts(long? calculatedOvertime, long? calculatedWelfare, double? baseOvertime, double? baseWelfare)
    {
        if (calculatedOvertime.HasValue) CalculatedOvertimeAmount = calculatedOvertime.Value;
        if (calculatedWelfare.HasValue) CalculatedWelfareAmount = calculatedWelfare.Value;
        if (baseOvertime.HasValue) BaseOvertimeAmount = baseOvertime.Value;
        if (baseWelfare.HasValue) BaseWelfareAmount = baseWelfare.Value;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Gets the effective overtime amount in Rials. If the officer entered an adjusted rate, returns CalculatedOvertimeAmount;
    /// otherwise returns the base estimated overtime amount according to manager coefficients and base hourly rate.
    /// </summary>
    public long GetEffectiveOvertimeAmount()
    {
        if (IsExcluded) return 0;

        if (AdjustedOvertimeRate.HasValue)
        {
            return CalculatedOvertimeAmount ?? 0;
        }

        var hourlyRate = (BaseOvertimeAmount.HasValue && BaseOvertimeAmount.Value > 1000)
            ? BaseOvertimeAmount.Value
            : (InitialOvertimeRate.HasValue && InitialOvertimeRate.Value > 1000 ? InitialOvertimeRate.Value : (BaseOvertimeAmount ?? InitialOvertimeRate ?? 0));

        var baseHours = (BaseOvertimeAmount.HasValue && BaseOvertimeAmount.Value <= 1000)
            ? BaseOvertimeAmount.Value
            : (InitialOvertimeRate.HasValue && InitialOvertimeRate.Value <= 1000 ? InitialOvertimeRate.Value : 0);

        if (hourlyRate > 0 && baseHours > 0)
        {
            return (long)Math.Ceiling(hourlyRate * baseHours);
        }

        return (long)Math.Ceiling(hourlyRate > 1000 ? hourlyRate : 0);
    }

    /// <summary>
    /// Gets the effective welfare amount in Rials. If the officer entered an adjusted rate, returns CalculatedWelfareAmount;
    /// otherwise returns the base estimated welfare amount according to manager coefficients and base welfare salary.
    /// </summary>
    public long GetEffectiveWelfareAmount()
    {
        if (IsExcluded) return 0;

        if (AdjustedWelfareRate.HasValue)
        {
            return CalculatedWelfareAmount ?? 0;
        }

        var baseWelfareSalary = (BaseWelfareAmount.HasValue && BaseWelfareAmount.Value > 1000)
            ? BaseWelfareAmount.Value
            : (InitialWelfareRate.HasValue && InitialWelfareRate.Value > 1000 ? InitialWelfareRate.Value : (BaseWelfareAmount ?? InitialWelfareRate ?? 0));

        var baseWelfarePercent = (BaseWelfareAmount.HasValue && BaseWelfareAmount.Value <= 1000)
            ? BaseWelfareAmount.Value
            : (InitialWelfareRate.HasValue && InitialWelfareRate.Value <= 1000 ? InitialWelfareRate.Value : 0);

        if (baseWelfareSalary > 0 && baseWelfarePercent > 0)
        {
            return (long)Math.Ceiling(baseWelfareSalary * baseWelfarePercent / 100.0);
        }

        return (long)Math.Ceiling(baseWelfareSalary > 1000 ? baseWelfareSalary : 0);
    }
}

