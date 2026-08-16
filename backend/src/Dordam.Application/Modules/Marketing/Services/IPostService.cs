using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Marketing.Dtos;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Marketing.Services;

public interface IPostService
{
    Task<Result<PagedResult<PostResponse>>> ListAsync(
        int page,
        int pageSize,
        PostStatus? status,
        CancellationToken ct = default);

    Task<Result<PostResponse>> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Opens a post's image for streaming back to the owner. Tenant-scoped, so a post id from
    /// another seller resolves to nothing.
    /// </summary>
    /// <param name="variant">"raw" or "refined"; refined falls back to raw when none exists.</param>
    Task<Result<PostImage>> OpenImageAsync(
        Guid id,
        string variant,
        CancellationToken ct = default);

    /// <summary>Step 1 — the owner uploads a raw photo. Creates a draft; nothing is generated yet.</summary>
    Task<Result<PostResponse>> CreateDraftAsync(
        Guid? productId,
        Stream photo,
        string fileName,
        string contentType,
        CancellationToken ct = default);

    /// <summary>Step 2 — refine the image and write a caption. Repeatable until approved.</summary>
    Task<Result<PostResponse>> GenerateAsync(
        Guid id,
        GenerateCaptionRequest request,
        CancellationToken ct = default);

    /// <summary>Step 3 — the owner's decision. Nothing reaches a Page without passing through here.</summary>
    Task<Result<PostResponse>> ApproveAsync(
        Guid id,
        ApprovePostRequest request,
        CancellationToken ct = default);

    Task<Result<PostResponse>> RejectAsync(
        Guid id,
        RejectPostRequest request,
        CancellationToken ct = default);

    /// <summary>Step 4 — publish what was approved, verbatim.</summary>
    Task<Result<PostResponse>> PublishAsync(Guid id, CancellationToken ct = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Turns comment auto-reply on/off for this specific post. See CommentService.</summary>
    Task<Result<PostResponse>> SetCommentAutoReplyAsync(
        Guid id,
        SetCommentAutoReplyRequest request,
        CancellationToken ct = default);
}

/// <param name="Content">The image bytes; the caller disposes.</param>
/// <param name="ContentType">Derived from the stored extension.</param>
public record PostImage(Stream Content, string ContentType);
