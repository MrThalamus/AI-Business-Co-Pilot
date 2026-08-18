namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Credentials for the single platform admin account, read from user-secrets in development and
/// from environment variables in production. Never from <c>appsettings.json</c>.
/// </summary>
public class AdminSeedOptions
{
    public const string SectionName = "Admin";

    public string? Email { get; set; }

    public string? Password { get; set; }
}
