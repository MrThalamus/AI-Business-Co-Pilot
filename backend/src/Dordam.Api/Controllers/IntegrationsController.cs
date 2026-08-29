using Dordam.Application.Modules.Integrations.Dtos;
using Dordam.Application.Modules.Integrations.Services;
using Dordam.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Dordam.Api.Controllers;

/// <summary>
/// Connecting a seller's Facebook Page.
///
/// Every action here is authorized except the callback, which cannot be — Facebook redirects the
/// owner's browser to it, and a browser redirect carries no bearer token. That one anonymous
/// endpoint is why the flow is built around a signed, single-use, browser-bound state; see
/// <c>FacebookConnectService</c>.
/// </summary>
[Route("api/integrations/facebook")]
[Authorize]
public class IntegrationsController(
    IFacebookConnectService connect,
    IOptions<MetaOptions> metaOptions) : ApiControllerBase
{
    /// <summary>
    /// Binds an authorization attempt to the browser that started it.
    ///
    /// The __Host- prefix forbids a Domain attribute, so a neighbouring subdomain cannot write
    /// this cookie onto the API's host. It also requires Secure, and browsers reject a __Host-
    /// cookie that lacks it — which is why the name is only used over HTTPS. SameSite=Lax is
    /// deliberate and sufficient: Lax cookies are sent on cross-site top-level GET navigations,
    /// which is exactly what Facebook's redirect is. None would be strictly weaker.
    /// </summary>
    private const string SecureBindingCookie = "__Host-dordam_fbconnect";

    /// <summary>
    /// The plain-HTTP name, for local development only. A Secure cookie is not stored by a client
    /// that received it over http, so on the http dev profile the hardened name would mean the
    /// binding silently never round-trips and every connect attempt would fail as "expired".
    /// Chosen from the actual scheme rather than the environment name, so an HTTPS dev run still
    /// gets the hardened cookie.
    /// </summary>
    private const string DevBindingCookie = "dordam_fbconnect";

    private readonly MetaOptions _meta = metaOptions.Value;

    private string BindingCookieName => Request.IsHttps ? SecureBindingCookie : DevBindingCookie;

    private CookieOptions BindingCookieOptions(DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        Expires = expires,
        IsEssential = true,
    };

    [HttpGet]
    [ProducesResponseType<FacebookConnectionStatusResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var result = await connect.GetStatusAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Live-reads Meta's own record of the Page's webhook subscription, instead of what was
    /// recorded when the Page was connected — the subscribe call is best-effort and can fail
    /// silently, so this is the way to confirm afterwards whether comments/messages are actually
    /// being delivered.
    /// </summary>
    [HttpGet("webhook-status")]
    [ProducesResponseType<FacebookWebhookStatusResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWebhookStatus(CancellationToken ct)
    {
        var result = await connect.GetWebhookStatusAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Step 1 — where to send the owner, plus the cookie that binds the attempt.</summary>
    [HttpPost("connect-url")]
    [ProducesResponseType<ConnectUrlResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetConnectUrl(
        CancellationToken ct,
        [FromQuery] bool force = false)
    {
        var result = await connect.StartConnectAsync(force, ct);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        var start = result.Value!;

        Response.Cookies.Append(
            BindingCookieName, start.BindingNonce, BindingCookieOptions(start.ExpiresAtUtc));

        // The nonce is set as a cookie and never returned in the body — putting it in both places
        // would defeat the point of binding to the browser.
        return Ok(new ConnectUrlResponse(start.AuthorizationUrl, start.ExpiresAtUtc));
    }

    /// <summary>
    /// Step 2 — where Facebook sends the owner back.
    ///
    /// Always a redirect, never JSON and never a bare 4xx: a seller who declines a permission
    /// dialog should land back in the app, not on an API URL showing them a problem document.
    /// The query carries a status word and nothing else — no token, no business id, no raw
    /// message from Facebook.
    /// </summary>
    [HttpGet("callback")]
    [AllowAnonymous]
    [EnableRateLimiting("oauth-callback")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Callback(
        CancellationToken ct,
        [FromQuery] string? code = null,
        [FromQuery] string? state = null,
        [FromQuery] string? error = null)
    {
        Request.Cookies.TryGetValue(BindingCookieName, out var bindingNonce);

        // Whatever happens next, this attempt is over.
        Response.Cookies.Delete(BindingCookieName, BindingCookieOptions());

        // Without this the browser would send this URL — code and state included — as the Referer
        // on the very next request.
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.CacheControl = "no-store";

        var outcome = await connect.HandleCallbackAsync(
            new FacebookCallbackInput(code, state, error, bindingNonce), ct);

        var query = outcome switch
        {
            CallbackOutcome.ReadyToSelectPage => "fb=select",
            CallbackOutcome.Denied => "fb=error&reason=denied",
            CallbackOutcome.MissingPermission => "fb=error&reason=missing_permission",
            CallbackOutcome.ExchangeFailed => "fb=error&reason=exchange_failed",
            CallbackOutcome.Unavailable => "fb=error&reason=unavailable",

            // Forged, tampered, expired, replayed and wrong-browser all collapse to one word.
            // Telling them apart would tell a prober which of its guesses was closest.
            _ => "fb=error&reason=expired",
        };

        // The target comes only from configuration. Taking it from the state or the query would be
        // an open redirect that looks authenticated.
        var separator = _meta.FrontendReturnUrl.Contains('?') ? '&' : '?';

        return Redirect($"{_meta.FrontendReturnUrl}{separator}{query}");
    }

    /// <summary>Step 3 — the Pages this owner may choose from.</summary>
    [HttpGet("pages")]
    [ProducesResponseType<FacebookPagesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListPages(CancellationToken ct)
    {
        var result = await connect.ListPagesAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Step 4 — pick one. The Page is re-confirmed with Facebook before anything is stored.</summary>
    [HttpPost("pages/{pageId}/connect")]
    [ProducesResponseType<FacebookConnectionStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConnectPage(string pageId, CancellationToken ct)
    {
        var result = await connect.ConnectPageAsync(pageId, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Abandon a half-finished connection, destroying the pending credential now.</summary>
    [HttpPost("cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(CancellationToken ct)
    {
        var result = await connect.CancelAsync(ct);

        return result.IsSuccess ? NoContent() : Problem(result);
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disconnect(CancellationToken ct)
    {
        var result = await connect.DisconnectAsync(ct);

        return result.IsSuccess ? NoContent() : Problem(result);
    }
}
