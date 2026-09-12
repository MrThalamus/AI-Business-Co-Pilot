namespace Dordam.Infrastructure.Configuration;

/// <summary>Where the verification link points, and how long it and its resend cooldown last.</summary>
public class EmailVerificationOptions
{
    public const string SectionName = "EmailVerification";

    /// <summary>
    /// This app's own frontend origin. appsettings.json ships the local dev value; production sets
    /// EmailVerification__FrontendBaseUrl to the Vercel origin, same as FRONTEND_URL does for CORS
    /// (kept separate rather than reusing that variable — DeploymentConfiguration.ResolveAllowedOrigins
    /// lives in the Api project and Infrastructure has no reason to depend on it for one string).
    /// </summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";

    public int TokenLifetimeHours { get; set; } = 24;

    public int ResendCooldownSeconds { get; set; } = 60;
}
