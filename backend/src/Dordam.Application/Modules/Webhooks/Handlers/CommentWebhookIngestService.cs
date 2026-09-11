using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Webhooks.Handlers;

/// <summary>
/// Turns one webhook entry's "feed" changes into Comment rows and a classification pass. Mirrors
/// MessengerWebhookIngestService's shape exactly — same tenant assumption, same idempotency
/// technique, same "no context, skip it" stance for anything this system didn't publish.
/// </summary>
public class CommentWebhookIngestService(
    IDordamDbContext db,
    ITenantProvider tenant,
    ICommentService comments,
    ILogger<CommentWebhookIngestService> logger) : ICommentWebhookIngestService
{
    public async Task IngestAsync(MetaWebhookEntry entry, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            logger.LogError("Comment webhook ingest ran with no resolved tenant. Dropping the entry.");

            return;
        }

        foreach (var change in entry.Changes)
        {
            if (change.Field != "feed"
                || change.Value?.Item != "comment"
                || change.Value.Verb != "add")
            {
                // Edits, removals, reactions, and other feed fields are out of scope this pass.
                continue;
            }

            await IngestOneAsync(businessId, entry.PageId, change.Value, ct);
        }
    }

    private async Task IngestOneAsync(
        Guid businessId, string? pageId, MetaChangeValue value, CancellationToken ct)
    {
        var commentId = value.CommentId;
        var text = value.Message;
        var senderId = value.SenderId;

        if (string.IsNullOrWhiteSpace(commentId)
            || string.IsNullOrWhiteSpace(text)
            || string.IsNullOrWhiteSpace(senderId))
        {
            logger.LogInformation("Skipped a malformed comment webhook event.");

            return;
        }

        // The Page replying to its own post's comments (including auto-replies this system just
        // posted) is delivered back through the same webhook. Treating the Page as a "commenter"
        // would create a nonsensical waitlist entry and a self-reply loop.
        if (string.Equals(senderId, pageId, StringComparison.Ordinal))
        {
            return;
        }

        // Meta delivers webhooks at least once. The unique (BusinessId, ExternalCommentId) index
        // is the backstop; this is the common-path short-circuit.
        var alreadySeen = await db.Comments.AsNoTracking()
            .AnyAsync(c => c.ExternalCommentId == commentId, ct);

        if (alreadySeen)
        {
            return;
        }

        var post = await db.Posts.FirstOrDefaultAsync(p => p.ExternalPostId == value.PostId, ct);

        if (post is null)
        {
            // A comment on a post this system did not publish carries no product/price context to
            // classify against — acting on it would mean the AI answering blind.
            logger.LogInformation(
                "Skipped a comment on an untracked post {PostId}.", value.PostId);

            return;
        }

        var comment = new Comment
        {
            BusinessId = businessId,
            PostId = post.Id,
            ProductId = post.ProductId,
            ExternalCommentId = commentId,
            AuthorExternalId = senderId,
            AuthorName = value.SenderName,
            Text = text,
            ReceivedAtUtc = value.CreatedTime is { } unixSeconds
                ? DateTimeOffset.FromUnixTimeSeconds(unixSeconds)
                : DateTimeOffset.UtcNow,
            Intent = CommentIntent.Unclassified,
            Status = CommentStatus.Received,
        };

        db.Comments.Add(comment);

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_read_engagement",
            Endpoint = nameof(CommentWebhookIngestService) + "." + nameof(IngestOneAsync),
            OccurredAtUtc = comment.ReceivedAtUtc,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Lost the race against a concurrent redelivery of the same event.
            logger.LogInformation("A redelivered comment webhook event was already ingested.");

            return;
        }

        // Best-effort: a classification failure here is not a delivery failure — the comment sits
        // as Received and can be reclassified. ClassifyAsync already logs and degrades gracefully.
        await comments.ClassifyAsync(comment.Id, ct: ct);
    }
}
