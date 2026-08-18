using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Inbox.Services;

/// <summary>
/// The unified inbox. Always suggest-only in this build: the AI drafts and caches a reply on the
/// conversation (see Conversation's cached-draft fields), and nothing calls
/// <see cref="IMessengerClient"/> except <see cref="SendReplyAsync"/>, which only ever runs from
/// an explicit owner request. <c>Business.DmAutoReplyEnabled</c> is deliberately not read
/// anywhere in this class — it is stored for a future real auto-send path, not wired to one yet.
///
/// One exception to "suggest-only, one AI call": a message flagged as a price negotiation is
/// handed to <see cref="INegotiationService"/>, which decides the actual price in code — see its
/// class doc. Everything it returns still only ever reaches the cached draft, never a customer,
/// until the owner sends it — the suggest-only guarantee is unchanged, just who computed the draft.
/// </summary>
public class InboxService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IReplyDrafter replyDrafter,
    IMessengerClient messenger,
    ITokenProtector tokenProtector,
    INegotiationService negotiations) : IInboxService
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

        return Result<PagedResult<ConversationResponse>>.Success(new PagedResult<ConversationResponse>
        {
            Items = [.. items.Select(ToResponse)],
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
            business.NegotiationEnabled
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

        // Sending is the owner handling the thread, escalated or not — see the plan's note on why
        // an escalated conversation is a flag the owner can act past, not a hard gate.
        conversation.RequiresOwnerAttention = false;
        conversation.Status = ConversationStatus.Open;
        conversation.LastMessageAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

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

    private static ConversationResponse ToResponse(Conversation conversation) => new()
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
