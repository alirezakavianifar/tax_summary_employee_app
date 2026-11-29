using TaxSummary.Domain.Entities;

namespace TaxSummary.Domain.Entities.Reporting;

/// <summary>
/// Saved external Microsoft SQL Server connection profile for live table/view reporting
/// اطلاعات اتصال ذخیره شده به پایگاه داده SQL Server خارجی جهت تولید گزارش‌های زنده
/// </summary>
public class ExternalSqlConnection
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string ServerAddress { get; private set; } = string.Empty;
    public int? Port { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public string AuthType { get; private set; } = "SqlAuth"; // "SqlAuth" | "WindowsAuth"
    public string? Username { get; private set; }
    public string? EncryptedPassword { get; private set; }
    public bool EncryptConnection { get; private set; } = true;
    public bool TrustServerCertificate { get; private set; } = true;
    public int ConnectionTimeoutSeconds { get; private set; } = 15;
    public bool IsActive { get; private set; } = true;
    public DateTime? LastTestedAt { get; private set; }
    public bool? LastTestSuccess { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public User? CreatedByUser { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ExternalSqlConnection() { } // EF Core Constructor

    public static ExternalSqlConnection Create(
        string name,
        string serverAddress,
        int? port,
        string databaseName,
        string authType,
        string? username,
        string? encryptedPassword,
        bool encryptConnection = true,
        bool trustServerCertificate = true,
        int connectionTimeoutSeconds = 15,
        Guid? createdByUserId = null)
    {
        ValidateInputs(name, serverAddress, port, databaseName, authType, username, connectionTimeoutSeconds);

        return new ExternalSqlConnection
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            ServerAddress = serverAddress.Trim(),
            Port = port,
            DatabaseName = databaseName.Trim(),
            AuthType = NormalizeAuthType(authType),
            Username = string.IsNullOrWhiteSpace(username) ? null : username.Trim(),
            EncryptedPassword = string.IsNullOrWhiteSpace(encryptedPassword) ? null : encryptedPassword,
            EncryptConnection = encryptConnection,
            TrustServerCertificate = trustServerCertificate,
            ConnectionTimeoutSeconds = Math.Clamp(connectionTimeoutSeconds, 5, 60),
            IsActive = true,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Update(
        string name,
        string serverAddress,
        int? port,
        string databaseName,
        string authType,
        string? username,
        string? encryptedPassword,
        bool encryptConnection,
        bool trustServerCertificate,
        int connectionTimeoutSeconds,
        bool replacePassword)
    {
        ValidateInputs(name, serverAddress, port, databaseName, authType, username, connectionTimeoutSeconds);

        var normalizedAuth = NormalizeAuthType(authType);
        Name = name.Trim();
        ServerAddress = serverAddress.Trim();
        Port = port;
        DatabaseName = databaseName.Trim();
        AuthType = normalizedAuth;
        Username = normalizedAuth == "WindowsAuth" || string.IsNullOrWhiteSpace(username) ? null : username.Trim();

        if (normalizedAuth == "WindowsAuth")
        {
            EncryptedPassword = null;
        }
        else if (replacePassword)
        {
            EncryptedPassword = string.IsNullOrWhiteSpace(encryptedPassword) ? null : encryptedPassword;
        }

        EncryptConnection = encryptConnection;
        TrustServerCertificate = trustServerCertificate;
        ConnectionTimeoutSeconds = Math.Clamp(connectionTimeoutSeconds, 5, 60);
        UpdatedAt = DateTime.UtcNow;
    }

    public void RecordTestResult(bool success)
    {
        LastTestedAt = DateTime.UtcNow;
        LastTestSuccess = success;
        UpdatedAt = DateTime.UtcNow;
    }

    private static string NormalizeAuthType(string authType)
    {
        return string.Equals(authType?.Trim(), "WindowsAuth", StringComparison.OrdinalIgnoreCase)
            ? "WindowsAuth"
            : "SqlAuth";
    }

    private static void ValidateInputs(
        string name,
        string serverAddress,
        int? port,
        string databaseName,
        string authType,
        string? username,
        int timeoutSeconds)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام اتصال الزامی است.", nameof(name));

        if (string.IsNullOrWhiteSpace(serverAddress))
            throw new ArgumentException("آدرس سرور SQL Server الزامی است.", nameof(serverAddress));

        if (port.HasValue && (port.Value < 1 || port.Value > 65535))
            throw new ArgumentException("شماره پورت باید بین ۱ تا ۶۵۵۳۵ باشد.", nameof(port));

        if (string.IsNullOrWhiteSpace(databaseName))
            throw new ArgumentException("نام پایگاه داده الزامی است.", nameof(databaseName));

        var normalized = NormalizeAuthType(authType);
        if (normalized == "SqlAuth" && string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("در احراز هویت SQL Server وارد کردن نام کاربری الزامی است.", nameof(username));

        if (timeoutSeconds < 5 || timeoutSeconds > 60)
            throw new ArgumentException("زمان انتظار اتصال باید بین ۵ تا ۶۰ ثانیه باشد.", nameof(timeoutSeconds));
    }
}
