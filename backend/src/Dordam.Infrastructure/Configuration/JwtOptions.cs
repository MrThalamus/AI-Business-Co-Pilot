namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Bearer token settings. The signing key never lives in appsettings.json — it comes from user
/// secrets in development and environment variables in production.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "dordam-api";

    public string Audience { get; set; } = "dordam-app";

    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenLifetimeMinutes { get; set; } = 60;
}
