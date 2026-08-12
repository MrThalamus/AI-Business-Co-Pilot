using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Marketing;

namespace Dordam.Domain.Modules.Conversations;

/// <summary>
/// A comment left on a published post, together with how the co-pilot classified and handled it.
/// Routine questions get an auto-reply; anything else is held as a suggestion for the owner.
/// </summary>
public class Comment : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public Guid PostId { get; set; }

    public Post Post { get; set; } = null!;

    /// <summary>Set when the comment is about a specific product, which is what feeds the waitlist.</summary>
    public Guid? ProductId { get; set; }

    public Product? Product { get; set; }

    // --- as it arrived from the webhook ---

    public string ExternalCommentId { get; set; } = null!;

    public string AuthorExternalId { get; set; } = null!;

    public string? AuthorName { get; set; }

    public string Text { get; set; } = null!;

    public DateTimeOffset ReceivedAtUtc { get; set; }

    // --- how the co-pilot handled it ---

    public CommentIntent Intent { get; set; }

    public CommentStatus Status { get; set; }

    /// <summary>Below the configured threshold the comment is flagged instead of auto-answered.</summary>
    public double? IntentConfidence { get; set; }

    /// <summary>Draft shown to the owner when the comment is flagged rather than auto-replied.</summary>
    public string? SuggestedReply { get; set; }

    public string? SentReply { get; set; }

    public bool WasAutoReplied { get; set; }

    public DateTimeOffset? RepliedAtUtc { get; set; }
}
