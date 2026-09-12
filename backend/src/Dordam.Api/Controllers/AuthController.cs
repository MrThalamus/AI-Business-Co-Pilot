using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Application.Modules.Auth.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dordam.Api.Controllers;

/// <summary>
/// Owner registration and sign-in. Everything else in the API needs the token these endpoints
/// issue, because the tenant filter has nothing to filter on without it.
/// </summary>
[Route("api/auth")]
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Creates a business and its owner account, and signs it in.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Exchanges email and password for an access token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Signs in (or signs up, on first use) with a Google ID token the frontend obtained from
    /// Google Identity Services. Issues the exact same token Register/Login do — nothing else in
    /// the app has to know or care which path a session came from.
    /// </summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GoogleSignIn(GoogleSignInRequest request, CancellationToken ct)
    {
        var result = await authService.GoogleSignInAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Consumes the token from a verification email's link. Anonymous, and rate-limited the same as
    /// the OAuth callback — both are anonymous endpoints with a real side effect.
    /// </summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("email-verification")]
    [ProducesResponseType<VerifyEmailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken ct)
    {
        var result = await authService.VerifyEmailAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Asks for a fresh verification link. Always 200s with the same generic message — see
    /// AuthService.ResendVerificationEmailAsync's doc — except a cooldown still running, which is
    /// this app's own state rather than anything about the account.
    /// </summary>
    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("email-verification")]
    [ProducesResponseType<ResendVerificationEmailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendVerification(ResendVerificationEmailRequest request, CancellationToken ct)
    {
        var result = await authService.ResendVerificationEmailAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>The signed-in business, resolved from the token rather than from any parameter.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<BusinessProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var result = await authService.GetCurrentAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// The owner's default AI generation language — every draft/caption/reply uses this unless a
    /// specific action overrides it just for that one generation (see Marketing's per-post
    /// language and Inbox's per-regenerate language).
    /// </summary>
    [HttpPatch("preferences")]
    [Authorize]
    [ProducesResponseType<BusinessProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdatePreferences(UpdatePreferredLanguageRequest request, CancellationToken ct)
    {
        var result = await authService.UpdatePreferredLanguageAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Turns DM auto-send on/off and sets its confidence threshold. Off and 0.95 for every
    /// business until the owner explicitly opts in — see InboxService's class doc.
    /// </summary>
    [HttpPatch("dm-auto-reply")]
    [Authorize]
    [ProducesResponseType<BusinessProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateDmAutoReplySettings(
        UpdateDmAutoReplySettingsRequest request, CancellationToken ct)
    {
        var result = await authService.UpdateDmAutoReplySettingsAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
