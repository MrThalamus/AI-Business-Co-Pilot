namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Google Identity Services settings. Only a Client ID is needed here, deliberately — the
/// frontend's "Sign in with Google" button hands the browser an ID token directly, and this
/// backend only ever verifies that token (see GoogleTokenVerifier). That verification checks the
/// token was issued <em>for</em> this Client ID; it never exchanges an authorization code, which
/// is the only Google OAuth flow that would need a Client Secret. Adding one here would be a key
/// this app has no use for and would still have to protect.
/// </summary>
public class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>
    /// The OAuth 2.0 Client ID from Google Cloud Console — also the expected <c>aud</c> claim on
    /// every token this app accepts.
    /// </summary>
    public string ClientId { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId);
}
