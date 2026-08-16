using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Marketing.Dtos;
using Dordam.Application.Modules.Marketing.Services;
using Dordam.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// The content pipeline: upload a photo, generate a caption, approve it, publish it.
///
/// Publishing is a separate call from approving on purpose — the owner's decision and the write
/// to their real audience are distinct actions, and only an approved post can be published.
/// </summary>
[Route("api/posts")]
[Authorize]
public class PostsController(IPostService posts) : ApiControllerBase
{
    /// <summary>Upload cap. Phone photos are large; anything past this is not a product photo.</summary>
    private const long MaxUploadBytes = 10 * 1024 * 1024;

    private static readonly string[] AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    [HttpGet]
    [ProducesResponseType<PagedResult<PostResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] PostStatus? status = null)
    {
        var result = await posts.ListAsync(page, pageSize, status, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await posts.GetAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Step 1 — upload a raw product photo. Creates a draft.</summary>
    [HttpPost]
    [RequestSizeLimit(MaxUploadBytes)]
    [ProducesResponseType<PostResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(
        IFormFile photo,
        CancellationToken ct,
        [FromForm] Guid? productId = null)
    {
        if (photo is null || photo.Length == 0)
        {
            return Problem(detail: "No photo was uploaded.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (photo.Length > MaxUploadBytes)
        {
            return Problem(
                detail: $"The photo is larger than the {MaxUploadBytes / (1024 * 1024)}MB limit.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // Content type is checked here and the extension again in storage — the declared type on
        // an upload is a claim, not a fact.
        if (!AllowedContentTypes.Contains(photo.ContentType))
        {
            return Problem(
                detail: $"Unsupported image type. Allowed: {string.Join(", ", AllowedContentTypes)}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = photo.OpenReadStream();

        var result = await posts.CreateDraftAsync(
            productId, stream, photo.FileName, photo.ContentType, ct);

        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : Problem(result);
    }

    /// <summary>
    /// Serves a post's image. Deliberately an authorized endpoint rather than static file
    /// serving: the files sit under a per-business folder, and serving that folder publicly
    /// would make one seller's product photos fetchable by anyone with the URL.
    /// </summary>
    [HttpGet("{id:guid}/image")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetImage(
        Guid id,
        CancellationToken ct,
        [FromQuery] string variant = "refined")
    {
        var result = await posts.OpenImageAsync(id, variant, ct);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        var image = result.Value!;

        return File(image.Content, image.ContentType);
    }

    /// <summary>Step 2 — refine the image and write a caption. Can be re-run until approved.</summary>
    [HttpPost("{id:guid}/generate")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Generate(
        Guid id,
        GenerateCaptionRequest request,
        CancellationToken ct)
    {
        var result = await posts.GenerateAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Step 3 — the owner approves, optionally with an edited caption.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        Guid id,
        ApprovePostRequest request,
        CancellationToken ct)
    {
        var result = await posts.ApproveAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(Guid id, RejectPostRequest request, CancellationToken ct)
    {
        var result = await posts.RejectAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Step 4 — publish the approved post to the connected Page.</summary>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var result = await posts.PublishAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await posts.DeleteAsync(id, ct);

        return result.IsSuccess ? NoContent() : Problem(result);
    }

    /// <summary>
    /// Turns comment auto-reply on/off for this specific post. Even when on, only routine
    /// intents at sufficient confidence ever auto-post — see CommentService.
    /// </summary>
    [HttpPatch("{id:guid}/comment-auto-reply")]
    [ProducesResponseType<PostResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetCommentAutoReply(
        Guid id, SetCommentAutoReplyRequest request, CancellationToken ct)
    {
        var result = await posts.SetCommentAutoReplyAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
