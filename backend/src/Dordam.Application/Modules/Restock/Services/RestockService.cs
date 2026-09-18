using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Restock.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Restock.Services;

/// <summary>
/// Restock notifications go out over Messenger DM, reusing the same Send API integration Phase 3
/// built for the inbox — no separate messaging client for what is, mechanically, the same action.
/// </summary>
public class RestockService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IMessengerClient messenger,
    ITokenProtector tokenProtector) : IRestockService
{
    public async Task PrepareNotificationsAsync(
        Guid businessId, Guid productId, CancellationToken ct = default)
    {
        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        // Restock is Pro-only in its entirety — a Free-tier stock update still succeeds, it just
        // never stages notifications nobody on this plan can ever see or send.
        if (business is null || business.PlanTier != PlanTier.Pro)
        {
            return;
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct);

        if (product is null)
        {
            return;
        }

        var waitingContacts = await db.InquiryContacts
            .Where(i => i.ProductId == productId && i.WantsRestockAlert && !i.HasBeenNotified)
            .ToListAsync(ct);

        if (waitingContacts.Count == 0)
        {
            return;
        }

        // A simple template, not an AI call — "it's back" is not a judgment call the way a
        // comment reply is, and there is no ambiguity here worth spending a model call on.
        var messageText =
            $"সুখবর! {product.Name} আবার স্টকে এসেছে। অর্ডার করতে চাইলে রিপ্লাই করুন।";

        foreach (var contact in waitingContacts)
        {
            db.RestockNotifications.Add(new RestockNotification
            {
                BusinessId = businessId,
                ProductId = productId,
                InquiryContactId = contact.Id,
                Platform = contact.Platform,
                Status = NotificationStatus.Pending,
                MessageText = messageText,
            });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<Result<IReadOnlyList<WaitlistEntryResponse>>> GetWaitlistAsync(
        Guid productId, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<IReadOnlyList<WaitlistEntryResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<IReadOnlyList<WaitlistEntryResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<IReadOnlyList<WaitlistEntryResponse>>(business, "Restock") is { } gate)
        {
            return gate;
        }

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);

        if (product is null)
        {
            return Result<IReadOnlyList<WaitlistEntryResponse>>.Failure(
                ResultError.NotFound, "Product not found.");
        }

        var contacts = await db.InquiryContacts.AsNoTracking()
            .Where(i => i.ProductId == productId)
            .OrderByDescending(i => i.Id)
            .Select(i => new WaitlistEntryResponse
            {
                Id = i.Id,
                Platform = i.Platform,
                CustomerName = i.CustomerName,
                InquiredAtUtc = i.InquiredAtUtc,
                HasBeenNotified = i.HasBeenNotified,
            })
            .ToListAsync(ct);

        return Result<IReadOnlyList<WaitlistEntryResponse>>.Success(contacts);
    }

    public async Task<Result<IReadOnlyList<PendingRestockResponse>>> GetPendingAsync(
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<IReadOnlyList<PendingRestockResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<IReadOnlyList<PendingRestockResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<IReadOnlyList<PendingRestockResponse>>(business, "Restock") is { } gate)
        {
            return gate;
        }

        var pending = await db.RestockNotifications.AsNoTracking()
            .Include(n => n.Product)
            .Where(n => n.Status == NotificationStatus.Pending)
            .GroupBy(n => new { n.ProductId, n.Product.Name })
            .Select(g => new PendingRestockResponse
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.Name,
                PendingCount = g.Count(),
            })
            .ToListAsync(ct);

        return Result<IReadOnlyList<PendingRestockResponse>>.Success(pending);
    }

    public async Task<Result<NotifyResultResponse>> SendPendingNotificationsAsync(
        Guid productId, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<NotifyResultResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);

        if (product is null)
        {
            return Result<NotifyResultResponse>.Failure(ResultError.NotFound, "Product not found.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<NotifyResultResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<NotifyResultResponse>(business, "Restock") is { } gate)
        {
            return gate;
        }

        if (business.FacebookPageId is null || business.EncryptedPageAccessToken is null)
        {
            return Result<NotifyResultResponse>.Failure(
                ResultError.Validation,
                "No Facebook Page is connected. Connect a Page before sending restock notifications.");
        }

        if (!business.PageTokenIsValid)
        {
            return Result<NotifyResultResponse>.Failure(
                ResultError.Validation,
                "The Facebook Page connection has expired. Reconnect the Page and try again.");
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            business.PageTokenIsValid = false;
            await db.SaveChangesAsync(ct);

            return Result<NotifyResultResponse>.Failure(
                ResultError.Validation,
                "The stored Page token could not be read. Reconnect the Page and try again.");
        }

        var pending = await db.RestockNotifications
            .Include(n => n.InquiryContact)
            .Where(n => n.ProductId == productId && n.Status == NotificationStatus.Pending)
            .ToListAsync(ct);

        var sent = 0;
        var failed = 0;

        foreach (var notification in pending)
        {
            var result = await messenger.SendTextMessageAsync(
                new SendMessageRequest(
                    PageId: business.FacebookPageId,
                    PageAccessToken: pageToken,
                    RecipientId: notification.InquiryContact.CustomerExternalId,
                    Text: notification.MessageText ?? string.Empty),
                ct);

            if (result.Success)
            {
                var sentAt = DateTimeOffset.UtcNow;

                notification.Status = NotificationStatus.Sent;
                notification.SentAtUtc = sentAt;
                notification.InquiryContact.HasBeenNotified = true;
                sent++;

                // Sent over the same Send API the inbox uses, but until now nothing recorded it as
                // a Message — real delivery a customer could see on Messenger, with no trace of it
                // in their conversation here. Mirrors CommentService.RouteToPrivateNegotiationAsync's
                // find-or-create, reusing the DM thread this contact's own inquiry already opened
                // when one exists.
                await RecordAsConversationMessageAsync(
                    businessId, notification, result.ExternalMessageId, sentAt, ct);
            }
            else
            {
                notification.Status = NotificationStatus.Failed;
                notification.FailureReason = result.FailureReason;
                failed++;

                if (result.TokenRejected)
                {
                    business.PageTokenIsValid = false;
                }
            }
        }

        await db.SaveChangesAsync(ct);

        return Result<NotifyResultResponse>.Success(new NotifyResultResponse { Sent = sent, Failed = failed });
    }

    private async Task RecordAsConversationMessageAsync(
        Guid businessId,
        RestockNotification notification,
        string? externalMessageId,
        DateTimeOffset sentAt,
        CancellationToken ct)
    {
        var contact = notification.InquiryContact;

        var conversation = contact.SourceConversationId is { } conversationId
            ? await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct)
            : null;

        conversation ??= await db.Conversations.FirstOrDefaultAsync(
            c => c.Platform == contact.Platform && c.ExternalThreadId == contact.CustomerExternalId, ct);

        if (conversation is null)
        {
            conversation = new Conversation
            {
                BusinessId = businessId,
                Platform = contact.Platform,
                ExternalThreadId = contact.CustomerExternalId,
                CustomerExternalId = contact.CustomerExternalId,
                CustomerName = contact.CustomerName,
                ProductId = notification.ProductId,
                Status = ConversationStatus.Open,
            };

            db.Conversations.Add(conversation);
        }

        conversation.LastMessageAtUtc = sentAt;

        db.Messages.Add(new Message
        {
            BusinessId = businessId,
            Conversation = conversation,
            ExternalMessageId = externalMessageId,
            Direction = MessageDirection.Outbound,
            Author = MessageAuthor.System,
            Text = notification.MessageText ?? string.Empty,
            IsAiGenerated = false,
            OwnerApproved = true,
            SentAtUtc = sentAt,
        });
    }
}
