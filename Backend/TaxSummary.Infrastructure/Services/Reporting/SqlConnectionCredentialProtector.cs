using Microsoft.AspNetCore.DataProtection;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Encrypts and decrypts external SQL Server credentials at rest using ASP.NET Core Data Protection
/// </summary>
public class SqlConnectionCredentialProtector
{
    private readonly IDataProtector _protector;

    public SqlConnectionCredentialProtector(IDataProtectionProvider dataProtectionProvider)
    {
        _protector = dataProtectionProvider.CreateProtector("TaxSummary.ExternalSqlConnection.Credentials.v1");
    }

    public string? Protect(string? plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
            return null;

        return _protector.Protect(plaintext);
    }

    public string? Unprotect(string? ciphertext)
    {
        if (string.IsNullOrEmpty(ciphertext))
            return null;

        return _protector.Unprotect(ciphertext);
    }
}
