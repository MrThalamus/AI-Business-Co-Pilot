namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>
/// Verifies a Google ID token the frontend received from Google Identity Services, cryptographically
/// — never trusting the client's own claim about who it belongs to. See
/// <c>Dordam.Infrastructure.Identity.Google.GoogleTokenVerifier</c> for how.
/// </summary>
public interface IGoogleTokenVerifier
{
    /// <summary>Null for anything wrong with the token — expired, tampered, wrong audience, malformed.</summary>
    Task<GoogleTokenVerificationResult?> VerifyAsync(string idToken, CancellationToken ct = default);
}

/// <param name="GoogleId">Google's stable subject id — the durable key for "this Google account", unlike email.</param>
/// <param name="Email">Already lowercased/normalized by Google.</param>
/// <param name="EmailVerified">Google's own claim that it has verified this address — checked, not assumed.</param>
/// <param name="Name">The account holder's display name, when Google shares one.</param>
public record GoogleTokenVerificationResult(
    string GoogleId,
    string Email,
    bool EmailVerified,
    string? Name);
