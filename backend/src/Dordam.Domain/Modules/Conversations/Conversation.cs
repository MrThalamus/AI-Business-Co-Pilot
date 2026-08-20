using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Negotiations;

namespace Dordam.Domain.Modules.Conversations;

/// <summary>
/// One DM thread with one customer on one platform. Messenger, Instagram and WhatsApp all land
/// here, which is what makes the inbox unified rather than three separate views.
/// </summary>
public class Conversation : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public SocialPlatform Platform { get; set; }

    /// <summary>Thread id as the platform knows it, unique per business and platform.</summary>
    public string ExternalThreadId { get; set; } = null!;

    public string CustomerExternalId { get; set; } = null!;

    public string? CustomerName { get; set; }

    // --- state ---

    public ConversationStatus Status { get; set; }

    /// <summary>True when the thread is sitting in the owner's flagged queue.</summary>
    public bool RequiresOwnerAttention { get; set; }

    /// <summary>Why it escalated — refund, dispute, low AI confidence.</summary>
    public string? EscalationReason { get; set; }

    /// <summary>Product the thread is about, when it can be pinned to one.</summary>
    public Guid? ProductId { get; set; }

    public Product? Product { get; set; }

    public DateTimeOffset? LastMessageAtUtc { get; set; }

    // --- cached AI draft ---
    // A not-yet-sent suggestion lives here rather than as a Message row, because a Message
    // represents something that already happened (SentAtUtc is not nullable). Always overwritten
    // on regeneration, even when escalating, so the owner has a starting point to edit.

    public string? SuggestedReply { get; set; }

    public double? DraftConfidence { get; set; }

    public DateTimeOffset? DraftGeneratedAtUtc { get; set; }

    /// <summary>Which prompt version wrote it, for tuning later — mirrors CaptionPrompt.Version.</summary>
    public string? DraftPromptVersion { get; set; }

    /// <summary>
    /// The drafter's own classification for the last draft — greeting, complaint, negotiation,
    /// etc. Kept even when nothing auto-sent, so the owner (or a diagnosing developer) can see why
    /// a given message didn't qualify without re-deriving it from logs.
    /// </summary>
    public string? DraftCategory { get; set; }

    /// <summary>Whether the drafter itself thought this was auto-reply eligible — one of several
    /// gates AutoReplyDecisionEngine applies, not the final word on its own.</summary>
    public bool? DraftIsAutoReplyEligible { get; set; }

    // --- navigation ---

    public ICollection<Message> Messages { get; set; } = [];

    public ICollection<Negotiation> Negotiations { get; set; } = [];
}
