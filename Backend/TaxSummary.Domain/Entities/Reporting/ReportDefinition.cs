using System.Linq;
using System.Text.RegularExpressions;
using TaxSummary.Domain.Enums;

namespace TaxSummary.Domain.Entities;

public class ReportDefinition
{
    public Guid Id { get; private set; }

    /// <summary>
    /// شناسه یکتای سیستمی گزارش (مانند: REP_PAYROLL_BUDGET_UTIL)
    /// </summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>
    /// عنوان فارسی رسمی گزارش
    /// </summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>
    /// شرح کاربردی و مخاطبان گزارش
    /// </summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>
    /// خاستگاه داده‌های گزارش (منابع انسانی، حقوق و دستمزد، استرداد مالیات، یا فرابخشی)
    /// </summary>
    public ReportDomainSource DomainSource { get; private set; }

    /// <summary>
    /// دسته‌بندی موضوعی گزارش (شاخص‌های مدیریتی، عملیاتی، مالی، انطباق و بازرسی)
    /// </summary>
    public ReportCategory Category { get; private set; }

    /// <summary>
    /// ساختار نمایشی گزارش (جدول جزئیات، ماتریس تجمیعی/پایوت، کارت شاخص)
    /// </summary>
    public ReportType Type { get; private set; }

    /// <summary>
    /// پیکربندی ستون‌ها، فیلترها و فرمول‌های محاسباتی در قالب JSON
    /// </summary>
    public string ConfigurationJson { get; private set; } = "{}";

    /// <summary>
    /// آیا گزارش از الگوهای استاندارد و غیرقابل حذف سامانه است؟
    /// </summary>
    public bool IsSystemReport { get; private set; }

    /// <summary>
    /// وضعیت فعال/غیرفعال بودن گزارش در پرتال
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// حداقل نقش لازم برای دسترسی به گزارش (مثلاً: Admin, Manager, Auditor)
    /// </summary>
    public string? RequiredRole { get; private set; }

    /// <summary>
    /// تاریخ و زمان انقضا و پایان مهلت اعتبار گزارش (TTL)
    /// </summary>
    public DateTime? ExpiresAt { get; private set; }

    public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value <= DateTime.UtcNow;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? LastDataRefreshedAt { get; private set; }
    public int? RefreshIntervalDays { get; private set; }
    public DateTime? FreshnessSnoozedUntil { get; private set; }
    public bool IsPinned { get; private set; }
    public DateTime? PinnedAt { get; private set; }
    public int? DisplayOrder { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public User? CreatedByUser { get; private set; }

    private ReportDefinition() { } // EF Core Constructor

    public static ReportDefinition Create(
        string code,
        string title,
        string description,
        ReportDomainSource source,
        ReportCategory category,
        ReportType type,
        string configurationJson,
        bool isSystemReport = false,
        string? requiredRole = null,
        Guid? createdByUserId = null,
        DateTime? expiresAt = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("کد سیستمی گزارش نمی‌تواند خالی باشد.", nameof(code));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان گزارش نمی‌تواند خالی باشد.", nameof(title));

        if (string.IsNullOrWhiteSpace(configurationJson))
            throw new ArgumentException("پیکربندی ستون‌های گزارش الزامی است.", nameof(configurationJson));

        var cleanCode = code.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(cleanCode, @"^[A-Z0-9_]{3,64}$"))
            throw new ArgumentException("کد گزارش باید صرفاً شامل حروف لاتین، ارقام و خط زیر باشد (۳ تا ۶۴ کاراکتر).", nameof(code));

        return new ReportDefinition
        {
            Id = Guid.NewGuid(),
            Code = cleanCode,
            Title = title.Trim(),
            Description = description?.Trim() ?? string.Empty,
            DomainSource = source,
            Category = category,
            Type = type,
            ConfigurationJson = configurationJson.Trim(),
            IsSystemReport = isSystemReport,
            IsActive = true,
            RequiredRole = string.IsNullOrWhiteSpace(requiredRole) ? null : requiredRole.Trim(),
            CreatedAt = DateTime.UtcNow,
            LastDataRefreshedAt = DateTime.UtcNow,
            CreatedByUserId = createdByUserId,
            ExpiresAt = expiresAt
        };
    }

    public void Update(string title, string description, string configurationJson, string? requiredRole, DateTime? expiresAt = null, ReportDomainSource? newSource = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان گزارش نمی‌تواند خالی باشد.", nameof(title));

        if (string.IsNullOrWhiteSpace(configurationJson))
            throw new ArgumentException("پیکربندی ستون‌های گزارش الزامی است.", nameof(configurationJson));

        Title = title.Trim();
        Description = description?.Trim() ?? string.Empty;
        ConfigurationJson = configurationJson.Trim();
        RequiredRole = string.IsNullOrWhiteSpace(requiredRole) ? null : requiredRole.Trim();
        ExpiresAt = expiresAt;
        if (newSource.HasValue)
        {
            DomainSource = newSource.Value;
        }
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateDomainSource(ReportDomainSource newSource)
    {
        DomainSource = newSource;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetExpiration(DateTime? expiresAt)
    {
        ExpiresAt = expiresAt;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ArchiveIfExpired()
    {
        if (IsExpired && IsActive)
        {
            IsActive = false;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public void SetActive(bool isActive, bool byAdmin = false)
    {
        // Guard: Prevent non-admin deactivating mission-critical system reports
        if (!isActive && IsSystemReport && !byAdmin)
            throw new InvalidOperationException("امکان غیرفعال‌سازی گزارش‌های پایه سیستمی وجود ندارد.");

        IsActive = isActive;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetPinned(bool isPinned, bool byAdmin = false)
    {
        if (!byAdmin)
            throw new InvalidOperationException("تنها مدیر ارشد سامانه مجاز به سنجاق کردن یا لغو سنجاق گزارش‌ها می‌باشد.");

        IsPinned = isPinned;
        PinnedAt = isPinned ? DateTime.UtcNow : null;
        DisplayOrder = null;
    }

    public void SetDisplayOrder(int? displayOrder, bool byAdmin = false)
    {
        if (!byAdmin)
            throw new InvalidOperationException("تنها مدیر ارشد سامانه مجاز به تغییر ترتیب نمایش گزارش‌ها می‌باشد.");

        if (displayOrder.HasValue && displayOrder.Value < 1)
            throw new ArgumentOutOfRangeException(nameof(displayOrder), "شماره ترتیب نمایش باید بزرگتر یا مساوی ۱ باشد.");

        DisplayOrder = displayOrder;
    }

    public void SyncSeedDefinition(string title, string description, string configurationJson, string? requiredRole)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان گزارش نمی‌تواند خالی باشد.", nameof(title));

        if (string.IsNullOrWhiteSpace(configurationJson))
            throw new ArgumentException("پیکربندی ستون‌های گزارش الزامی است.", nameof(configurationJson));

        Title = title.Trim();
        Description = description?.Trim() ?? string.Empty;
        ConfigurationJson = configurationJson.Trim();
        RequiredRole = string.IsNullOrWhiteSpace(requiredRole) ? null : requiredRole.Trim();
    }

    public bool IsRoleAllowed(string? role)
    {
        if (string.IsNullOrWhiteSpace(RequiredRole))
            return true; // No restriction: accessible to all with catalog access

        if (string.IsNullOrWhiteSpace(role))
            return false;

        if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            return true;

        var roles = RequiredRole.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return roles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
    }

    public void UpdateRequiredRole(string? requiredRole)
    {
        RequiredRole = string.IsNullOrWhiteSpace(requiredRole) ? null : requiredRole.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkDataRefreshed(DateTime? utcNow = null)
    {
        var stamp = utcNow ?? DateTime.UtcNow;
        LastDataRefreshedAt = stamp;
        FreshnessSnoozedUntil = null;
        UpdatedAt = stamp;
    }

    public void UpdateFreshnessSettings(int? refreshIntervalDays, DateTime? snoozedUntil)
    {
        if (refreshIntervalDays.HasValue && refreshIntervalDays.Value < 0)
            throw new ArgumentOutOfRangeException(nameof(refreshIntervalDays), "دوره بروزرسانی نمی‌تواند منفی باشد.");

        RefreshIntervalDays = refreshIntervalDays;
        FreshnessSnoozedUntil = snoozedUntil;
        UpdatedAt = DateTime.UtcNow;
    }
}
