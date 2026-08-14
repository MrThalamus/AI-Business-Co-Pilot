using Dordam.Application.Common.Interfaces.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace Dordam.Infrastructure.Security.TokenProtection;

/// <summary>
/// Encrypts Page access tokens with ASP.NET Data Protection. The purpose string scopes the keys,
/// so a payload protected for a different purpose cannot be unprotected here.
/// </summary>
public class DataProtectionTokenProtector : ITokenProtector
{
    private const string Purpose = "Dordam.PageAccessToken.v1";

    private readonly IDataProtector _protector;
    private readonly ILogger<DataProtectionTokenProtector> _logger;

    public DataProtectionTokenProtector(
        IDataProtectionProvider provider,
        ILogger<DataProtectionTokenProtector> logger)
    {
        _protector = provider.CreateProtector(Purpose);
        _logger = logger;
    }

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string? Unprotect(string ciphertext)
    {
        try
        {
            return _protector.Unprotect(ciphertext);
        }
        catch (Exception ex)
        {
            // Never log the ciphertext itself — a failure here means a rotated key ring or a
            // corrupted row, and the caller's job is to prompt for a reconnect.
            _logger.LogWarning(ex, "A stored Page token could not be decrypted.");

            return null;
        }
    }
}
