using System.ComponentModel.DataAnnotations;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Marketing.Dtos;

/// <summary>Owner edits to the generated caption before approving it.</summary>
public class ApprovePostRequest
{
    /// <summary>
    /// Leave null to approve the generated caption unchanged; supply text to approve an edited
    /// version. Either way what publishes is exactly what came back from this call.
    /// </summary>
    [MaxLength(4000)]
    public string? EditedCaption { get; set; }
}

public class RejectPostRequest
{
    [MaxLength(1000)]
    public string? Reason { get; set; }
}

public class GenerateCaptionRequest
{
    /// <summary>
    /// bangla, banglish, or english. Leave null to use the business's default language (Settings);
    /// set it to override just this one caption.
    /// </summary>
    [RegularExpression("^(bangla|banglish|english)$")]
    public string? Language { get; set; }
}

/// <summary>
/// Turns comment auto-reply on or off for this specific post. Off by default even when set —
/// only routine intents at sufficient confidence ever auto-post; see CommentService.
/// </summary>
public class SetCommentAutoReplyRequest
{
    public bool Enabled { get; set; }

    [MaxLength(500)]
    public string? Instructions { get; set; }
}

public class PostResponse
{
    public Guid Id { get; set; }

    public Guid? ProductId { get; set; }

    public string? ProductName { get; set; }

    public string RawImageUrl { get; set; } = null!;

    public string? RefinedImageUrl { get; set; }

    /// <summary>False when refinement was skipped — the owner is looking at the raw photo.</summary>
    public bool ImageWasRefined { get; set; }

    public string? GeneratedCaption { get; set; }

    /// <summary>What the owner approved. Null until they do.</summary>
    public string? FinalCaption { get; set; }

    public PostStatus Status { get; set; }

    public SocialPlatform Platform { get; set; }

    public DateTimeOffset? ApprovedAtUtc { get; set; }

    public DateTimeOffset? PublishedAtUtc { get; set; }

    public string? ExternalPostId { get; set; }

    public string? FailureReason { get; set; }

    public bool CommentAutoReplyEnabled { get; set; }

    public string? CommentAutoReplyInstructions { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
