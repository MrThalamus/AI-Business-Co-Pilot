namespace Dordam.Application.Modules.Integrations.Dtos;

/// <summary>Where to send the owner, and the cookie value that binds the attempt to their browser.</summary>
/// <param name="BindingNonce">
/// Handed to the controller to set as a cookie, never serialized in the response body. The
/// callback requires it to match the nonce inside the state, which is what stops someone
/// completing a flow in a browser other than the one that started it.
/// </param>
public record ConnectStart(
    string AuthorizationUrl,
    string BindingNonce,
    DateTimeOffset ExpiresAtUtc);

/// <summary>What the frontend shows in the response to a connect-url request.</summary>
public record ConnectUrlResponse(string AuthorizationUrl, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// A Page the owner may choose. Note there is no token property: the Page access token cannot
/// leak through this DTO because it is not on it, rather than because some mapping code
/// remembered to leave it out.
/// </summary>
public record FacebookPageOption(
    string Id,
    string Name,
    bool CanPublish,
    bool AlreadyConnectedElsewhere);

public record FacebookPagesResponse(
    IReadOnlyList<FacebookPageOption> Pages,
    DateTimeOffset ExpiresAtUtc);

public record FacebookConnectionStatusResponse(
    bool Connected,
    string? PageId,
    string? PageName,
    bool TokenIsValid,
    DateTimeOffset? ConnectedAtUtc,
    bool PendingSelection,
    DateTimeOffset? PendingExpiresAtUtc);

/// <summary>
/// What Meta currently has on file for the connected Page's webhook subscription — a live read,
/// not what was recorded at connect time, since <c>subscribed_apps</c> is best-effort and can fail
/// silently. <see cref="Reachable"/> false means Facebook could not be asked at all; true with an
/// empty <see cref="SubscribedFields"/> means Facebook answered and the Page is not subscribed to
/// anything.
/// </summary>
public record FacebookWebhookStatusResponse(
    bool Connected,
    bool Reachable,
    IReadOnlyList<string> SubscribedFields,
    bool MessagesSubscribed,
    bool FeedSubscribed);

/// <summary>Everything the callback receives from Facebook, as-is.</summary>
public record FacebookCallbackInput(
    string? Code,
    string? State,
    string? Error,
    string? BindingNonce);

/// <summary>
/// How the callback ended. Deliberately not a Result: the callback must always redirect, so the
/// HTTP-status mapping used everywhere else is the wrong shape for it.
/// </summary>
public enum CallbackOutcome
{
    /// <summary>Token stored. Send the owner to the Page picker.</summary>
    ReadyToSelectPage,

    /// <summary>The owner said no on the Facebook dialog. Not an error worth alarming them about.</summary>
    Denied,

    /// <summary>Invalid, tampered, expired, replayed, or completed in a different browser.</summary>
    InvalidState,

    /// <summary>Facebook refused the code exchange.</summary>
    ExchangeFailed,

    /// <summary>The owner approved but unticked a permission the co-pilot needs.</summary>
    MissingPermission,

    /// <summary>Could not reach Facebook.</summary>
    Unavailable,
}
