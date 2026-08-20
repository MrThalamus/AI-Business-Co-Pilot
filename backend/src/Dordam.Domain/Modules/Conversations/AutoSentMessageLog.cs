using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Conversations;

/// <summary>
/// One record of a DM reply the co-pilot sent to a real customer without the owner reviewing it
/// first — the audit trail <see cref="Businesses.Business.DmAutoReplyEnabled"/> exists to make
/// safe. Written only from <see cref="Inbox.Services.InboxService"/>'s auto-send path; never
/// updated afterward.
/// </summary>
public class AutoSentMessageLog : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Guid ConversationId { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public string CustomerExternalId { get; set; } = null!;

    /// <summary>The customer message this reply was drafted for.</summary>
    public string InboundText { get; set; } = null!;

    /// <summary>bangla, banglish, or english — whatever register the reply was actually written in.</summary>
    public string Language { get; set; } = null!;

    /// <summary>The whitelisted category the drafter classified this message as.</summary>
    public string Category { get; set; } = null!;

    /// <summary>The drafter's own confidence, 0-1, at the moment this was sent.</summary>
    public double Confidence { get; set; }

    public string SentReply { get; set; } = null!;

    public DateTimeOffset SentAtUtc { get; set; }
}
