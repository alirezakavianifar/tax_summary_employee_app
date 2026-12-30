namespace TaxSummary.Domain.Entities.Reporting;

/// <summary>
/// Tracks when a specific user last opened/viewed a particular report definition
/// so catalog cards can highlight unseen or newly updated reports per user.
/// </summary>
public sealed class UserReportView
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string ReportCode { get; private set; } = string.Empty;
    public DateTime LastViewedAtUtc { get; private set; }

    private UserReportView() { }

    public static UserReportView Create(Guid userId, string reportCode, DateTime? utcNow = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("شناسه کاربر نامعتبر است.", nameof(userId));
        if (string.IsNullOrWhiteSpace(reportCode))
            throw new ArgumentException("کد گزارش الزامی است.", nameof(reportCode));

        return new UserReportView
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ReportCode = reportCode.Trim(),
            LastViewedAtUtc = DateTime.SpecifyKind(utcNow ?? DateTime.UtcNow, DateTimeKind.Utc)
        };
    }

    public void MarkViewed(DateTime? utcNow = null)
    {
        LastViewedAtUtc = DateTime.SpecifyKind(utcNow ?? DateTime.UtcNow, DateTimeKind.Utc);
    }
}
