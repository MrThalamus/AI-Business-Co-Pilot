using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Comments.Services;

/// <summary>
/// Comment handling: classify, auto-reply when eligible, flag otherwise. The one place the
/// auto-reply decision is made — see <see cref="ClassifyAsync"/> — so the webhook ingest path and
/// any manual reclassification go through the identical gate.
/// </summary>
public interface ICommentService
{
    Task<Result<PagedResult<CommentResponse>>> ListAsync(
        int page,
        int pageSize,
        CommentStatus? status,
        Guid? postId,
        CancellationToken ct = default);

    Task<Result<CommentResponse>> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Classifies the comment and either posts an auto-reply immediately (when the post has
    /// auto-reply on, the intent is routine, and confidence clears the bar) or caches a suggested
    /// reply and flags it for the owner. Called by the webhook ingest path right after a comment
    /// is stored, and safe to call again to reclassify.
    /// </summary>
    /// <param name="language">
    /// bangla, banglish, or english. Null uses the business's default language — pass a value to
    /// override just this one reclassification (e.g. an owner-triggered "regenerate").
    /// </param>
    Task<Result<CommentResponse>> ClassifyAsync(Guid id, string? language = null, CancellationToken ct = default);

    /// <summary>The only other path that can post to Facebook — always an explicit owner call.</summary>
    Task<Result<CommentResponse>> ReplyAsync(
        Guid id,
        PostCommentReplyRequest request,
        CancellationToken ct = default);

    /// <summary>A flagged comment the owner decides needs no reply at all.</summary>
    Task<Result<CommentResponse>> IgnoreAsync(Guid id, CancellationToken ct = default);
}
