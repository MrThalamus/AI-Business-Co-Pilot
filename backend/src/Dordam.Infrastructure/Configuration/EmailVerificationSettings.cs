using Dordam.Application.Common.Interfaces.Notifications;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Exposes EmailVerificationOptions to the Application layer without dragging the Options class
/// itself across the layer boundary — same reasoning as FacebookConnectSettings.
/// </summary>
public class EmailVerificationSettings(IOptions<EmailVerificationOptions> options) : IEmailVerificationSettings
{
    private readonly EmailVerificationOptions _options = options.Value;

    public string FrontendBaseUrl => _options.FrontendBaseUrl.TrimEnd('/');

    public TimeSpan TokenLifetime => TimeSpan.FromHours(_options.TokenLifetimeHours);

    public TimeSpan ResendCooldown => TimeSpan.FromSeconds(_options.ResendCooldownSeconds);
}
