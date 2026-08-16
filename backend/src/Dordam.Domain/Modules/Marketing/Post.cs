using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;

namespace Dordam.Domain.Modules.Marketing;

/// <summary>
/// One trip through the content pipeline: raw photo in, refined image plus generated caption out,
/// owner approval in the middle, published post at the end. Nothing moves past
/// <see cref="PostStatus.AwaitingApproval"/> without an explicit owner decision.
/// </summary>
public class Post : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public Guid? ProductId { get; set; }

    public Product? Product { get; set; }

    // --- content ---

    public string RawImageUrl { get; set; } = null!;

    public string? RefinedImageUrl { get; set; }

    /// <summary>
    /// False when refinement was skipped rather than applied. Recorded so the approval screen can
    /// tell the owner they are looking at their raw photo, instead of implying it was processed.
    /// </summary>
    public bool ImageWasRefined { get; set; }

    /// <summary>Which service refined the image, for the audit trail.</summary>
    public string? ImageRefinementProvider { get; set; }

    /// <summary>What the model wrote.</summary>
    public string? GeneratedCaption { get; set; }

    /// <summary>What the owner approved, after any edits. This is what actually publishes.</summary>
    public string? FinalCaption { get; set; }

    // --- workflow ---

    public PostStatus Status { get; set; }

    public SocialPlatform Platform { get; set; }

    public DateTimeOffset? ApprovedAtUtc { get; set; }

    public DateTimeOffset? PublishedAtUtc { get; set; }

    /// <summary>Graph API post id, once published.</summary>
    public string? ExternalPostId { get; set; }

    public string? FailureReason { get; set; }

    // --- comment auto-reply, configured per post ---
    // Off by default. Even when on, only routine intents (price/availability/delivery/order) at
    // sufficient confidence ever auto-post — a complaint or anything ambiguous always flags for
    // the owner regardless of this setting. See CommentService for the actual gate.

    public bool CommentAutoReplyEnabled { get; set; }

    /// <summary>Optional guidance folded into the classification prompt for this post's comments.</summary>
    public string? CommentAutoReplyInstructions { get; set; }

    public ICollection<Comment> Comments { get; set; } = [];
}
