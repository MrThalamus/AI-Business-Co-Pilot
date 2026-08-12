using Dordam.Domain.Common;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Marketing;

namespace Dordam.Domain.Modules.Businesses;

/// <summary>
/// The tenant root. Every other row in the system hangs off exactly one Business, and the owner's
/// login lives here too — one seller, one account, one Facebook Page connection.
/// </summary>
public class Business : BaseEntity
{
    // --- owner account: the subject of the JWT ---

    public string OwnerName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    // --- business profile ---

    public string BusinessName { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; } = true;

    // --- Meta connection ---
    // The page access token is encrypted at rest, never logged, and never serialized to the
    // frontend. Only the backend decrypts it, immediately before a Graph API call.

    public string? FacebookPageId { get; set; }

    public string? FacebookPageName { get; set; }

    public string? EncryptedPageAccessToken { get; set; }

    public DateTimeOffset? PageTokenExpiresAtUtc { get; set; }

    /// <summary>Flipped false when the Graph API rejects the token, which prompts a reconnect.</summary>
    public bool PageTokenIsValid { get; set; }

    public string? InstagramAccountId { get; set; }

    public string? WhatsAppPhoneNumberId { get; set; }

    // --- module switches: the co-pilot fits the business, not the other way round ---

    public bool NegotiationEnabled { get; set; }

    public bool CommentAutoReplyEnabled { get; set; }

    public bool DmAutoReplyEnabled { get; set; }

    /// <summary>Set once the owner has completed tone calibration.</summary>
    public DateTimeOffset? StyleCalibratedAtUtc { get; set; }

    // --- navigation ---

    public ICollection<Product> Products { get; set; } = [];

    public ICollection<Post> Posts { get; set; } = [];

    public ICollection<Conversation> Conversations { get; set; } = [];

    public ICollection<OwnerStyleSample> StyleSamples { get; set; } = [];
}
