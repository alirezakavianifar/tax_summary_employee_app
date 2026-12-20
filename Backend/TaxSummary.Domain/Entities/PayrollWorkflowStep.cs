namespace TaxSummary.Domain.Entities;

/// <summary>
/// Represents a configurable role/tier step in the bottom-up payroll department approval workflow.
/// پیکربندی مراحل تایید و درخت نقش‌ها در گردش کار لیست حقوق و اضافه کار ادارات
/// </summary>
public class PayrollWorkflowStep
{
    public Guid Id { get; private set; }

    /// <summary>
    /// Unique identifier for this role step (e.g., "Expert", "GroupHead", "OfficeHead", "Manager", "DirectorGeneral", "Treasury")
    /// شناسه یکتای مرحله/نقش
    /// </summary>
    public string StepKey { get; private set; } = string.Empty;

    /// <summary>
    /// Human-readable Persian title displayed on buttons and flow indicators
    /// عنوان نمایشی فارسی مرحله
    /// </summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>
    /// Description of responsibilities at this tier
    /// شرح مسئولیت‌های این سطح
    /// </summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>
    /// Sequential order from lowest role (smallest number) to highest role (largest number)
    /// ترتیب سلسله‌مراتب از پایین‌ترین نقش به بالاترین نقش
    /// </summary>
    public int StepOrder { get; private set; }

    /// <summary>
    /// Whether this role receives the list. If false, the role is skipped (bypassed).
    /// آیا این نقش لیست را دریافت می‌کند یا رد (بای‌پس) می‌شود
    /// </summary>
    public bool IsEnabled { get; private set; }

    /// <summary>
    /// Whether this step is mandatory and cannot be disabled by administrators
    /// آیا این مرحله الزامی است
    /// </summary>
    public bool IsMandatory { get; private set; }

    /// <summary>
    /// Comma-separated list of role codes permitted to receive/act on the list at this step
    /// فهرست نقش‌های مجاز به دریافت و اقدام در این مرحله (جدا شده با کاما)
    /// </summary>
    public string AllowedRoles { get; private set; } = string.Empty;

    public Guid? UpdatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private PayrollWorkflowStep() { }

    public static PayrollWorkflowStep Create(
        string stepKey,
        string title,
        string description,
        int stepOrder,
        bool isEnabled,
        bool isMandatory,
        string allowedRoles,
        Guid? createdByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(stepKey))
            throw new ArgumentException("شناسه مرحله نمی‌تواند خالی باشد", nameof(stepKey));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان مرحله نمی‌تواند خالی باشد", nameof(title));

        if (string.IsNullOrWhiteSpace(allowedRoles))
            throw new ArgumentException("نقش‌های مجاز نمی‌توانند خالی باشند", nameof(allowedRoles));

        var now = DateTime.UtcNow;
        return new PayrollWorkflowStep
        {
            Id = Guid.NewGuid(),
            StepKey = stepKey.Trim(),
            Title = title.Trim(),
            Description = description?.Trim() ?? string.Empty,
            StepOrder = stepOrder,
            IsEnabled = isMandatory || isEnabled,
            IsMandatory = isMandatory,
            AllowedRoles = allowedRoles.Trim(),
            UpdatedByUserId = createdByUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string title,
        string description,
        int stepOrder,
        bool isEnabled,
        string allowedRoles,
        Guid? updatedByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان مرحله نمی‌تواند خالی باشد", nameof(title));

        if (string.IsNullOrWhiteSpace(allowedRoles))
            throw new ArgumentException("نقش‌های مجاز نمی‌توانند خالی باشند", nameof(allowedRoles));

        Title = title.Trim();
        Description = description?.Trim() ?? string.Empty;
        StepOrder = stepOrder;
        IsEnabled = IsMandatory || isEnabled;
        AllowedRoles = allowedRoles.Trim();
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool IsRoleAllowed(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
            return false;

        if (role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            return true;

        var roles = AllowedRoles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return roles.Any(r => r.Equals(role, StringComparison.OrdinalIgnoreCase));
    }

    public List<string> GetAllowedRolesList()
    {
        if (string.IsNullOrWhiteSpace(AllowedRoles))
            return new List<string>();

        return AllowedRoles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
