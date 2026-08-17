namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Facebook/Meta app settings. The app secret lives in user secrets or environment variables —
/// never in appsettings.json, and never in anything the frontend can reach.
/// </summary>
public class MetaOptions
{
    public const string SectionName = "Meta";

    /// <summary>Graph API calls. Note this is a different host from the login dialog.</summary>
    public string GraphBaseUrl { get; set; } = "https://graph.facebook.com";

    /// <summary>
    /// The OAuth dialog is served from www.facebook.com, not graph.facebook.com. Pointing this at
    /// the Graph host produces a login page that looks plausible and never returns a code.
    /// </summary>
    public string DialogBaseUrl { get; set; } = "https://www.facebook.com";

    public string ApiVersion { get; set; } = "v21.0";

    public string AppId { get; set; } = string.Empty;

    public string AppSecret { get; set; } = string.Empty;

    /// <summary>
    /// Must match one of the app's Valid OAuth Redirect URIs byte for byte. The same string is
    /// used to build the dialog URL and to redeem the code — Facebook compares them, and
    /// re-deriving one of them from the incoming request is how they drift apart.
    /// </summary>
    public string RedirectUri { get; set; } = "http://localhost:5112/api/integrations/facebook/callback";

    /// <summary>Where the owner's browser lands after the callback, with a non-secret status.</summary>
    public string FrontendReturnUrl { get; set; } = "http://localhost:3000/settings/facebook";

    /// <summary>
    /// The minimum needed to list Pages and publish. Anything broader would be asking a seller for
    /// access the co-pilot does not use.
    /// </summary>
    private static readonly string[] DefaultScopes =
    [
        "pages_show_list", "pages_read_engagement", "pages_manage_posts", "pages_messaging",

        // Comment moderation (reply/hide/delete on Page posts and comments) — distinct from
        // pages_manage_posts, which only covers creating/editing posts.
        "pages_manage_engagement",

        // Required to subscribe the Page to this app's webhook (POST /{page-id}/subscribed_apps —
        // see IPageWebhookSubscriber) — without it Meta accepts the connection but never actually
        // delivers comment/message events for the Page.
        "pages_manage_metadata",
    ];

    /// <summary>
    /// Starts empty on purpose. The configuration binder <em>appends</em> to a collection that
    /// already has items rather than replacing it, so seeding this with the defaults and also
    /// listing them in appsettings.json produces each scope twice.
    /// </summary>
    public string[] Scopes { get; set; } = [];

    /// <summary>What to actually ask Facebook for. Falls back to the defaults if nothing is configured.</summary>
    public string[] EffectiveScopes =>
        Scopes.Length > 0 ? Scopes.Distinct(StringComparer.Ordinal).ToArray() : DefaultScopes;

    /// <summary>How long an authorization attempt stays valid. Long enough to read a dialog.</summary>
    public int StateLifetimeMinutes { get; set; } = 10;

    /// <summary>
    /// Our leash on the user access token, not Meta's. Meta issues it for ~60 days; it exists here
    /// only for the seconds between the callback and choosing a Page, so it is destroyed far
    /// sooner than Meta would.
    /// </summary>
    public int PendingUserTokenLifetimeMinutes { get; set; } = 30;

    /// <summary>
    /// Sends appsecret_proof on every token-bearing Graph call. Meta only requires it when
    /// "Require app secret" is switched on in the app dashboard, but sending it unconditionally
    /// means flipping that switch is not an outage.
    /// </summary>
    public bool RequireAppSecretProof { get; set; } = true;

    /// <summary>True once the app credentials are present. Checked per request, not at startup.</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(AppSecret);

    /// <summary>
    /// Compared against the webhook subscription's <c>hub.verify_token</c> during Meta's GET
    /// handshake. Empty means the handshake always fails — closed by default, not open.
    /// </summary>
    public string WebhookVerifyToken { get; set; } = string.Empty;
}
