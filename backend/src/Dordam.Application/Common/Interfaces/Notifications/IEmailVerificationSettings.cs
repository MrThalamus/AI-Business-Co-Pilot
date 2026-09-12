namespace Dordam.Application.Common.Interfaces.Notifications;

/// <summary>
/// The three knobs the verification flow needs. A port rather than a direct read of an Options
/// class, because those live in Infrastructure and the dependency only points inward — same
/// reasoning as IFacebookConnectSettings.
/// </summary>
public interface IEmailVerificationSettings
{
    /// <summary>
    /// This app's own frontend origin, no trailing slash — the verification link is
    /// <c>{FrontendBaseUrl}/verify-email?token=...</c>.
    /// </summary>
    string FrontendBaseUrl { get; }

    /// <summary>How long a verification link stays clickable.</summary>
    TimeSpan TokenLifetime { get; }

    /// <summary>How soon after one verification email another may be requested for the same account.</summary>
    TimeSpan ResendCooldown { get; }
}
