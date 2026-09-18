using Dordam.Domain.Common;
using Dordam.Domain.Enums;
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

    /// <summary>
    /// Null for an account that has only ever signed in with Google — there is no password to
    /// verify, and <see cref="Auth.Services.AuthService.LoginAsync"/> checks this before ever
    /// calling the hasher rather than trying to verify a password against a hash that isn't one.
    /// </summary>
    public string? PasswordHash { get; set; }

    /// <summary>
    /// Google's stable subject id for this account, once linked. Looked up by email first (see
    /// AuthService.GoogleSignInAsync), so this is what stops a second Google account from ever
    /// quietly taking over a business it does not already own — a mismatch here is refused, not
    /// overwritten.
    /// </summary>
    public string? GoogleId { get; set; }

    /// <summary>
    /// True the moment Google vouches for the email (sign-up or a later linked sign-in) — Google
    /// has already done that verification, so there is nothing for this app to re-check. False by
    /// default for a fresh email/password registration until it completes its own verification.
    /// </summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>
    /// Always <see cref="UserRole.Owner"/> for a business that registered itself — only the
    /// admin seed at startup ever creates an <see cref="UserRole.Admin"/> row.
    /// </summary>
    public UserRole Role { get; set; } = UserRole.Owner;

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

    /// <summary>
    /// Null is the normal case: a Page token derived from a long-lived user token does not expire.
    /// Do not populate this with a guessed date — <see cref="PageTokenIsValid"/> is the real
    /// signal, and a synthetic expiry would force reconnects nobody needs.
    /// </summary>
    public DateTimeOffset? PageTokenExpiresAtUtc { get; set; }

    /// <summary>Flipped false when the Graph API rejects the token, which prompts a reconnect.</summary>
    public bool PageTokenIsValid { get; set; }

    /// <summary>Which Facebook account connected the Page, for detecting an account switch.</summary>
    public string? FacebookUserId { get; set; }

    public DateTimeOffset? PageConnectedAtUtc { get; set; }

    public string? InstagramAccountId { get; set; }

    public string? WhatsAppPhoneNumberId { get; set; }

    // --- billing ---

    /// <summary>
    /// Free by default for every new sign-up. Restock and Price Negotiation are Pro-only in
    /// their entirety — see PlanGate.RequirePro's call sites in RestockService and
    /// NegotiationService, and the Products create/update gate for the negotiation-bound fields
    /// specifically. Until a real payment gateway is wired up, the only way this changes is the
    /// platform admin's manual grant (AdminController's PATCH .../plan) after verifying payment
    /// out of band — see AdminOverviewService.SetPlanTierAsync.
    /// </summary>
    public PlanTier PlanTier { get; set; } = PlanTier.Free;

    /// <summary>Null until an admin has ever changed this business's plan.</summary>
    public DateTimeOffset? PlanUpdatedAtUtc { get; set; }

    // --- module switches: the co-pilot fits the business, not the other way round ---

    public bool NegotiationEnabled { get; set; }

    public bool CommentAutoReplyEnabled { get; set; }

    public bool DmAutoReplyEnabled { get; set; }

    /// <summary>
    /// 0-1 — the drafter's own confidence must clear this before a whitelisted, non-escalating
    /// reply is sent without the owner ever seeing it. Defaults high on purpose: start strict,
    /// let the owner watch <see cref="Modules.Conversations.AutoSentMessageLog"/> for a while, then
    /// lower it once they trust the pattern — not tuned for auto-send volume on day one.
    /// </summary>
    public double DmAutoReplyConfidenceThreshold { get; set; } = 0.95;

    /// <summary>Set once the owner has completed tone calibration.</summary>
    public DateTimeOffset? StyleCalibratedAtUtc { get; set; }

    /// <summary>
    /// "bangla", "banglish", or "english" — the default register for every AI generation point
    /// (captions, DM drafts, comment replies, negotiation phrasing). A single per-request override
    /// (e.g. Marketing's per-post language, Inbox's per-regenerate language) beats this default for
    /// that one call only; nothing changes this value except the owner explicitly saving it.
    /// </summary>
    public string PreferredLanguage { get; set; } = "banglish";

    // --- navigation ---

    public ICollection<Product> Products { get; set; } = [];

    public ICollection<Post> Posts { get; set; } = [];

    public ICollection<Conversation> Conversations { get; set; } = [];

    public ICollection<OwnerStyleSample> StyleSamples { get; set; } = [];

    /// <summary>
    /// One definition of "connected", so the profile response and the integration status endpoint
    /// cannot drift apart and tell the owner two different things.
    /// </summary>
    public bool IsFacebookConnected =>
        FacebookPageId is not null && EncryptedPageAccessToken is not null && PageTokenIsValid;

    /// <summary>
    /// Erases every field this Facebook connection wrote — the one place that list is kept, so an
    /// owner-initiated disconnect and a Meta-initiated data deletion request can never clear a
    /// different set of fields from each other. Leaves everything else on the business (its own
    /// login, products, negotiation history) untouched: that data belongs to the seller, not to
    /// the Facebook relationship, and neither disconnect flow is a request to erase it.
    /// </summary>
    public void ClearFacebookConnection()
    {
        FacebookPageId = null;
        FacebookPageName = null;
        EncryptedPageAccessToken = null;
        PageTokenExpiresAtUtc = null;
        PageTokenIsValid = false;
        FacebookUserId = null;
        PageConnectedAtUtc = null;
        InstagramAccountId = null;
    }
}
