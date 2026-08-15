using Dordam.Domain.Common;
using Dordam.Domain.Modules.Businesses;

namespace Dordam.Domain.Modules.Integrations;

/// <summary>
/// One in-progress attempt to connect a Facebook Page. Short-lived and disposable: it exists from
/// the moment the owner clicks "Connect" until they pick a Page, and is then destroyed.
///
/// It is a separate table rather than columns on Business for one reason. The user access token
/// held here is a broader credential than the Page token it will be traded for — it can enumerate
/// every Page the seller administers. Keeping it off the tenant root means the anonymous callback
/// writes only to a throwaway row, an accidental serialization of a Business cannot leak it, and
/// abandoned attempts can be swept without touching seller data.
/// </summary>
public class FacebookConnectHandshake : BaseEntity
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    /// <summary>
    /// SHA-256 of the nonce carried inside the OAuth state, base64. Hashed rather than stored
    /// raw so that reading this table does not hand anyone a usable half of the binding pair.
    /// </summary>
    public string NonceHash { get; set; } = null!;

    /// <summary>When the authorization attempt stops being valid. Minutes, not hours.</summary>
    public DateTimeOffset ExpiresAtUtc { get; set; }

    /// <summary>
    /// Set the moment the callback claims this handshake. Non-null means used, and a used
    /// handshake is never valid again — this is what makes a captured state single-use.
    /// </summary>
    public DateTimeOffset? ConsumedAtUtc { get; set; }

    /// <summary>
    /// The long-lived user access token, encrypted. Written by the callback, read once when the
    /// owner picks a Page, then cleared. Never logged, never leaves the backend.
    /// </summary>
    public string? EncryptedUserAccessToken { get; set; }

    /// <summary>Our own leash on the pending token, far shorter than Meta's ~60 days.</summary>
    public DateTimeOffset? UserTokenExpiresAtUtc { get; set; }

    /// <summary>Which Facebook account granted access, for detecting an account switch.</summary>
    public string? FacebookUserId { get; set; }

    public bool IsPending(DateTimeOffset now) =>
        ConsumedAtUtc is null && ExpiresAtUtc > now;

    /// <summary>True once the callback has stored a token and the owner can be shown their Pages.</summary>
    public bool CanListPages(DateTimeOffset now) =>
        EncryptedUserAccessToken is not null && UserTokenExpiresAtUtc > now;
}
