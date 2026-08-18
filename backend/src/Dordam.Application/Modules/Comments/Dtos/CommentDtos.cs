using System.ComponentModel.DataAnnotations;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Comments.Dtos;

public class CommentResponse
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public Guid? ProductId { get; set; }

    public string? ProductName { get; set; }

    public string? AuthorName { get; set; }

    public string Text { get; set; } = null!;

    public CommentIntent Intent { get; set; }

    public CommentStatus Status { get; set; }

    public double? IntentConfidence { get; set; }

    public string? SuggestedReply { get; set; }

    public string? SentReply { get; set; }

    public bool WasAutoReplied { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public DateTimeOffset? RepliedAtUtc { get; set; }
}

/// <summary>The exact text to post — same reasoning as SendReplyRequest in the DM inbox.</summary>
public class PostCommentReplyRequest
{
    [Required]
    [MaxLength(4000)]
    public string Text { get; set; } = null!;
}

public class SetPostAutoReplyRequest
{
    public bool Enabled { get; set; }

    [MaxLength(500)]
    public string? Instructions { get; set; }
}

/// <summary>Re-runs classification/suggestion for a comment, optionally in a different language.</summary>
public class ReclassifyCommentRequest
{
    /// <summary>bangla, banglish, or english. Null uses the business's default language.</summary>
    [RegularExpression("^(bangla|banglish|english)$")]
    public string? Language { get; set; }
}
