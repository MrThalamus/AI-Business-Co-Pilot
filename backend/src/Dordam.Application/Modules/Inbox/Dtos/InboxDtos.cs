using System.ComponentModel.DataAnnotations;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Inbox.Dtos;

public class ConversationResponse
{
    public Guid Id { get; set; }

    public SocialPlatform Platform { get; set; }

    public string? CustomerName { get; set; }

    public Guid? ProductId { get; set; }

    public string? ProductName { get; set; }

    public ConversationStatus Status { get; set; }

    public bool RequiresOwnerAttention { get; set; }

    public string? EscalationReason { get; set; }

    /// <summary>What the AI last suggested. Null until a draft has been generated at least once.</summary>
    public string? SuggestedReply { get; set; }

    public double? DraftConfidence { get; set; }

    public DateTimeOffset? DraftGeneratedAtUtc { get; set; }

    /// <summary>The drafter's own classification for the last draft — see Conversation.DraftCategory.</summary>
    public string? DraftCategory { get; set; }

    public bool? DraftIsAutoReplyEligible { get; set; }

    /// <summary>
    /// The customer's own most recent inbound message — populated on the list endpoint so a
    /// reviewer (Approvals, the dashboard) can see what they are actually responding to without an
    /// extra round trip into the conversation itself. Null on responses that already carry the full
    /// message history (e.g. the conversation detail endpoint), where it would be redundant.
    /// </summary>
    public string? LastInboundMessageText { get; set; }

    public DateTimeOffset? LastMessageAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class MessageResponse
{
    public Guid Id { get; set; }

    public MessageDirection Direction { get; set; }

    public MessageAuthor Author { get; set; }

    public string Text { get; set; } = null!;

    public bool IsAiGenerated { get; set; }

    public DateTimeOffset SentAtUtc { get; set; }
}

public class ConversationDetailResponse
{
    public ConversationResponse Conversation { get; set; } = null!;

    public IReadOnlyList<MessageResponse> Messages { get; set; } = [];
}

/// <summary>
/// The exact text to send. Deliberately not "send whatever is currently cached" — the owner is
/// approving what is on their screen at the moment they click send, not a value that could have
/// changed underneath them if a regeneration raced in behind their back.
/// </summary>
public class SendReplyRequest
{
    [Required]
    [MaxLength(4000)]
    public string Text { get; set; } = null!;
}

/// <summary>Regenerates the draft, optionally in a different language than the business default.</summary>
public class GenerateDraftRequest
{
    /// <summary>bangla, banglish, or english. Null uses the business's default language.</summary>
    [RegularExpression("^(bangla|banglish|english)$")]
    public string? Language { get; set; }
}

/// <summary>
/// The owner naming (or renaming) the customer by hand — the one path that always works,
/// unlike the automatic Graph lookup, which Meta refuses for most PSIDs regardless of the
/// Page's granted scopes. Blank clears it back to the generic "Customer #…" fallback.
/// </summary>
public class SetCustomerNameRequest
{
    [MaxLength(200)]
    public string? Name { get; set; }
}

/// <summary>
/// One row of the auto-send audit trail — what DM auto-reply sent to a real customer without the
/// owner reviewing it first. Read-only: nothing about this list is actionable, it exists so the
/// owner can watch the pattern before trusting it further.
/// </summary>
public class AutoSentMessageLogResponse
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public string? CustomerName { get; set; }

    public string InboundText { get; set; } = null!;

    public string Language { get; set; } = null!;

    public string Category { get; set; } = null!;

    public double Confidence { get; set; }

    public string SentReply { get; set; } = null!;

    public DateTimeOffset SentAtUtc { get; set; }
}
