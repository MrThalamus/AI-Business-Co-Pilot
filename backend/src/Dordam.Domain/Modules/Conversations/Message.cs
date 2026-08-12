using Dordam.Domain.Common;
using Dordam.Domain.Enums;

namespace Dordam.Domain.Modules.Conversations;

/// <summary>
/// A single message inside a <see cref="Conversation"/>. Outbound messages record whether the AI
/// wrote them and whether the owner signed off, so the audit trail survives.
/// </summary>
public class Message : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Guid ConversationId { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public string? ExternalMessageId { get; set; }

    public MessageDirection Direction { get; set; }

    public MessageAuthor Author { get; set; }

    public string Text { get; set; } = null!;

    public bool IsAiGenerated { get; set; }

    /// <summary>True when an owner explicitly approved this before it was sent.</summary>
    public bool OwnerApproved { get; set; }

    public DateTimeOffset SentAtUtc { get; set; }
}
