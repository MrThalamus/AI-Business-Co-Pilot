namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// The two lifetimes the connect flow needs. A port rather than a direct read of MetaOptions,
/// because those live in Infrastructure and the dependency only points inward.
/// </summary>
public interface IFacebookConnectSettings
{
    /// <summary>How long an authorization attempt stays valid.</summary>
    int StateLifetimeMinutes { get; }

    /// <summary>How long the pending user access token survives before it is destroyed.</summary>
    int PendingUserTokenLifetimeMinutes { get; }
}
