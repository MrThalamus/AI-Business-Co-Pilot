using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Comments.Services;

/// <summary>
/// Comment handling. Unlike the DM inbox (always suggest-only), a comment CAN post automatically —
/// but only when the post's own <c>CommentAutoReplyEnabled</c> is on, the intent is routine, and
/// confidence clears the bar. Complaint/Ambiguous/Other and anything under-confident always flag
/// for the owner regardless of that setting; see <see cref="ClassifyAsync"/> for the one place
/// that decision is made.
///
/// One intent never follows that path at all: a price comment on a negotiable product always moves
/// to a private message instead, regardless of the auto-reply toggle — see
/// <see cref="RouteToPrivateNegotiationAsync"/>. A public comment thread is visible to every other
/// buyer, and a negotiated price is exactly the kind of thing one buyer should not see another get.
/// </summary>
public class CommentService(
    IDordamDbContext db,
    ITenantProvider tenant,
    ICommentClassifier classifier,
    ICommentReplier replier,
    ICommentPrivateReplySender privateReplySender,
    IInboxService inbox,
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

        if (business.PlanTier != PlanTier.Pro)
        {
            var monthStart = UsageLimits.StartOfCurrentMonthUtc();

            // >= on DateTimeOffset filtered client-side — see PostService.GenerateAsync's
            // identical comment; SQLite (tests) cannot translate the comparison, PostgreSQL
            // (production) is unaffected either way.
            var occurredAtUtc = await db.AiUsageEvents
                .Where(e => e.BusinessId == businessId && e.Feature == UsageLimits.CommentClassify)
                .Select(e => e.OccurredAtUtc)
                .ToListAsync(ct);

            var usedThisMonth = occurredAtUtc.Count(d => d >= monthStart);

            if (usedThisMonth >= UsageLimits.FreeCommentClassificationsPerMonth)
            {
                // Best-effort caller (the webhook auto-classify path) just leaves the comment as
                // Received this time — CommentWebhookIngestService already discards this Result
                // and only reacts to a thrown exception. The explicit reclassify endpoint
                // surfaces this as a real 402 the owner can act on.
                return Result<CommentResponse>.Failure(
                    ResultError.PlanRequired,
                    $"You've used all {UsageLimits.FreeCommentClassificationsPerMonth} free comment "
                        + "classifications this month. Upgrade to Pro for unlimited comment handling.");
            }
        }

        db.AiUsageEvents.Add(new AiUsageEvent
        {
            BusinessId = businessId,
            Feature = UsageLimits.CommentClassify,
            OccurredAtUtc = DateTimeOffset.UtcNow,
        });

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

        var classifiedAtUtc = DateTimeOffset.UtcNow;

        db.PilotInteractionMetrics.Add(new PilotInteractionMetric
        {
            BusinessId = businessId,
            Channel = "comment",
            ConfidenceScore = result.Confidence,
            ResponseLatencyMs = (int)(classifiedAtUtc - comment.ReceivedAtUtc).TotalMilliseconds,
            OccurredAtUtc = classifiedAtUtc,
        });

        await MaybeAddToWaitlistAsync(business, comment, intent, ct);

        // Unconditional on the auto-reply toggle: this is a privacy safeguard, not an auto-reply
        // convenience, so an owner who has auto-reply switched off still gets the protection.
        if (intent == CommentIntent.Price && EffectiveNegotiationEnabled(business, comment.Product))
        {
            return await RouteToPrivateNegotiationAsync(business, comment, ct);
        }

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

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_manage_engagement",
            Endpoint = nameof(CommentService) + "." + nameof(ClassifyAsync),
            OccurredAtUtc = comment.RepliedAtUtc.Value,
        });

        await db.SaveChangesAsync(ct);

        return Result<CommentResponse>.Success(ToResponse(comment));
    }

    /// <summary>
    /// Moves a price comment on a negotiable product into a real DM thread instead of answering it
    /// in public. Two Graph calls, in order:
    ///
    /// 1. A private reply (<see cref="ICommentPrivateReplySender"/>) — the only way to message
    ///    someone who has never messaged the Page, and the thing that actually opens a normal
    ///    Messenger conversation window. Its text is a fixed, content-free acknowledgment: nothing
    ///    price-related is ever said here, so there is nothing for this call to get wrong.
    /// 2. An ordinary public comment reply, equally content-free, so the thread does not sit
    ///    looking ignored.
    ///
    /// Once the private reply succeeds, the conversation this opens is handed straight to
    /// <see cref="IInboxService.GenerateDraftAsync"/> — the exact method a real inbound DM already
    /// goes through, including the floor-bounded <c>NegotiationService</c> call it makes when it
    /// sees a price ask. Nothing about negotiation is reimplemented here; the resulting draft sits
    /// on the conversation exactly as suggest-only as any other, for the owner to review and send.
    /// </summary>
    private async Task<Result<CommentResponse>> RouteToPrivateNegotiationAsync(
        Business business, Comment comment, CancellationToken ct)
    {
        var (pageToken, preconditionFailure) = await ResolvePageTokenAsync(business, ct);

        if (preconditionFailure is not null)
        {
            comment.Status = CommentStatus.FlaggedForOwner;

            await db.SaveChangesAsync(ct);

            return Result<CommentResponse>.Success(ToResponse(comment));
        }

        var privateResult = await privateReplySender.SendAsync(
            new PrivateReplyRequest(pageToken!, comment.ExternalCommentId, AcknowledgmentText(business.PreferredLanguage)),
            ct);

        if (!privateResult.Success)
        {
            if (privateResult.TokenRejected)
            {
                business.PageTokenIsValid = false;
            }

            // Never claim the redirect publicly when the DM itself could not be sent.
            comment.Status = CommentStatus.FlaggedForOwner;

            await db.SaveChangesAsync(ct);

            return Result<CommentResponse>.Success(ToResponse(comment));
        }

        var conversation = await db.Conversations.FirstOrDefaultAsync(
            c => c.Platform == SocialPlatform.Facebook && c.ExternalThreadId == comment.AuthorExternalId, ct);

        if (conversation is null)
        {
            conversation = new Conversation
            {
                BusinessId = business.Id,
                Platform = SocialPlatform.Facebook,
                ExternalThreadId = comment.AuthorExternalId,
                CustomerExternalId = comment.AuthorExternalId,
                // Comments carry the commenter's name directly from Meta — unlike a fresh Messenger
                // thread, this conversation never has to wait on a profile lookup for one.
                CustomerName = comment.AuthorName,
                ProductId = comment.ProductId,
                Status = ConversationStatus.Open,
            };

            db.Conversations.Add(conversation);
        }

        conversation.LastMessageAtUtc = comment.ReceivedAtUtc;

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = business.Id,
            Permission = "pages_messaging",
            Endpoint = nameof(CommentService) + "." + nameof(RouteToPrivateNegotiationAsync),
            OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        db.Messages.Add(new Message
        {
            BusinessId = business.Id,
            Conversation = conversation,
            Direction = MessageDirection.Inbound,
            Author = MessageAuthor.Customer,
            Text = comment.Text,
            SentAtUtc = comment.ReceivedAtUtc,
        });

        await db.SaveChangesAsync(ct);

        var publicResult = await replier.ReplyAsync(
            new ReplyToCommentRequest(pageToken!, comment.ExternalCommentId, PublicRedirectText(business.PreferredLanguage)),
            ct);

        comment.Status = publicResult.Success ? CommentStatus.AutoReplied : CommentStatus.FlaggedForOwner;
        comment.WasAutoReplied = publicResult.Success;

        if (publicResult.Success)
        {
            comment.SentReply = PublicRedirectText(business.PreferredLanguage);
            comment.RepliedAtUtc = DateTimeOffset.UtcNow;
        }
        else if (publicResult.TokenRejected)
        {
            business.PageTokenIsValid = false;
        }

        await db.SaveChangesAsync(ct);

        // Best-effort, same reasoning as MessengerWebhookIngestService's own draft generation: a
        // failure here is not a delivery failure — the conversation already exists and the owner
        // can open it and draft manually. The private reply and public redirect have already gone
        // out regardless.
        try
        {
            await inbox.GenerateDraftAsync(conversation.Id, business.PreferredLanguage, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nothing to recover here beyond what GenerateDraftAsync already logs internally on its
            // own failure paths — this call site just must not let that exception escape and turn
            // an otherwise-successful comment classification into an Unavailable response.
        }

        return Result<CommentResponse>.Success(ToResponse(comment));
    }

    /// <summary>
    /// Mirrors InboxService's own local function of the same purpose exactly — a product-level
    /// override plus a floor actually set, not just the businesswide switch. Kept in lockstep with
    /// that one on purpose: this is the same question ("can this product's price move at all"),
    /// asked from the comment side instead of the DM side.
    /// </summary>
    private static bool EffectiveNegotiationEnabled(Business business, Product? product) =>
        business.PlanTier == PlanTier.Pro
            && business.NegotiationEnabled
            && product is not null
            && product.NegotiationEnabled
            && product.GetEffectiveFloor() is not null;

    private static string AcknowledgmentText(string language) => language switch
    {
        "bangla" => "আপনার মেসেজ পেয়েছি! ইনবক্সে বিস্তারিত জানাচ্ছি।",
        "english" => "Got your message! Sending you the details in your inbox now.",
        _ => "Message peyechi! Inbox e details pathacchi.",
    };

    private static string PublicRedirectText(string language) => language switch
    {
        "bangla" => "ইনবক্সে মেসেজ পাঠিয়েছি — সেখানে বিস্তারিত জানতে পারবেন। 🙂",
        "english" => "Sent you a message! Check your inbox for details. 🙂",
        _ => "Inbox e message korsi — details oikhane paben. 🙂",
    };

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

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_manage_engagement",
            Endpoint = nameof(CommentService) + "." + nameof(ReplyAsync),
            OccurredAtUtc = comment.RepliedAtUtc.Value,
        });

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
        Business business, Comment comment, CommentIntent intent, CancellationToken ct)
    {
        // Restock is Pro-only in its entirety — a Free-tier business gets no waitlist rows at
        // all, not a waitlist it can never see or notify from.
        if (business.PlanTier != PlanTier.Pro)
        {
            return;
        }

        if (comment.Product is null
            || comment.Product.StockStatus != StockStatus.OutOfStock
            || intent is not (CommentIntent.Availability or CommentIntent.OrderRequest))
        {
            return;
        }

        var existing = await db.InquiryContacts.FirstOrDefaultAsync(
            i => i.ProductId == comment.Product.Id
                && i.Platform == SocialPlatform.Facebook
                && i.CustomerExternalId == comment.AuthorExternalId,
            ct);

        if (existing is not null)
        {
            // A row already exists under the unique (BusinessId, ProductId, Platform,
            // CustomerExternalId) index this sits on, so a repeat inquiry can never insert a
            // second one — it has to re-arm this one instead. Only when they were already served
            // (or had opted out): still-genuinely-waiting is left untouched, exactly the dedup
            // this used to do, just no longer confusing "already notified once" with that.
            if (existing.HasBeenNotified || !existing.WantsRestockAlert)
            {
                existing.HasBeenNotified = false;
                existing.WantsRestockAlert = true;
                existing.SourceCommentId = comment.Id;
                existing.InquiredAtUtc = DateTimeOffset.UtcNow;
            }

            return;
        }

        db.InquiryContacts.Add(new InquiryContact
        {
            BusinessId = business.Id,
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
