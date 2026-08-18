using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Comment handling. Auto-reply is real here (unlike the DM inbox) but only when the linked
/// post's own toggle is on, the intent is routine, and confidence clears the bar — anything else
/// always lands here as <c>FlaggedForOwner</c>. See <c>CommentService.ClassifyAsync</c>.
/// </summary>
[Route("api/comments")]
[Authorize]
public class CommentsController(ICommentService comments) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<CommentResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] CommentStatus? status = null,
        [FromQuery] Guid? postId = null)
    {
        var result = await comments.ListAsync(page, pageSize, status, postId, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await comments.GetAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// The only path that posts to Facebook by owner request — always an explicit action,
    /// whether the comment was auto-reply-eligible or not.
    /// </summary>
    [HttpPost("{id:guid}/reply")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reply(
        Guid id, PostCommentReplyRequest request, CancellationToken ct)
    {
        var result = await comments.ReplyAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// Re-runs classification and the suggested reply for this comment, optionally in a different
    /// language than the business default — the same regenerate action Inbox and Marketing offer.
    /// </summary>
    [HttpPost("{id:guid}/reclassify")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reclassify(
        Guid id, ReclassifyCommentRequest request, CancellationToken ct)
    {
        var result = await comments.ClassifyAsync(id, request.Language, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpPost("{id:guid}/ignore")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ignore(Guid id, CancellationToken ct)
    {
        var result = await comments.IgnoreAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
