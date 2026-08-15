using Dordam.Application.Common.Interfaces.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace Dordam.Infrastructure.Security.TokenProtection;

/// <summary>
/// Protects the OAuth state with a time-limited Data Protection payload.
///
/// Two properties do the real work. The payload is authenticated-encrypted, so it cannot be
/// forged or edited, and the business id inside it is not visible to the browser or to Facebook.
/// And the expiry is carried inside the ciphertext rather than alongside it, so there is no
/// separate check for a future code path to forget.
/// </summary>
public class DataProtectionOAuthStateProtector : IOAuthStateProtector
{
    /// <summary>Distinct from the page-token purpose. See <see cref="IOAuthStateProtector"/>.</summary>
    private const string Purpose = "Dordam.MetaOAuthState.v1";

    private const byte Version = 1;

    /// <summary>version + businessId + nonce. Packed bytes rather than JSON to keep it short.</summary>
    private const int PayloadLength = 1 + 16 + 16;

    private readonly ITimeLimitedDataProtector _protector;
    private readonly ILogger<DataProtectionOAuthStateProtector> _logger;

    public DataProtectionOAuthStateProtector(
        IDataProtectionProvider provider,
        ILogger<DataProtectionOAuthStateProtector> logger)
    {
        _protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();
        _logger = logger;
    }

    public string Protect(Guid businessId, Guid nonce, TimeSpan lifetime)
    {
        var payload = new byte[PayloadLength];

        payload[0] = Version;
        businessId.TryWriteBytes(payload.AsSpan(1, 16));
        nonce.TryWriteBytes(payload.AsSpan(17, 16));

        // Protect returns base64url, so the result is URL-safe as-is.
        return _protector.Protect(Convert.ToBase64String(payload), lifetime);
    }

    public OAuthState? TryUnprotect(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        try
        {
            var payload = Convert.FromBase64String(_protector.Unprotect(state));

            if (payload.Length != PayloadLength || payload[0] != Version)
            {
                return null;
            }

            return new OAuthState(
                new Guid(payload.AsSpan(1, 16)),
                new Guid(payload.AsSpan(17, 16)));
        }
        catch (Exception ex)
        {
            // Every failure — tampered, truncated, expired, protected under another purpose —
            // collapses to the same null. Branching on the exception type here would eventually
            // leak the difference to a caller, and the difference is exactly what a prober wants.
            _logger.LogDebug(ex, "An OAuth state could not be unprotected.");

            return null;
        }
    }
}
