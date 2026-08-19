namespace Dordam.Api.Configuration;

/// <summary>
/// The handful of settings that differ between a laptop and a container host, resolved in one
/// place so each one is a pure function of configuration and can be tested without booting the
/// app. Everything here is read once at startup — none of it is per-request.
/// </summary>
public static class DeploymentConfiguration
{
    /// <summary>The variable Railway (and Heroku, Fly, Cloud Run) injects to say what to listen on.</summary>
    public const string PortVariable = "PORT";

    /// <summary>Single-origin convenience variable for hosts where an array is awkward to type.</summary>
    public const string FrontendUrlVariable = "FRONTEND_URL";

    private const string AllowedOriginsKey = "Cors:AllowedOrigins";

    private const string SwaggerEnabledKey = "Swagger:Enabled";

    /// <summary>
    /// The URL Kestrel should bind, or <c>null</c> to leave Kestrel's own configuration alone.
    ///
    /// Deliberately not `PORT ?? 8080`: unconditionally calling UseUrls would override
    /// launchSettings.json locally and move dev off :5112, which is the host baked into the Meta
    /// app's registered OAuth redirect URI. Absent PORT means "nobody is telling us a port" —
    /// which is exactly when launchSettings should win — not "use 8080".
    /// </summary>
    public static string? ResolveBindingUrl(IConfiguration configuration)
    {
        var raw = configuration[PortVariable];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        // A set-but-unparseable PORT is a misconfigured host, not a reason to quietly fall back to
        // a port the platform is not routing to — that produces a service that boots and is
        // unreachable, which is far harder to diagnose than a failed boot.
        if (!int.TryParse(raw.Trim(), out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                $"Environment variable {PortVariable} is set to '{raw}', which is not a valid TCP port.");
        }

        return $"http://0.0.0.0:{port}";
    }

    /// <summary>
    /// Origins allowed to call the API from a browser: the <c>Cors:AllowedOrigins</c> array plus
    /// <c>FRONTEND_URL</c>, deduplicated.
    ///
    /// Trailing slashes are trimmed because the CORS spec compares origins byte for byte —
    /// "https://app.vercel.app/" never matches the "https://app.vercel.app" a browser actually
    /// sends, and the resulting failure looks like a server error rather than a typo.
    ///
    /// This list does not gate the Meta webhook endpoints. Those are server-to-server calls from
    /// Facebook with no Origin header, so CORS never applies to them — they are protected by the
    /// X-Hub-Signature-256 check in MetaWebhookController instead. Narrowing this list can break
    /// the dashboard; it cannot break webhook delivery.
    /// </summary>
    public static string[] ResolveAllowedOrigins(IConfiguration configuration)
    {
        var fromArray = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];
        var fromVariable = configuration[FrontendUrlVariable];

        return fromArray
            .Concat([fromVariable])
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin!.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Swagger is on in Development and off everywhere else unless <c>Swagger:Enabled</c> is
    /// explicitly true.
    ///
    /// The choice between "expose in production behind JWT" and "disable in production": the UI
    /// is a static page loaded before any token exists, so putting it behind [Authorize] gives a
    /// browser no way to authenticate into it — the gate would be theatre. Default-off with a
    /// deliberate opt-in env var (Swagger__Enabled=true) is the honest version of the same intent,
    /// and lets the schema be turned on briefly for a review or an integration handover without a
    /// redeploy of different code.
    /// </summary>
    public static bool IsSwaggerEnabled(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return true;
        }

        return configuration.GetValue<bool>(SwaggerEnabledKey);
    }
}
