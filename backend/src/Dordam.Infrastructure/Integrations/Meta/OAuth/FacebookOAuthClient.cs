using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Integrations.Meta.Graph;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.OAuth;

/// <summary>
/// The Facebook login handshake.
///
/// Two rules govern every call in here, and both exist because HttpClient logs request URIs at
/// Information level: the app secret is always sent as a form field, never in a query string, and
/// access tokens always travel in an Authorization header. A GET with credentials in the URL puts
/// them straight into the application log and into any proxy log on the way.
/// </summary>
public class FacebookOAuthClient(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<FacebookOAuthClient> logger) : IFacebookOAuthClient
{
    private readonly MetaOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public string BuildAuthorizationUrl(string state)
    {
        // The dialog lives on www.facebook.com. Pointing this at the Graph host yields a page that
        // looks like a login and never returns a code.
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _options.AppId,
            ["redirect_uri"] = _options.RedirectUri,
            ["state"] = state,
            ["scope"] = string.Join(',', _options.EffectiveScopes),
            ["response_type"] = "code",
        };

        var encoded = string.Join(
            '&',
            query.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

        return $"{_options.DialogBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/dialog/oauth?{encoded}";
    }

    public async Task<TokenExchangeResult> ExchangeCodeAsync(
        string code,
        CancellationToken ct = default)
    {
        // Step 1: the code buys a short-lived user token. redirect_uri must be byte-identical to
        // the one in the dialog URL — that is why both read the same config string rather than one
        // of them being rebuilt from the incoming request.
        var shortLived = await PostForTokenAsync(
            new Dictionary<string, string>
            {
                ["client_id"] = _options.AppId,
                ["client_secret"] = _options.AppSecret,
                ["redirect_uri"] = _options.RedirectUri,
                ["code"] = code,
            },
            ct);

        if (!shortLived.Success)
        {
            return shortLived;
        }

        // Step 2: trade it for a long-lived one. The short-lived token lasts an hour or two, which
        // is not enough to survive the owner closing the tab and coming back.
        var longLived = await PostForTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "fb_exchange_token",
                ["client_id"] = _options.AppId,
                ["client_secret"] = _options.AppSecret,
                ["fb_exchange_token"] = shortLived.UserAccessToken!,
            },
            ct);

        if (!longLived.Success)
        {
            return longLived;
        }

        var userId = await ReadUserIdAsync(longLived.UserAccessToken!, ct);

        return longLived with { FacebookUserId = userId };
    }

    public async Task<PermissionCheckResult> CheckGrantedPermissionsAsync(
        string userAccessToken,
        CancellationToken ct = default)
    {
        try
        {
            using var request = BuildAuthorizedGet("me/permissions", userAccessToken);
            using var response = await http.SendAsync(request, ct);

            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var (message, _) = GraphError.Read(body, "Facebook rejected the permission check.");

                return new PermissionCheckResult(false, [], message, false);
            }

            using var document = JsonDocument.Parse(body);

            var granted = document.RootElement.TryGetProperty("data", out var data)
                ? data.EnumerateArray()
                    .Where(e => e.TryGetProperty("status", out var s) && s.GetString() == "granted")
                    .Select(e => e.TryGetProperty("permission", out var p) ? p.GetString() : null)
                    .Where(p => p is not null)
                    .ToHashSet(StringComparer.Ordinal)!
                : [];

            var missing = _options.EffectiveScopes.Where(scope => !granted.Contains(scope)).ToList();

            return new PermissionCheckResult(true, missing, null, false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Facebook to check granted permissions.");

            return new PermissionCheckResult(false, [], "Could not reach Facebook.", true);
        }
        catch (JsonException)
        {
            return new PermissionCheckResult(false, [], "Facebook returned an unreadable response.", false);
        }
    }

    private async Task<TokenExchangeResult> PostForTokenAsync(
        Dictionary<string, string> form,
        CancellationToken ct)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/oauth/access_token";

        try
        {
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync(url, content, ct);

            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var (message, _) = GraphError.Read(body, "Facebook rejected the sign-in.");

                // The body can echo fragments of what was sent, so only the status is logged.
                logger.LogWarning(
                    "Facebook token exchange failed with status {Status}.",
                    (int)response.StatusCode);

                return new TokenExchangeResult(false, null, null, null, message, false);
            }

            using var document = JsonDocument.Parse(body);

            var token = document.RootElement.TryGetProperty("access_token", out var t)
                ? t.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(token))
            {
                return new TokenExchangeResult(
                    false, null, null, null, "Facebook did not return an access token.", false);
            }

            // expires_in is sometimes absent on the long-lived exchange. Treating that as "never
            // expires" would be optimistic, so fall back to Meta's documented 60 days.
            var expires = document.RootElement.TryGetProperty("expires_in", out var e)
                && e.TryGetInt64(out var seconds)
                    ? DateTimeOffset.UtcNow.AddSeconds(seconds)
                    : DateTimeOffset.UtcNow.AddDays(60);

            return new TokenExchangeResult(true, token, expires, null, null, false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Facebook to exchange an authorization code.");

            return new TokenExchangeResult(false, null, null, null, "Could not reach Facebook.", true);
        }
        catch (JsonException)
        {
            return new TokenExchangeResult(
                false, null, null, null, "Facebook returned an unreadable response.", false);
        }
    }

    private async Task<string?> ReadUserIdAsync(string userAccessToken, CancellationToken ct)
    {
        try
        {
            using var request = BuildAuthorizedGet("me?fields=id", userAccessToken);
            using var response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

            return document.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Not fatal — the user id is only used to notice an account switch later.
            logger.LogDebug(ex, "Could not read the Facebook user id.");

            return null;
        }
    }

    private HttpRequestMessage BuildAuthorizedGet(string pathAndQuery, string accessToken)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/{pathAndQuery}";

        if (_options.RequireAppSecretProof)
        {
            var proof = GraphAppSecretProof.For(accessToken, _options.AppSecret);
            var separator = url.Contains('?') ? '&' : '?';

            url = $"{url}{separator}appsecret_proof={proof}";
        }

        var request = new HttpRequestMessage(HttpMethod.Get, url);

        // Header, not ?access_token= — the URI ends up in logs, the header does not.
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return request;
    }
}
