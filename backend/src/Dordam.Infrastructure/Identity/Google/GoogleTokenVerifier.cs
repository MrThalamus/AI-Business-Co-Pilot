using Dordam.Application.Common.Interfaces.Security;
using Dordam.Infrastructure.Configuration;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Identity.Google;

/// <summary>
/// Verifies a Google ID token using Google's own client library rather than a hand-rolled HTTP
/// call — unlike the Graph API clients elsewhere in this codebase, this is the one place a bug
/// means trusting a forged identity, not just a wrong price or a missed message. GoogleJsonWebSignature
/// fetches and caches Google's public keys itself and checks the signature, issuer, audience, and
/// expiry locally — no network round trip to Google is on the request path after the first token.
/// </summary>
public class GoogleTokenVerifier(
    IOptions<GoogleOptions> options, ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
{
    private readonly GoogleOptions _options = options.Value;

    public async Task<GoogleTokenVerificationResult?> VerifyAsync(
        string idToken, CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            logger.LogWarning("Rejected a Google sign-in attempt: Google:ClientId is not configured.");

            return null;
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(
                idToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = [_options.ClientId],
                });

            if (string.IsNullOrWhiteSpace(payload.Subject) || string.IsNullOrWhiteSpace(payload.Email))
            {
                return null;
            }

            return new GoogleTokenVerificationResult(
                payload.Subject,
                payload.Email.Trim().ToLowerInvariant(),
                payload.EmailVerified,
                payload.Name);
        }
        catch (InvalidJwtException ex)
        {
            // Expired, tampered, wrong audience, wrong issuer — every ordinary way a token can be
            // rejected lands here. Never a fault worth an exception surfacing past this method.
            logger.LogInformation(ex, "Rejected an invalid Google ID token.");

            return null;
        }
    }
}
