namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>
/// Protects the OAuth <c>state</c> parameter.
///
/// State is the only thing binding an anonymous callback to a business: the browser arrives back
/// from Facebook with no token, so whatever this returns decides whose account a Page is attached
/// to. It must be unforgeable and it must expire.
///
/// Separate from <see cref="ITokenProtector"/> on purpose. Each uses its own Data Protection
/// purpose string, so a stored Page token cannot be presented as a state, or a state as a token —
/// the wrong one fails to unprotect rather than being accepted.
/// </summary>
public interface IOAuthStateProtector
{
    string Protect(Guid businessId, Guid nonce, TimeSpan lifetime);

    /// <summary>
    /// Null for anything that is not a currently-valid state — forged, tampered, truncated, or
    /// expired. Callers must not distinguish between those cases in what they return to the
    /// caller; a prober should learn nothing from the difference.
    /// </summary>
    OAuthState? TryUnprotect(string? state);
}

public record OAuthState(Guid BusinessId, Guid Nonce);
