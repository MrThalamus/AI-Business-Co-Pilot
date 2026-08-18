using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Comments.Services;

/// <summary>
/// Comment handling. Unlike the DM inbox (always suggest-only), a comment CAN post automatically —
/// but only when the post's own <c>CommentAutoReplyEnabled</c> is on, the intent is routine, and
/// confidence clears the bar. Complaint/Ambiguous/Other and anything under-confident always flag
/// for the owner regardless of that setting; see <see cref="ClassifyAsync"/> for the one place
/// that decision is made.
/// </summary>
public class CommentService(
    IDordamDbContext db,
    ITenantProvider tenant,
    ICommentClassifier classifier,
    ICommentReplier replier,
    ITokenProtector tokenProtector) : ICommentService
{
    private const int MaxPageSize = 100;

    private const int StyleSampleCount = 5;

    /// <summary>Same bar Phase 3's DM drafting uses — a confidence below this always escalates.</summary>
    private const double EscalationConfidenceThreshold = 0.5;

    /// <summary>Intents routine enough to ever be auto-reply eligible. Anything else always flags.</summary>
    private static readonly HashSet<CommentIntent> RoutineIntents =
    [
        CommentIntent.Price, CommentIntent.Availability, CommentIntent.Delivery, CommentIntent.OrderRequest,
    ];

    public async Task<Result<PagedResult<CommentResponse>>> ListAsync(
        int page,
        int pageSize,
        CommentStatus? status,
        Guid? postId,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PagedResult<CommentResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.Comments.AsNoTracking().Include(c => c.Product).AsQueryable();

        if (status is { } wantedStatus)
        {
            query = query.Where(c => c.Status == wantedStatus);
        }

        if (postId is { } wantedPost)
        {
            query = query.Where(c => c.PostId == wantedPost);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            // Flagged comments first, then newest — same reasoning as the inbox list.
            .OrderByDescending(c => c.Status == CommentStatus.FlaggedForOwner)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result<PagedResult<CommentResponse>>.Success(new PagedResult<CommentResponse>
        {
            Items = [.. items.Select(ToResponse)],
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<CommentResponse>> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var comment = await db.Comments.AsNoTracking()
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return comment is null
            ? Result<CommentResponse>.Failure(ResultError.NotFound, "Comment not found.")
            : Result<CommentResponse>.Success(ToResponse(comment));
    }

    public async Task<Result<CommentResponse>> ClassifyAsync(
        Guid id, string? language = null, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var comment = await db.Comments
            .Include(c => c.Post)
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (comment is null)
        {
            return Result<CommentResponse>.Failure(ResultError.NotFound, "Comment not found.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var styleSamples = await db.OwnerStyleSamples
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(StyleSampleCount)
            .Select(s => s.SampleText)
            .ToListAsync(ct);

        CommentClassificationResult result;

        try
        {
            result = await classifier.ClassifyAsync(
                new CommentClassificationRequest(
                    BusinessName: business.BusinessName,
                    ProductName: comment.Product?.Name,
                    ProductDescription: comment.Product?.Description,
                    Price: comment.Product?.Price,
                    InStock: comment.Product is null
                        ? null
                        : comment.Product.StockStatus == StockStatus.InStock,
                    NegotiationEnabled: business.NegotiationEnabled,
                    CommentText: comment.Text,
                    OwnerInstructions: comment.Post.CommentAutoReplyInstructions,
                    OwnerStyleSamples: styleSamples,
                    PreferredLanguage: language ?? business.PreferredLanguage),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Left as Received — the comment can be reclassified later, and there is nothing
            // stale to protect the way a regenerated draft would need to be.
            return Result<CommentResponse>.Failure(
                ResultError.Unavailable,
                "The comment service is not available right now. Try again in a moment.");
        }

        var intent = ParseIntent(result.Intent);

        comment.Intent = intent;
        comment.IntentConfidence = result.Confidence;
        comment.SuggestedReply = result.Reply;

        await MaybeAddToWaitlistAsync(businessId, comment, intent, ct);

        var eligibleForAutoReply = comment.Post.CommentAutoReplyEnabled
            && RoutineIntents.Contains(intent)
            && !result.RequiresEscalation
            && result.Confidence >= EscalationConfidenceThreshold;

        if (!eligibleForAutoReply)
        {
            comment.Status = CommentStatus.FlaggedForOwner;

            await db.SaveChangesAsync(ct);

            return Result<CommentResponse>.Success(ToResponse(comment));
        }

        var (pageToken, preconditionFailure) = await ResolvePageTokenAsync(business, ct);

        if (preconditionFailure is not null)
        {
            // No Page connected / token expired / undecryptable — the auto-reply attempt simply
            // cannot happen. Falls back to flagged exactly like a Graph-call failure below; the
            // owner's queue is where this always ends up when it cannot be posted automatically.
            comment.Status = CommentStatus.FlaggedForOwner;

            await db.SaveChangesAsync(ct);

            return Result<CommentResponse>.Success(ToResponse(comment));
        }

        var sendResult = await replier.ReplyAsync(
            new ReplyToCommentRequest(pageToken!, comment.ExternalCommentId, result.Reply), ct);

        if (!sendResult.Success)
        {
            if (sendResult.TokenRejected)
            {
                business.PageTokenIsValid = false;
            }

            // Posting failed — this is exactly what the owner's flagged queue is for. Falling
            // back to a flag rather than losing the classification.
            comment.Status = CommentStatus.FlaggedForOwner;

            await db.SaveChangesAsync(ct);

            return Result<CommentResponse>.Success(ToResponse(comment));
        }

        comment.Status = CommentStatus.AutoReplied;
        comment.WasAutoReplied = true;
        comment.SentReply = result.Reply;
        comment.RepliedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return Result<CommentResponse>.Success(ToResponse(comment));
    }

    public async Task<Result<CommentResponse>> ReplyAsync(
        Guid id,
        PostCommentReplyRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var comment = await db.Comments
            .Include(c => c.Post)
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (comment is null)
        {
            return Result<CommentResponse>.Failure(ResultError.NotFound, "Comment not found.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var (pageToken, preconditionFailure) = await ResolvePageTokenAsync(business, ct);

        if (preconditionFailure is not null)
        {
            return Result<CommentResponse>.Failure(preconditionFailure.Error, preconditionFailure.Message!);
        }

        var text = request.Text.Trim();

        var result = await replier.ReplyAsync(
            new ReplyToCommentRequest(pageToken!, comment.ExternalCommentId, text), ct);

        if (!result.Success)
        {
            if (result.TokenRejected)
            {
                business.PageTokenIsValid = false;
                await db.SaveChangesAsync(ct);
            }

            // A precondition failure (no Page, expired token) is a 400 the owner can act on;
            // this is Facebook itself refusing the call, which is the transient, 503 case.
            return Result<CommentResponse>.Failure(
                ResultError.Unavailable, result.FailureReason ?? "Could not post the reply.");
        }

        comment.Status = CommentStatus.OwnerReplied;
        comment.SentReply = text;
        comment.WasAutoReplied = false;
        comment.RepliedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return Result<CommentResponse>.Success(ToResponse(comment));
    }

    public async Task<Result<CommentResponse>> IgnoreAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<CommentResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var comment = await db.Comments
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (comment is null)
        {
            return Result<CommentResponse>.Failure(ResultError.NotFound, "Comment not found.");
        }

        comment.Status = CommentStatus.Ignored;

        await db.SaveChangesAsync(ct);

        return Result<CommentResponse>.Success(ToResponse(comment));
    }

    /// <summary>
    /// The token-check block every Graph-writing path in this codebase repeats — identical
    /// validation to InboxService.SendReplyAsync and PostService.PublishAsync. Returns a
    /// Validation-typed failure for anything the owner can act on (no Page, expired token,
    /// undecryptable token) so a caller that surfaces it to the owner gets the right HTTP status —
    /// distinct from a Graph-call failure, which is the transient/Unavailable case handled by the
    /// caller after actually attempting the send.
    /// </summary>
    private async Task<(string? Token, Result<CommentResponse>? PreconditionFailure)> ResolvePageTokenAsync(
        Business business, CancellationToken ct)
    {
        if (business.FacebookPageId is null || business.EncryptedPageAccessToken is null)
        {
            return (null, Result<CommentResponse>.Failure(
                ResultError.Validation, "No Facebook Page is connected. Connect a Page before replying."));
        }

        if (!business.PageTokenIsValid)
        {
            return (null, Result<CommentResponse>.Failure(
                ResultError.Validation,
                "The Facebook Page connection has expired. Reconnect the Page and try again."));
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            // Saved immediately here rather than left for the caller: this failure mode has no
            // TokenRejected flag for a caller to key a save off of, unlike a Graph-rejected token.
            business.PageTokenIsValid = false;
            await db.SaveChangesAsync(ct);

            return (null, Result<CommentResponse>.Failure(
                ResultError.Validation,
                "The stored Page token could not be read. Reconnect the Page and try again."));
        }

        return (pageToken, null);
    }

    /// <summary>
    /// The restock tie-in: someone asking whether an out-of-stock product is available is exactly
    /// who module 6 wants tagged. The unique (BusinessId, ProductId, Platform, CustomerExternalId)
    /// index on InquiryContact means asking twice never duplicates the waitlist entry.
    /// </summary>
    private async Task MaybeAddToWaitlistAsync(
        Guid businessId, Comment comment, CommentIntent intent, CancellationToken ct)
    {
        if (comment.Product is null
            || comment.Product.StockStatus != StockStatus.OutOfStock
            || intent is not (CommentIntent.Availability or CommentIntent.OrderRequest))
        {
            return;
        }

        var alreadyWaiting = await db.InquiryContacts.AnyAsync(
            i => i.ProductId == comment.Product.Id
                && i.Platform == SocialPlatform.Facebook
                && i.CustomerExternalId == comment.AuthorExternalId,
            ct);

        if (alreadyWaiting)
        {
            return;
        }

        db.InquiryContacts.Add(new InquiryContact
        {
            BusinessId = businessId,
            ProductId = comment.Product.Id,
            Platform = SocialPlatform.Facebook,
            CustomerExternalId = comment.AuthorExternalId,
            CustomerName = comment.AuthorName,
            SourceCommentId = comment.Id,
            InquiredAtUtc = DateTimeOffset.UtcNow,
            WantsRestockAlert = true,
        });
    }

    private static CommentIntent ParseIntent(string? intent) => intent?.ToLowerInvariant() switch
    {
        "price" => CommentIntent.Price,
        "availability" => CommentIntent.Availability,
        "delivery" => CommentIntent.Delivery,
        "order_request" => CommentIntent.OrderRequest,
        "complaint" => CommentIntent.Complaint,
        "ambiguous" => CommentIntent.Ambiguous,
        _ => CommentIntent.Other,
    };

    private static CommentResponse ToResponse(Comment comment) => new()
    {
        Id = comment.Id,
        PostId = comment.PostId,
        ProductId = comment.ProductId,
        ProductName = comment.Product?.Name,
        AuthorName = comment.AuthorName,
        Text = comment.Text,
        Intent = comment.Intent,
        Status = comment.Status,
        IntentConfidence = comment.IntentConfidence,
        SuggestedReply = comment.SuggestedReply,
        SentReply = comment.SentReply,
        WasAutoReplied = comment.WasAutoReplied,
        ReceivedAtUtc = comment.ReceivedAtUtc,
        RepliedAtUtc = comment.RepliedAtUtc,
    };
}
