using TaxSummary.Application.DTOs.Branding;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Application.Services.Reporting;

/// <summary>
/// Evaluates report data freshness and TTL expiration risk using per-report overrides
/// and global policy defaults.
/// </summary>
public static class ReportFreshnessEvaluator
{
    public static ReportFreshnessStatusDto Evaluate(
        ReportDefinition report,
        string sourceKind,
        ReportFreshnessPolicyDto policy,
        DateTime? utcNow = null)
    {
        var now = utcNow ?? DateTime.UtcNow;
        var referenceUtc = DateTime.SpecifyKind(
            report.LastDataRefreshedAt ?? report.UpdatedAt ?? report.CreatedAt,
            DateTimeKind.Utc);

        DateTime? lastRefreshedUtc = report.LastDataRefreshedAt.HasValue
            ? DateTime.SpecifyKind(report.LastDataRefreshedAt.Value, DateTimeKind.Utc)
            : null;

        DateTime? snoozedUntilUtc = report.FreshnessSnoozedUntil.HasValue
            ? DateTime.SpecifyKind(report.FreshnessSnoozedUntil.Value, DateTimeKind.Utc)
            : null;

        var ageDays = Math.Max(0, (int)Math.Floor((now - referenceUtc).TotalDays));

        var effectiveInterval = report.RefreshIntervalDays ?? sourceKind switch
        {
            "Excel" => policy.ExcelDefaultIntervalDays,
            "SqlServer" => policy.SqlServerDefaultIntervalDays,
            _ => policy.SystemDefaultIntervalDays
        };
        if (effectiveInterval < 0) effectiveInterval = 0;

        int? daysUntilStale = effectiveInterval > 0 ? effectiveInterval - ageDays : null;

        int? daysUntilExpiry = null;
        if (report.ExpiresAt.HasValue)
        {
            var expiresUtc = DateTime.SpecifyKind(report.ExpiresAt.Value, DateTimeKind.Utc);
            daysUntilExpiry = (int)Math.Ceiling((expiresUtc - now).TotalDays);
        }

        var isSnoozed = snoozedUntilUtc.HasValue && snoozedUntilUtc.Value > now;
        var reasons = new List<string>();
        var recommendedActions = new List<string>();

        if (!report.IsActive)
        {
            return new ReportFreshnessStatusDto
            {
                Level = "healthy",
                EffectiveReferenceDate = referenceUtc,
                LastDataRefreshedAt = lastRefreshedUtc,
                RefreshIntervalDays = report.RefreshIntervalDays,
                EffectiveIntervalDays = effectiveInterval,
                AgeDays = ageDays,
                DaysUntilStale = daysUntilStale,
                DaysUntilExpiry = daysUntilExpiry,
                FreshnessSnoozedUntil = snoozedUntilUtc,
                IsSnoozed = false,
                NeedsAttention = false,
                Reasons = reasons,
                RecommendedActions = recommendedActions
            };
        }

        var monitoringEnabled = policy.Enabled;
        var ttlUrgent = daysUntilExpiry.HasValue && daysUntilExpiry.Value <= Math.Max(0, policy.TtlWarningLeadDays);
        var ageStale = monitoringEnabled && effectiveInterval > 0 && ageDays >= effectiveInterval;
        var ageDueSoon = monitoringEnabled && effectiveInterval > 0 && !ageStale &&
                         daysUntilStale.HasValue && daysUntilStale.Value <= Math.Max(0, policy.WarningLeadDays);

        if (ageStale)
        {
            reasons.Add($"{ageDays} روز از آخرین بروزرسانی گذشته (آستانه مجاز: {effectiveInterval} روز)");
        }
        else if (ageDueSoon && daysUntilStale.HasValue)
        {
            reasons.Add(daysUntilStale.Value == 0
                ? $"امروز موعد بروزرسانی دوره‌ای ({effectiveInterval} روزه) می‌رسد"
                : $"{daysUntilStale.Value} روز تا موعد بروزرسانی دوره‌ای باقی مانده است");
        }

        if (ttlUrgent && daysUntilExpiry.HasValue)
        {
            if (daysUntilExpiry.Value <= 0)
            {
                reasons.Add("مهلت اعتبار نمایش گزارش به پایان رسیده است");
            }
            else if (daysUntilExpiry.Value == 1)
            {
                reasons.Add("کمتر از ۱ روز تا انقضا و بایگانی خودکار باقی مانده است");
            }
            else
            {
                reasons.Add($"{daysUntilExpiry.Value} روز تا انقضا و بایگانی خودکار باقی مانده است");
            }
        }

        string level;
        if (isSnoozed)
        {
            level = "snoozed";
        }
        else if ((ageStale && ttlUrgent) ||
                 (daysUntilExpiry.HasValue && daysUntilExpiry.Value <= 1) ||
                 (ageStale && effectiveInterval > 0 && ageDays >= effectiveInterval * 2))
        {
            level = "critical";
        }
        else if (ageStale)
        {
            level = "stale";
        }
        else if (ttlUrgent)
        {
            level = "expiring_soon";
        }
        else if (ageDueSoon)
        {
            level = "due_soon";
        }
        else if (effectiveInterval == 0 && !report.ExpiresAt.HasValue)
        {
            level = "exempt";
        }
        else
        {
            level = "healthy";
        }

        var needsAttention = !isSnoozed && level is "critical" or "stale" or "expiring_soon" or "due_soon";

        if (needsAttention)
        {
            if (sourceKind == "Excel")
            {
                recommendedActions.Add("replace_excel");
                recommendedActions.Add("append_excel");
            }
            else if (sourceKind == "SqlServer")
            {
                recommendedActions.Add("sync_schema");
                recommendedActions.Add("mark_refreshed");
            }
            else
            {
                recommendedActions.Add("mark_refreshed");
            }

            if (ttlUrgent)
            {
                recommendedActions.Add("extend_ttl");
            }
        }

        return new ReportFreshnessStatusDto
        {
            Level = level,
            EffectiveReferenceDate = referenceUtc,
            LastDataRefreshedAt = lastRefreshedUtc,
            RefreshIntervalDays = report.RefreshIntervalDays,
            EffectiveIntervalDays = effectiveInterval,
            AgeDays = ageDays,
            DaysUntilStale = daysUntilStale,
            DaysUntilExpiry = daysUntilExpiry,
            FreshnessSnoozedUntil = snoozedUntilUtc,
            IsSnoozed = isSnoozed,
            NeedsAttention = needsAttention,
            Reasons = reasons,
            RecommendedActions = recommendedActions
        };
    }

    public static int GetSeverityRank(string? level) => level switch
    {
        "critical" => 0,
        "stale" => 1,
        "expiring_soon" => 2,
        "due_soon" => 3,
        "snoozed" => 4,
        "healthy" => 5,
        "exempt" => 6,
        _ => 7
    };
}
