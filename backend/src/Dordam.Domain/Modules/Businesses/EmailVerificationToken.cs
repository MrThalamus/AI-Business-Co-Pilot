using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Businesses;

/// <summary>
/// One outstanding attempt to prove control of the email a business registered or is still using.
/// Same shape as <see cref="Integrations.FacebookConnectHandshake"/>'s nonce: only the SHA-256 of
/// the token is stored, so reading this table never hands out a usable link, and
/// <see cref="ConsumedAtUtc"/> makes a captured link dead after its first use. Rows are kept rather
/// than cleared after use or on resend — an append-only history of verification attempts, same as
/// this codebase's other audit-log tables.
/// </summary>
public class EmailVerificationToken : BaseEntity
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public string TokenHash { get; set; } = null!;

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public DateTimeOffset? ConsumedAtUtc { get; set; }

    public bool IsPending(DateTimeOffset now) => ConsumedAtUtc is null && ExpiresAtUtc > now;
}
