using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Inbox.Services;

/// <summary>
/// The unified inbox. Suggest-only by default: the AI drafts and caches a reply on the
/// conversation (see Conversation's cached-draft fields), and <see cref="SendReplyAsync"/> —
/// an explicit owner request — is the only path that reaches a real customer for most threads.
///
/// The one exception is auto-send: when <c>Business.DmAutoReplyEnabled</c> is on, a draft lands
/// in one of a fixed whitelist of generic, low-risk categories, is not escalating, and clears the
/// owner's configured confidence threshold, <see cref="GenerateDraftAsync"/> sends it itself via
/// <see cref="TryAutoSendAsync"/> — see <see cref="AutoReplyDecisionEngine"/> for every gate that
/// has to hold at once. Every auto-sent message is still logged to
/// <c>AutoSentMessageLogs</c>, and disabled is the default for every business.
///
/// A message flagged as a price negotiation never reaches auto-send at all — it is handed to
/// <see cref="INegotiationService"/> instead, which decides the actual price in code (see its
/// class doc) and always leaves the result as a cached, owner-sent draft.
/// </summary>
public class InboxService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IReplyDrafter replyDrafter,
    IMessengerClient messenger,
    IMessengerProfileClient profileClient,
    ITokenProtector tokenProtector,
    INegotiationService negotiations,
    ILogger<InboxService> logger) : IInboxService
{
    private const int MaxPageSize = 100;

    private const int StyleSampleCount = 5;

    /// <summary>Below this, a draft is escalated even if the model did not ask for it itself.</summary>
    private const double EscalationConfidenceThreshold = 0.5;

    public async Task<Result<PagedResult<ConversationResponse>>> ListAsync(
        int page,
        int pageSize,
        ConversationStatus? status,
        bool? requiresAttention,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PagedResult<ConversationResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.Conversations.AsNoTracking().Include(c => c.Product).AsQueryable();

        if (status is { } wantedStatus)
        {
            query = query.Where(c => c.Status == wantedStatus);
        }

        if (requiresAttention is { } wantedAttention)
        {
            query = query.Where(c => c.RequiresOwnerAttention == wantedAttention);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            // Escalated/attention-needed threads first, then newest. Ordered on Id rather than
            // LastMessageAtUtc/CreatedAtUtc — ids are UUID v7, which sort in creation order by
            // construction, same simplification FacebookConnectService already relies on.
            .OrderByDescending(c => c.RequiresOwnerAttention)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        // A reviewer (Approvals, the dashboard) needs to see what the customer actually said, not
        // just the AI's reasoning about it — fetched as one bounded query for this page of
        // conversations and grouped in memory rather than a GroupBy/First translated per provider,
        // the same portability tradeoff the ordering above already makes for SQLite in tests.
        var conversationIds = items.Select(c => c.Id).ToList();

        var lastInboundByConversation = (await db.Messages.AsNoTracking()
                .Where(m => conversationIds.Contains(m.ConversationId) && m.Direction == MessageDirection.Inbound)
                .OrderByDescending(m => m.Id)
                .ToListAsync(ct))
            .GroupBy(m => m.ConversationId)
            .ToDictionary(g => g.Key, g => g.First().Text);

        return Result<PagedResult<ConversationResponse>>.Success(new PagedResult<ConversationResponse>
        {
            Items = [.. items.Select(c => ToResponse(c, lastInboundByConversation.GetValueOrDefault(c.Id)))],
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<ConversationDetailResponse>> GetAsync(
        Guid id,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<ConversationDetailResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations.AsNoTracking()
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationDetailResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        // Newest-first for the query, then reversed so the response reads oldest-first like a
        // real chat thread. A tail window rather than the whole history — this is a live inbox,
        // not an archive viewer. Ordered on Id (UUID v7, sorts in creation order) rather than
        // SentAtUtc — messages are never edited after insertion, so the two agree in the
        // overwhelming case, and this is what keeps the query portable to SQLite in tests.
        var recent = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == id)
            .OrderByDescending(m => m.Id)
            .Take(50)
            .ToListAsync(ct);

        recent.Reverse();

        return Result<ConversationDetailResponse>.Success(new ConversationDetailResponse
        {
            Conversation = ToResponse(conversation),
            Messages = [.. recent.Select(ToResponse)],
        });
    }

    public async Task<Result<ConversationResponse>> GenerateDraftAsync(
        Guid id,
        string? language = null,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        var latestInbound = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == id && m.Direction == MessageDirection.Inbound)
            .OrderByDescending(m => m.Id)
            .FirstOrDefaultAsync(ct);

        if (latestInbound is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Validation, "There is no customer message to reply to yet.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        if (business.PlanTier != PlanTier.Pro)
        {
            var monthStart = UsageLimits.StartOfCurrentMonthUtc();

            // >= on DateTimeOffset filtered client-side — see PostService.GenerateAsync's
            // identical comment; same SQLite-vs-PostgreSQL translation limitation.
            var occurredAtUtc = await db.AiUsageEvents
                .Where(e => e.BusinessId == businessId && e.Feature == UsageLimits.InboxDraft)
                .Select(e => e.OccurredAtUtc)
                .ToListAsync(ct);

            var usedThisMonth = occurredAtUtc.Count(d => d >= monthStart);

            if (usedThisMonth >= UsageLimits.FreeInboxDraftsPerMonth)
            {
                // Best-effort caller (the webhook auto-draft path) just gets no cached draft this
                // time — see MessengerWebhookIngestService, which already discards this Result and
                // only reacts to a thrown exception. The explicit regenerate endpoint surfaces this
                // as a real 402 the owner can act on.
                return Result<ConversationResponse>.Failure(
                    ResultError.PlanRequired,
                    $"You've used all {UsageLimits.FreeInboxDraftsPerMonth} free AI drafts this "
                        + "month. Upgrade to Pro for unlimited Inbox drafting.");
            }
        }

        db.AiUsageEvents.Add(new AiUsageEvent
        {
            BusinessId = businessId,
            Feature = UsageLimits.InboxDraft,
            OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        // Id rather than CapturedAtUtc, same reasoning as the Message queries above — keeps this
        // portable to SQLite in tests. PostService's identical query for captions still orders on
        // CapturedAtUtc unchanged; that one is pre-existing and out of scope here.
        var styleSamples = await db.OwnerStyleSamples
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(StyleSampleCount)
            .Select(s => s.SampleText)
            .ToListAsync(ct);

        // Product-level override + a floor actually set — matches Product.GetEffectiveFloor()'s own
        // notion of "can this product negotiate at all," not just the business-wide switch.
        bool EffectiveNegotiationEnabled() =>
            business.PlanTier == PlanTier.Pro
                && business.NegotiationEnabled
                && conversation.Product is not null
                && conversation.Product.NegotiationEnabled
                && conversation.Product.GetEffectiveFloor() is not null;

        var effectiveLanguage = language ?? business.PreferredLanguage;

        // Offered only when nothing is linked yet — a compact, numbered, price/stock-free list so
        // the model can identify which product the customer means without ever being handed a fact
        // to get wrong about it. See ReplyDraftRequest.Catalog's doc for the two-call design this
        // feeds into.
        IReadOnlyList<CatalogEntry>? catalog = null;

        if (conversation.Product is null)
        {
            catalog = await db.Products.AsNoTracking()
                .OrderByDescending(p => p.Id)
                .Take(30)
                .Select(p => new CatalogEntry(p.Id, p.Name))
                .ToListAsync(ct);
        }

        ReplyDraftResult draft;

        try
        {
            draft = await replyDrafter.DraftAsync(
                new ReplyDraftRequest(
                    BusinessName: business.BusinessName,
                    ProductName: conversation.Product?.Name,
                    ProductDescription: conversation.Product?.Description,
                    Price: conversation.Product?.Price,
                    InStock: conversation.Product is null
                        ? null
                        : conversation.Product.StockStatus == StockStatus.InStock,
                    NegotiationEnabled: EffectiveNegotiationEnabled(),
                    CustomerMessageText: latestInbound.Text,
                    OwnerStyleSamples: styleSamples,
                    PreferredLanguage: effectiveLanguage,
                    Catalog: catalog is { Count: > 0 } ? catalog : null),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Left untouched: whatever draft was cached before survives a failed regeneration
            // attempt, the same way a failed caption regeneration leaves the prior draft alone.
            return Result<ConversationResponse>.Failure(
                ResultError.Unavailable,
                "The reply service is not available right now. Try again in a moment.");
        }

        // The model only ever returns a position in the list it was given — resolved here against
        // the real catalog, never trusted as a fact about the product itself. A match links the
        // thread going forward and triggers one re-draft with that product's verified price/stock,
        // so the reply the owner actually sees is checked against the database, not guessed.
        if (catalog is not null
            && draft.IdentifiedProductNumber is { } number
            && number >= 1
            && number <= catalog.Count)
        {
            var identifiedProduct = await db.Products
                .FirstOrDefaultAsync(p => p.Id == catalog[number - 1].Id, ct);

            if (identifiedProduct is not null)
            {
                conversation.Product = identifiedProduct;
                conversation.ProductId = identifiedProduct.Id;

                try
                {
                    draft = await replyDrafter.DraftAsync(
                        new ReplyDraftRequest(
                            BusinessName: business.BusinessName,
                            ProductName: identifiedProduct.Name,
                            ProductDescription: identifiedProduct.Description,
                            Price: identifiedProduct.Price,
                            InStock: identifiedProduct.StockStatus == StockStatus.InStock,
                            NegotiationEnabled: EffectiveNegotiationEnabled(),
                            CustomerMessageText: latestInbound.Text,
                            OwnerStyleSamples: styleSamples,
                            PreferredLanguage: effectiveLanguage),
                        ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Best-effort: the product link itself is still worth keeping even if the
                    // re-draft with real details failed — the first, identification-only draft
                    // (which never stated a price or stock fact) is what the owner sees instead.
                }
            }
        }

        // A negotiation flag with no eligible product means the model didn't follow instructions —
        // fall through to the ordinary path rather than trusting it into NegotiationService.
        if (draft.IsPriceNegotiation && conversation.Product is not null && EffectiveNegotiationEnabled())
        {
            NegotiationTurnResult turn;

            try
            {
                turn = await negotiations.ProcessOfferAsync(
                    business,
                    conversation.Product,
                    conversation.Id,
                    conversation.CustomerExternalId,
                    draft.CustomerOfferPrice,
                    styleSamples,
                    effectiveLanguage,
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return Result<ConversationResponse>.Failure(
                    ResultError.Unavailable,
                    "The reply service is not available right now. Try again in a moment.");
            }

            conversation.SuggestedReply = turn.ReplyText;
            conversation.DraftConfidence = draft.Confidence;
            conversation.DraftGeneratedAtUtc = DateTimeOffset.UtcNow;
            conversation.DraftPromptVersion = Ai.Prompts.Negotiation.NegotiationPrompt.Version;

            db.PilotInteractionMetrics.Add(new PilotInteractionMetric
            {
                BusinessId = businessId,
                Channel = "dm",
                ConfidenceScore = draft.Confidence,
                ResponseLatencyMs = (int)(conversation.DraftGeneratedAtUtc.Value - latestInbound.SentAtUtc).TotalMilliseconds,
                NegotiationOutcome = turn.Status switch
                {
                    NegotiationStatus.AgreedWithinBounds or NegotiationStatus.PendingAcceptance => "accepted",
                    NegotiationStatus.EscalatedBelowFloor => "escalated",
                    _ => null,
                },
                OccurredAtUtc = conversation.DraftGeneratedAtUtc.Value,
            });

            if (turn.RequiresEscalation)
            {
                conversation.RequiresOwnerAttention = true;
                conversation.EscalationReason = turn.EscalationReason
                    ?? "The customer's offer is below the floor — needs owner sign-off.";
                conversation.Status = ConversationStatus.Escalated;
            }
            else
            {
                conversation.RequiresOwnerAttention = false;
                conversation.EscalationReason = null;
                conversation.Status = ConversationStatus.AwaitingOwner;
            }

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException) when (ct.IsCancellationRequested is false)
            {
                return Result<ConversationResponse>.Failure(
                    ResultError.Unavailable,
                    "The reply service is not available right now. Try again in a moment.");
            }

            return Result<ConversationResponse>.Success(ToResponse(conversation));
        }

        conversation.SuggestedReply = draft.Reply;
        conversation.DraftConfidence = draft.Confidence;
        conversation.DraftGeneratedAtUtc = DateTimeOffset.UtcNow;
        conversation.DraftPromptVersion = Ai.Prompts.ReplyDrafting.ReplyPrompt.Version;
        conversation.DraftCategory = draft.Category;
        conversation.DraftIsAutoReplyEligible = draft.IsAutoReplyEligible;

        db.PilotInteractionMetrics.Add(new PilotInteractionMetric
        {
            BusinessId = businessId,
            Channel = "dm",
            ConfidenceScore = draft.Confidence,
            ResponseLatencyMs = (int)(conversation.DraftGeneratedAtUtc.Value - latestInbound.SentAtUtc).TotalMilliseconds,
            OccurredAtUtc = conversation.DraftGeneratedAtUtc.Value,
        });

        var escalate = draft.RequiresEscalation || draft.Confidence < EscalationConfidenceThreshold;

        if (escalate)
        {
            conversation.RequiresOwnerAttention = true;
            conversation.EscalationReason = string.IsNullOrWhiteSpace(draft.EscalationReason)
                ? "Low-confidence draft — the AI was not sure enough to suggest sending as-is."
                : draft.EscalationReason;
            conversation.Status = ConversationStatus.Escalated;
        }
        else
        {
            conversation.RequiresOwnerAttention = false;
            conversation.EscalationReason = null;
            conversation.Status = ConversationStatus.AwaitingOwner;

            // Only ever attempted for a non-escalating draft — an escalated conversation stays
            // escalated no matter what threshold the owner has configured. See
            // AutoReplyDecisionEngine for every other gate this still has to clear.
            var decision = AutoReplyDecisionEngine.Decide(
                business.DmAutoReplyEnabled,
                business.DmAutoReplyConfidenceThreshold,
                draft.Category,
                draft.IsAutoReplyEligible,
                draft.RequiresEscalation,
                draft.Confidence);

            logger.LogInformation(
                "Auto-reply decision {Decision} for conversation {ConversationId}: "
                    + "category={Category}, modelEligible={ModelEligible}, confidence={Confidence}, "
                    + "threshold={Threshold}, dmAutoReplyEnabled={Enabled}.",
                decision, conversation.Id, draft.Category, draft.IsAutoReplyEligible, draft.Confidence,
                business.DmAutoReplyConfidenceThreshold, business.DmAutoReplyEnabled);

            if (decision == AutoReplyDecision.AutoSend)
            {
                await TryAutoSendAsync(businessId, business, conversation, draft, latestInbound, ct);
            }
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (ct.IsCancellationRequested is false)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unavailable,
                "The reply service is not available right now. Try again in a moment.");
        }

        return Result<ConversationResponse>.Success(ToResponse(conversation));
    }

    public async Task<Result<ConversationResponse>> SendReplyAsync(
        Guid id,
        SendReplyRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business?.FacebookPageId is null || business.EncryptedPageAccessToken is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Validation,
                "No Facebook Page is connected. Connect a Page before replying.");
        }

        if (!business.PageTokenIsValid)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Validation,
                "The Facebook Page connection has expired. Reconnect the Page and try again.");
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            business.PageTokenIsValid = false;
            await db.SaveChangesAsync(ct);

            return Result<ConversationResponse>.Failure(
                ResultError.Validation,
                "The stored Page token could not be read. Reconnect the Page and try again.");
        }

        var text = request.Text.Trim();

        var result = await messenger.SendTextMessageAsync(
            new SendMessageRequest(
                PageId: business.FacebookPageId,
                PageAccessToken: pageToken,
                RecipientId: conversation.CustomerExternalId,
                Text: text),
            ct);

        if (!result.Success)
        {
            if (result.TokenRejected)
            {
                business.PageTokenIsValid = false;
                await db.SaveChangesAsync(ct);
            }

            return Result<ConversationResponse>.Failure(
                ResultError.Unavailable, result.FailureReason ?? "Could not send the reply.");
        }

        var wasAiSuggestion = string.Equals(
            text, conversation.SuggestedReply?.Trim(), StringComparison.Ordinal);

        db.Messages.Add(new Message
        {
            BusinessId = businessId,
            ConversationId = conversation.Id,
            ExternalMessageId = result.ExternalMessageId,
            Direction = MessageDirection.Outbound,
            Author = MessageAuthor.Owner,
            Text = text,
            IsAiGenerated = wasAiSuggestion,
            OwnerApproved = true,
            SentAtUtc = DateTimeOffset.UtcNow,
        });

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_messaging",
            Endpoint = nameof(InboxService) + "." + nameof(SendReplyAsync),
            OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        // Sending is the owner handling the thread, escalated or not — see the plan's note on why
        // an escalated conversation is a flag the owner can act past, not a hard gate.
        conversation.RequiresOwnerAttention = false;
        conversation.Status = ConversationStatus.Open;
        conversation.LastMessageAtUtc = DateTimeOffset.UtcNow;

        // The draft this reply came from (or replaced) no longer describes anything unsent —
        // leaving it cached made the inbox list and the compose box both re-show text that was
        // just delivered, as if it were still a pending suggestion.
        ClearCachedDraft(conversation);

        await db.SaveChangesAsync(ct);

        // This reply actually reaching the customer is what turns a PendingAcceptance decision
        // into a real, closed deal — see NegotiationService.ProcessOfferAsync's doc comment on why
        // it stops short of that itself. A no-op when there is nothing pending for this thread.
        await negotiations.FinalizePendingAcceptanceAsync(conversation.Id, ct);

        return Result<ConversationResponse>.Success(ToResponse(conversation));
    }

    public async Task<Result<ConversationResponse>> CloseAsync(
        Guid id,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        conversation.Status = ConversationStatus.Closed;
        conversation.RequiresOwnerAttention = false;

        await db.SaveChangesAsync(ct);

        return Result<ConversationResponse>.Success(ToResponse(conversation));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<bool>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<bool>.Failure(ResultError.NotFound, "Conversation not found.");
        }

        // Messages and the auto-sent audit log for this thread cascade at the database level; the
        // negotiation FK sets null instead of cascading — see the interface doc for why.
        db.Conversations.Remove(conversation);
        await db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    public async Task<Result<ConversationResponse>> RefreshCustomerNameAsync(
        Guid id,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        var business = await db.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        var pageToken = business?.EncryptedPageAccessToken is { } encrypted
            ? tokenProtector.Unprotect(encrypted)
            : null;

        // Same best-effort shape as the ingest-time lookup: no Page connected, no readable token,
        // Graph rejecting the call, or the person withholding their profile are all ordinary
        // outcomes here, not failures worth reporting as one — the caller sees whether a name
        // landed by reading CustomerName back on the response.
        if (pageToken is not null)
        {
            var name = await profileClient.GetUserNameAsync(
                conversation.CustomerExternalId, pageToken, ct);

            if (!string.IsNullOrWhiteSpace(name))
            {
                conversation.CustomerName = name;
                await db.SaveChangesAsync(ct);
            }
        }

        return Result<ConversationResponse>.Success(ToResponse(conversation));
    }

    public async Task<Result<ConversationResponse>> SetCustomerNameAsync(
        Guid id,
        string? name,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var conversation = await db.Conversations
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (conversation is null)
        {
            return Result<ConversationResponse>.Failure(
                ResultError.NotFound, "Conversation not found.");
        }

        conversation.CustomerName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();

        await db.SaveChangesAsync(ct);

        return Result<ConversationResponse>.Success(ToResponse(conversation));
    }

    /// <summary>
    /// Best-effort: any precondition failure or Graph rejection falls back to the suggest-only
    /// state the caller already set (AwaitingOwner, draft cached) rather than losing the draft —
    /// same fallback shape as CommentService's auto-reply attempt. Nothing here is a delivery
    /// failure the caller needs to surface; the owner can always send the cached draft by hand.
    /// </summary>
    private async Task TryAutoSendAsync(
        Guid businessId,
        Business business,
        Conversation conversation,
        ReplyDraftResult draft,
        Message latestInbound,
        CancellationToken ct)
    {
        if (business.FacebookPageId is null
            || business.EncryptedPageAccessToken is null
            || !business.PageTokenIsValid)
        {
            return;
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            business.PageTokenIsValid = false;

            return;
        }

        // The webhook handler does not ack Meta until this whole method returns, and a slow
        // Gemini/Graph round trip can easily outlast Meta's delivery timeout — which makes Meta
        // retry the same event. The unique index on Messages.ExternalMessageId stops a retry from
        // creating a second *inbound* row, but says nothing about a second auto-send for the one
        // inbound row that already exists — this check is what stops that: if this inbound message
        // already has an outbound reply after it, someone (a retry, a concurrent regenerate) beat
        // this call to it, so skip sending again rather than repeating the same reply to a real
        // customer. Checked as close to the actual send as possible to keep the race window tight.
        //
        // Compared by Id (UUID v7, sorts in creation order), not SentAtUtc — same reasoning as the
        // Message queries in GetAsync/GenerateDraftAsync: a DateTimeOffset comparison here cannot
        // be translated against the SQLite provider the unit tests run against, and the comparison
        // itself happens in memory rather than in the query for that reason.
        var mostRecentOutboundId = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id && m.Direction == MessageDirection.Outbound)
            .OrderByDescending(m => m.Id)
            .Select(m => (Guid?)m.Id)
            .FirstOrDefaultAsync(ct);

        if (mostRecentOutboundId is { } outboundId && outboundId.CompareTo(latestInbound.Id) > 0)
        {
            return;
        }

        var result = await messenger.SendTextMessageAsync(
            new SendMessageRequest(
                PageId: business.FacebookPageId,
                PageAccessToken: pageToken,
                RecipientId: conversation.CustomerExternalId,
                Text: draft.Reply),
            ct);

        if (!result.Success)
        {
            if (result.TokenRejected)
            {
                business.PageTokenIsValid = false;
            }

            return;
        }

        db.Messages.Add(new Message
        {
            BusinessId = businessId,
            ConversationId = conversation.Id,
            ExternalMessageId = result.ExternalMessageId,
            Direction = MessageDirection.Outbound,
            Author = MessageAuthor.Ai,
            Text = draft.Reply,
            IsAiGenerated = true,

            // Not owner-approved — nobody looked at this before it went out. The owner approved
            // the mechanism (turning auto-reply on, choosing the threshold), not this message.
            OwnerApproved = false,
            SentAtUtc = DateTimeOffset.UtcNow,
        });

        db.AutoSentMessageLogs.Add(new AutoSentMessageLog
        {
            BusinessId = businessId,
            ConversationId = conversation.Id,
            CustomerExternalId = conversation.CustomerExternalId,
            InboundText = latestInbound.Text,
            Language = draft.Language,
            Category = draft.Category ?? "other",
            Confidence = draft.Confidence,
            SentReply = draft.Reply,
            SentAtUtc = DateTimeOffset.UtcNow,
        });

        conversation.Status = ConversationStatus.Open;
        conversation.RequiresOwnerAttention = false;
        conversation.LastMessageAtUtc = DateTimeOffset.UtcNow;

        // Same reasoning as the owner-send path in SendReplyAsync: the draft that was just
        // auto-sent is no longer an outstanding suggestion.
        ClearCachedDraft(conversation);
    }

    /// <summary>
    /// Blanks every cached-draft field once its text has actually gone out to the customer —
    /// by the owner (SendReplyAsync) or automatically (TryAutoSendAsync). Left populated, the
    /// inbox list and the compose box both kept showing already-sent text as if it were still
    /// an unsent suggestion.
    /// </summary>
    private static void ClearCachedDraft(Conversation conversation)
    {
        conversation.SuggestedReply = null;
        conversation.DraftConfidence = null;
        conversation.DraftGeneratedAtUtc = null;
        conversation.DraftPromptVersion = null;
        conversation.DraftCategory = null;
        conversation.DraftIsAutoReplyEligible = null;
    }

    public async Task<Result<PagedResult<AutoSentMessageLogResponse>>> ListAutoSentLogAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PagedResult<AutoSentMessageLogResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.AutoSentMessageLogs.AsNoTracking().Include(l => l.Conversation);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result<PagedResult<AutoSentMessageLogResponse>>.Success(
            new PagedResult<AutoSentMessageLogResponse>
            {
                Items = [.. items.Select(l => new AutoSentMessageLogResponse
                {
                    Id = l.Id,
                    ConversationId = l.ConversationId,
                    CustomerName = l.Conversation.CustomerName,
                    InboundText = l.InboundText,
                    Language = l.Language,
                    Category = l.Category,
                    Confidence = l.Confidence,
                    SentReply = l.SentReply,
                    SentAtUtc = l.SentAtUtc,
                })],
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
            });
    }

    private static ConversationResponse ToResponse(
        Conversation conversation, string? lastInboundMessageText = null) => new()
    {
        Id = conversation.Id,
        Platform = conversation.Platform,
        CustomerName = conversation.CustomerName,
        ProductId = conversation.ProductId,
        ProductName = conversation.Product?.Name,
        Status = conversation.Status,
        RequiresOwnerAttention = conversation.RequiresOwnerAttention,
        EscalationReason = conversation.EscalationReason,
        SuggestedReply = conversation.SuggestedReply,
        DraftConfidence = conversation.DraftConfidence,
        DraftGeneratedAtUtc = conversation.DraftGeneratedAtUtc,
        DraftCategory = conversation.DraftCategory,
        DraftIsAutoReplyEligible = conversation.DraftIsAutoReplyEligible,
        LastInboundMessageText = lastInboundMessageText,
        LastMessageAtUtc = conversation.LastMessageAtUtc,
        CreatedAtUtc = conversation.CreatedAtUtc,
    };

    private static MessageResponse ToResponse(Message message) => new()
    {
        Id = message.Id,
        Direction = message.Direction,
        Author = message.Author,
        Text = message.Text,
        IsAiGenerated = message.IsAiGenerated,
        SentAtUtc = message.SentAtUtc,
    };
}
