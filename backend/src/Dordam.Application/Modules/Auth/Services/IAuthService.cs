using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Auth.Dtos;

namespace Dordam.Application.Modules.Auth.Services;

public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>
    /// Verifies the Google ID token itself (never trusts the client's claim), then either creates
    /// a new, already-verified account or links to an existing email/password one. See
    /// AuthService.GoogleSignInAsync's own doc for the exact linking rule.
    /// </summary>
    Task<Result<AuthResponse>> GoogleSignInAsync(GoogleSignInRequest request, CancellationToken ct = default);

    /// <summary>
    /// Consumes a verification link's token and marks the owning account verified. Anonymous by
    /// necessity — the link may be opened on a device with no session at all.
    /// </summary>
    Task<Result<VerifyEmailResponse>> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken ct = default);

    /// <summary>
    /// Sends a fresh verification link if the address has an unverified, password-based account and
    /// is not inside its own cooldown. Always reports the same generic success either way — see the
    /// implementation's own doc.
    /// </summary>
    Task<Result<ResendVerificationEmailResponse>> ResendVerificationEmailAsync(
        ResendVerificationEmailRequest request, CancellationToken ct = default);

    /// <summary>Reads the currently signed-in business, resolved from the token.</summary>
    Task<Result<BusinessProfileResponse>> GetCurrentAsync(CancellationToken ct = default);

    /// <summary>Updates the owner's default AI generation language.</summary>
    Task<Result<BusinessProfileResponse>> UpdatePreferredLanguageAsync(
        UpdatePreferredLanguageRequest request, CancellationToken ct = default);

    /// <summary>Turns DM auto-send on/off and sets its confidence threshold.</summary>
    Task<Result<BusinessProfileResponse>> UpdateDmAutoReplySettingsAsync(
        UpdateDmAutoReplySettingsRequest request, CancellationToken ct = default);
}
