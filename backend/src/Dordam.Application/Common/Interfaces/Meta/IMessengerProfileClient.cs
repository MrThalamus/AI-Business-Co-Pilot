namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Reads the display name of a customer who messaged the Page, so an inbox thread can show a real
/// person instead of an opaque PSID.
///
/// Deliberately separate from <see cref="IMessengerClient"/>: that interface is the one thing in
/// the inbox module that writes to a real customer, and keeping a read-only lookup out of it means
/// that guarantee stays easy to check.
/// </summary>
public interface IMessengerProfileClient
{
    /// <summary>
    /// The sender's name, or null when it cannot be had — no <c>pages_messaging</c> granted, a
    /// rejected token, a withheld profile, or Graph being unreachable. A null is an ordinary
    /// outcome the caller displays as "Customer", not an error worth failing ingest over, so this
    /// returns rather than throws on every one of those paths.
    /// </summary>
    /// <param name="customerExternalId">The customer's PSID, as seen on the inbound message.</param>
    /// <param name="pageAccessToken">Decrypted immediately before the call and never logged.</param>
    Task<string?> GetUserNameAsync(
        string customerExternalId,
        string pageAccessToken,
        CancellationToken ct = default);
}
