namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// The Facebook login handshake: build the consent URL, then trade the returned code for a
/// long-lived user access token.
///
/// Like <see cref="IPagePublisher"/>, failures come back as values rather than exceptions — a
/// seller mistyping their Facebook password is an ordinary outcome, not an exceptional one.
/// </summary>
public interface IFacebookOAuthClient
{
    /// <summary>True once the app id and secret are configured. False means the feature is off.</summary>
    bool IsConfigured { get; }

    /// <summary>Where to send the owner's browser. No network call, no secret involved.</summary>
    string BuildAuthorizationUrl(string state);

    /// <summary>
    /// Redeems the code and exchanges the result for a long-lived token, in one step, because
    /// the short-lived token in between has no use of its own.
    /// </summary>
    Task<TokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken ct = default);

    /// <summary>
    /// What the owner actually granted. Facebook's dialog lets someone approve while unticking
    /// individual permissions, so a successful login does not imply the permissions were given.
    /// </summary>
    Task<PermissionCheckResult> CheckGrantedPermissionsAsync(
        string userAccessToken,
        CancellationToken ct = default);
}

/// <param name="UserAccessToken">Long-lived. Never logged, never sent to the frontend.</param>
/// <param name="FacebookUserId">Which account granted access.</param>
/// <param name="Unreachable">Distinguishes "Facebook said no" from "we could not ask".</param>
public record TokenExchangeResult(
    bool Success,
    string? UserAccessToken,
    DateTimeOffset? ExpiresAtUtc,
    string? FacebookUserId,
    string? FailureReason,
    bool Unreachable);

/// <param name="MissingScopes">Requested but not granted. Empty when everything was allowed.</param>
public record PermissionCheckResult(
    bool Success,
    IReadOnlyList<string> MissingScopes,
    string? FailureReason,
    bool Unreachable);
