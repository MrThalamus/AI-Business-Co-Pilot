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
