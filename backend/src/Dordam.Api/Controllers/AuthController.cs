using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Application.Modules.Auth.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
