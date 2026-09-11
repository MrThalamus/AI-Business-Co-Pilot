using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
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
    ITokenProtector tokenProtector,
    IMessengerProfileClient profileClient,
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
            logger.LogDebug("Skipped an echo Messenger event for business {BusinessId}.", businessId);

            return;
        }

        if (string.IsNullOrWhiteSpace(senderId) || string.IsNullOrWhiteSpace(text))
        {
            // Attachments, read receipts, and other non-text events land here too. Out of scope —
            // logged at Information rather than dropped silently, so a quiet integration gap is
            // visible without becoming a warning that pages someone. Presence flags only, never the
            // payload itself.
            logger.LogInformation(
                "Skipped a non-text or malformed Messenger event for business {BusinessId} "
                    + "(sender present: {HasSender}, text present: {HasText}).",
                businessId, !string.IsNullOrWhiteSpace(senderId), !string.IsNullOrWhiteSpace(text));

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

        // Guarded on the name being missing rather than on the thread being new, so this also
        // heals threads that predate the lookup or whose earlier attempt came back empty — the
        // common case being a Page that had not granted pages_messaging yet. Costs one Graph call
        // per thread once a name is found, and nothing at all thereafter.
        if (string.IsNullOrWhiteSpace(conversation.CustomerName))
        {
            conversation.CustomerName = await LookUpCustomerNameAsync(businessId, senderId, ct);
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

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_messaging",
            Endpoint = nameof(MessengerWebhookIngestService) + "." + nameof(IngestOneAsync),
            OccurredAtUtc = sentAtUtc,
        });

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

        logger.LogInformation(
            "Ingested an inbound Messenger message for business {BusinessId}, conversation {ConversationId}.",
            businessId, conversation.Id);

        // Best-effort: a draft that fails to generate here is not a delivery failure — the owner
        // can still open the thread and generate one manually. The try/catch is real defense here,
        // not decoration: an unhandled exception at this point would 500 the webhook receive
        // endpoint, and Meta throttles/stops delivering further events to a Page whose webhook
        // keeps failing — silently cutting off every other sender's messages too.
        try
        {
            await inbox.GenerateDraftAsync(conversation.Id, ct: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Draft generation failed for conversation {ConversationId}.", conversation.Id);
        }
    }

    /// <summary>
    /// Best-effort only: a missing name just leaves the conversation showing a generic label, so
    /// any failure here (no Page connected, expired token, Graph rejecting the lookup) is logged
    /// and swallowed rather than allowed to break message ingest.
    /// </summary>
    private async Task<string?> LookUpCustomerNameAsync(Guid businessId, string psid, CancellationToken ct)
    {
        var business = await db.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business?.EncryptedPageAccessToken is null)
        {
            return null;
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            return null;
        }

        try
        {
            return await profileClient.GetUserNameAsync(psid, pageToken, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogInformation(ex, "Could not look up a Messenger sender's name.");

            return null;
        }
    }
}
