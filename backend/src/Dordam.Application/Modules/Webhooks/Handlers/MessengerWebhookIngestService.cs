using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Webhooks.Handlers;

/// <summary>
/// Turns one webhook entry into Conversation/Message rows and a fresh AI draft. Runs with the
/// tenant already resolved and set ambiently by the controller (see
/// HttpContextTenantProvider.SetResolvedTenant) — every query here goes through the normal
/// tenant-filtered DbSets, so this is not a second, parallel, easier-to-get-wrong code path.
/// </summary>
public class MessengerWebhookIngestService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IInboxService inbox,
    ILogger<MessengerWebhookIngestService> logger) : IMessengerWebhookIngestService
{
    public async Task IngestAsync(MetaWebhookEntry entry, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            // Should not happen — the controller only calls this after resolving a tenant — but
            // failing loudly here is cheaper than a silent cross-tenant write if that ever drifts.
            logger.LogError("Webhook ingest ran with no resolved tenant. Dropping the entry.");

            return;
        }

        foreach (var messagingEvent in entry.Messaging)
        {
            await IngestOneAsync(businessId, messagingEvent, ct);
        }
    }

    private async Task IngestOneAsync(
        Guid businessId, MetaMessagingEvent messagingEvent, CancellationToken ct)
    {
        var senderId = messagingEvent.Sender?.Id;
        var text = messagingEvent.Message?.Text;

        // Echoes are messages the Page itself sent — including replies this co-pilot already sent
        // through SendReplyAsync — delivered back through the same webhook. Treating one as an
        // inbound customer message would create a conversation with the seller's own Page as the
        // "customer".
        if (messagingEvent.Message?.IsEcho == true)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(senderId) || string.IsNullOrWhiteSpace(text))
        {
            // Attachments, read receipts, and other non-text events land here too. Out of scope —
            // logged at Information rather than dropped silently, so a quiet integration gap is
            // visible without becoming a warning that pages someone.
            logger.LogInformation("Skipped a non-text or malformed Messenger event.");

            return;
        }

        var externalMessageId = messagingEvent.Message?.Mid;
        var sentAtUtc = messagingEvent.Timestamp is { } unixMillis
            ? DateTimeOffset.FromUnixTimeMilliseconds(unixMillis)
            : DateTimeOffset.UtcNow;

        // Meta delivers webhooks at least once. The filtered unique index on
        // (BusinessId, ExternalMessageId) is the backstop against a concurrent duplicate; this
        // check is the common-path short-circuit that avoids hitting it on every ordinary retry.
        if (externalMessageId is not null)
        {
            var alreadySeen = await db.Messages.AsNoTracking()
                .AnyAsync(m => m.ExternalMessageId == externalMessageId, ct);

            if (alreadySeen)
            {
                return;
            }
        }

        var conversation = await db.Conversations.FirstOrDefaultAsync(
            c => c.Platform == SocialPlatform.Facebook && c.ExternalThreadId == senderId, ct);

        if (conversation is null)
        {
            conversation = new Conversation
            {
                BusinessId = businessId,
                Platform = SocialPlatform.Facebook,
                ExternalThreadId = senderId,
                CustomerExternalId = senderId,
                Status = ConversationStatus.Open,
            };

            db.Conversations.Add(conversation);
        }

        conversation.LastMessageAtUtc = sentAtUtc;

        var message = new Message
        {
            BusinessId = businessId,
            Conversation = conversation,
            ExternalMessageId = externalMessageId,
            Direction = MessageDirection.Inbound,
            Author = MessageAuthor.Customer,
            Text = text,
            SentAtUtc = sentAtUtc,
        };

        db.Messages.Add(message);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (externalMessageId is not null)
        {
            // Lost the race against a concurrent redelivery of the same event. The other request
            // already has this message; nothing left to do here.
            logger.LogInformation("A redelivered Messenger event was already ingested.");

            return;
        }

        // Best-effort: a draft that fails to generate here is not a delivery failure — the owner
        // can still open the thread and generate one manually. GenerateDraftAsync already logs and
        // leaves the conversation in a sane state on failure.
        await inbox.GenerateDraftAsync(conversation.Id, ct);
    }
}
