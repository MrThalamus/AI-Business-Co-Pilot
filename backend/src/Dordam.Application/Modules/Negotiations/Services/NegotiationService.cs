using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Negotiations.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Negotiations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Negotiations.Services;

/// <summary>
/// Price negotiation. The load-bearing design decision: the price is chosen by this class, in
/// plain C#, never by the model. <see cref="INegotiationDrafter"/> is handed a decision and a
/// number already judged safe and asked only to phrase it — it never sees the floor, so there is
/// nothing for a bad response to get wrong about the one number in this whole system that costs
/// real money if it's wrong.
/// </summary>
public class NegotiationService(
    IDordamDbContext db,
    ITenantProvider tenant,
    INegotiationDrafter drafter,
    ILogger<NegotiationService> logger) : INegotiationService
{
    private const int MaxPageSize = 100;

    private const int StyleSampleCount = 5;

    /// <summary>
    /// Fraction of the (list − floor) gap conceded from the list price, indexed by round. Small
    /// first concession, bigger next, then holds at the floor — the "human-like rhythm" the
    /// concept note describes. Tuning these is safe: the floor itself is a hard bound regardless
    /// of what these say, enforced separately in <see cref="ProcessOfferAsync"/>.
    /// </summary>
    private static readonly decimal[] ConcessionFractions = [0.25m, 0.60m, 1.00m];

    public async Task<NegotiationTurnResult> ProcessOfferAsync(
        Business business,
        Product product,
        Guid conversationId,
        string customerExternalId,
        decimal? customerOfferPrice,
        IReadOnlyList<string> ownerStyleSamples,
        string preferredLanguage,
        CancellationToken ct = default)
    {
        var negotiation = await db.Negotiations.FirstOrDefaultAsync(
            n => n.ConversationId == conversationId
                && n.ProductId == product.Id
                && n.Status == NegotiationStatus.Active,
            ct);

        decimal floor;

        if (negotiation is null)
        {
            // Snapshotted now, at the moment the session opens — a later edit to the product must
            // not retroactively change what this session was allowed to agree to.
            var effectiveFloor = product.GetEffectiveFloor();

            if (effectiveFloor is null)
            {
                // Defensive: InboxService only reaches this method when negotiation is eligible,
                // but if that ever drifts, failing to a human is the safe direction.
                logger.LogWarning(
                    "ProcessOfferAsync called for product {ProductId} with no effective floor.",
                    product.Id);

                return new NegotiationTurnResult(
                    Guid.Empty,
                    "Let me check with the owner and get right back to you.",
                    true,
                    "Negotiation was requested but this product has no floor configured.",
                    NegotiationStatus.EscalatedBelowFloor);
            }

            floor = effectiveFloor.Value;

            negotiation = new Negotiation
            {
                BusinessId = business.Id,
                ProductId = product.Id,
                ConversationId = conversationId,
                CustomerExternalId = customerExternalId,
                ListedPrice = product.Price,
                FloorPriceSnapshot = product.PriceFloor,
                MaxDiscountPercentSnapshot = product.MaxDiscountPercent,
                Status = NegotiationStatus.Active,
            };

            db.Negotiations.Add(negotiation);
        }
        else
        {
            floor = ComputeSnapshotFloor(
                negotiation.ListedPrice, negotiation.FloorPriceSnapshot, negotiation.MaxDiscountPercentSnapshot);
        }

        NegotiationDecision decision;
        decimal? priceToState;

        if (customerOfferPrice.HasValue)
        {
            negotiation.CustomerOfferPrice = customerOfferPrice;
            negotiation.RoundCount++;

            if (customerOfferPrice.Value >= floor)
            {
                // Clamped to the list price as a sanity bound — a customer "offering" more than
                // the asking price is not a number to log as the deal price verbatim.
                var agreed = Math.Min(customerOfferPrice.Value, negotiation.ListedPrice);

                // Deliberately not AgreedWithinBounds yet: this is a decision, not yet a deal — the
                // confirmation below is only ever a cached draft until the owner actually sends it
                // (Inbox is suggest-only for everything else; a price should be no different).
                // FinalizePendingAcceptanceAsync is what promotes this once that really happens.
                negotiation.AgreedPrice = agreed;
                negotiation.Status = NegotiationStatus.PendingAcceptance;

                decision = NegotiationDecision.Accept;
                priceToState = agreed;
            }
            else
            {
                // Unconditional and immediate — the concept note's own wording. No amount of
                // rounds or rapport changes this branch.
                negotiation.Status = NegotiationStatus.EscalatedBelowFloor;
                negotiation.EscalatedAtUtc = DateTimeOffset.UtcNow;

                decision = NegotiationDecision.Escalate;
                priceToState = null;
            }
        }
        else
        {
            var (nextOffer, isFinal) = ComputeNextCounterOffer(
                negotiation.RoundCount, negotiation.ListedPrice, floor);

            negotiation.AiCounterOfferPrice = nextOffer;
            negotiation.RoundCount++;

            decision = isFinal ? NegotiationDecision.HoldFirm : NegotiationDecision.Counter;
            priceToState = nextOffer;
        }

        var phrase = await drafter.PhraseAsync(
            new NegotiationPhraseRequest(
                BusinessName: business.BusinessName,
                ProductName: product.Name,
                Decision: decision,
                PriceToState: priceToState,
                OwnerStyleSamples: ownerStyleSamples,
                PreferredLanguage: preferredLanguage),
            ct);

        await db.SaveChangesAsync(ct);

        var requiresEscalation = negotiation.Status == NegotiationStatus.EscalatedBelowFloor;

        return new NegotiationTurnResult(
            negotiation.Id,
            phrase.Reply,
            requiresEscalation,
            requiresEscalation
                ? $"Customer offered ৳{customerOfferPrice:0.##}, below the floor."
                : null,
            negotiation.Status);
    }

    /// <summary>
    /// Promotes a PendingAcceptance session to a real, closed deal — called from
    /// InboxService.SendReplyAsync right after a reply for this conversation actually sends. There
    /// is deliberately no text match against the cached draft: an owner who edits the confirmation
    /// before sending is still confirming the same price, not a new one, so any reply going out
    /// while a decision sits pending is what closes it.
    /// </summary>
    public async Task<bool> FinalizePendingAcceptanceAsync(Guid conversationId, CancellationToken ct = default)
    {
        var negotiation = await db.Negotiations.FirstOrDefaultAsync(
            n => n.ConversationId == conversationId && n.Status == NegotiationStatus.PendingAcceptance, ct);

        if (negotiation is null)
        {
            return false;
        }

        negotiation.Status = NegotiationStatus.AgreedWithinBounds;
        negotiation.ClosedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<Result<PagedResult<NegotiationResponse>>> ListAsync(
        int page,
        int pageSize,
        NegotiationStatus? status,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<PagedResult<NegotiationResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var callerBusiness = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (callerBusiness is null)
        {
            return Result<PagedResult<NegotiationResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<PagedResult<NegotiationResponse>>(callerBusiness, "Price negotiation")
            is { } gate)
        {
            return gate;
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.Negotiations.AsNoTracking().Include(n => n.Product).AsQueryable();

        if (status is { } wanted)
        {
            query = query.Where(n => n.Status == wanted);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            // Escalated first — same "what needs me right now" ordering the inbox and comments use.
            .OrderByDescending(n => n.Status == NegotiationStatus.EscalatedBelowFloor)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result<PagedResult<NegotiationResponse>>.Success(new PagedResult<NegotiationResponse>
        {
            Items = [.. items.Select(ToResponse)],
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<NegotiationResponse>> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var callerBusiness = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (callerBusiness is null)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<NegotiationResponse>(callerBusiness, "Price negotiation") is { } gate)
        {
            return gate;
        }

        var negotiation = await db.Negotiations.AsNoTracking()
            .Include(n => n.Product)
            .FirstOrDefaultAsync(n => n.Id == id, ct);

        return negotiation is null
            ? Result<NegotiationResponse>.Failure(ResultError.NotFound, "Negotiation not found.")
            : Result<NegotiationResponse>.Success(ToResponse(negotiation));
    }

    public async Task<Result<NegotiationResponse>> ApproveAsync(
        Guid id, ApproveNegotiationRequest request, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var callerBusiness = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (callerBusiness is null)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<NegotiationResponse>(callerBusiness, "Price negotiation") is { } gate)
        {
            return gate;
        }

        var negotiation = await db.Negotiations
            .Include(n => n.Product)
            .FirstOrDefaultAsync(n => n.Id == id, ct);

        if (negotiation is null)
        {
            return Result<NegotiationResponse>.Failure(ResultError.NotFound, "Negotiation not found.");
        }

        if (negotiation.Status is not NegotiationStatus.EscalatedBelowFloor)
        {
            return Result<NegotiationResponse>.Failure(
                ResultError.Conflict,
                $"Only an escalated negotiation can be approved; this one is {negotiation.Status}.");
        }

        var finalPrice = request.FinalPrice ?? negotiation.CustomerOfferPrice
            ?? negotiation.ListedPrice;

        negotiation.AgreedPrice = finalPrice;
        negotiation.Status = NegotiationStatus.OwnerApproved;
        negotiation.OwnerDecidedAtUtc = DateTimeOffset.UtcNow;
        negotiation.ClosedAtUtc = DateTimeOffset.UtcNow;

        // No confidence or latency here — this is the owner's own decision, not an AI response,
        // recorded purely for the "accepted" bucket of the outcome breakdown.
        db.PilotInteractionMetrics.Add(new PilotInteractionMetric
        {
            BusinessId = businessId,
            Channel = "dm",
            NegotiationOutcome = "accepted",
            OccurredAtUtc = negotiation.OwnerDecidedAtUtc.Value,
        });

        if (negotiation.ConversationId is { } conversationId)
        {
            await StageConfirmationAsync(businessId, conversationId, negotiation, finalPrice, request.Language, ct);
        }

        await db.SaveChangesAsync(ct);

        return Result<NegotiationResponse>.Success(ToResponse(negotiation));
    }

    public async Task<Result<NegotiationResponse>> RejectAsync(
        Guid id, RejectNegotiationRequest request, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var callerBusiness = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (callerBusiness is null)
        {
            return Result<NegotiationResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<NegotiationResponse>(callerBusiness, "Price negotiation") is { } gate)
        {
            return gate;
        }

        var negotiation = await db.Negotiations
            .Include(n => n.Product)
            .FirstOrDefaultAsync(n => n.Id == id, ct);

        if (negotiation is null)
        {
            return Result<NegotiationResponse>.Failure(ResultError.NotFound, "Negotiation not found.");
        }

        if (negotiation.Status is not NegotiationStatus.EscalatedBelowFloor)
        {
            return Result<NegotiationResponse>.Failure(
                ResultError.Conflict,
                $"Only an escalated negotiation can be rejected; this one is {negotiation.Status}.");
        }

        negotiation.Status = NegotiationStatus.OwnerRejected;
        negotiation.OwnerDecidedAtUtc = DateTimeOffset.UtcNow;
        negotiation.ClosedAtUtc = DateTimeOffset.UtcNow;

        db.PilotInteractionMetrics.Add(new PilotInteractionMetric
        {
            BusinessId = businessId,
            Channel = "dm",
            NegotiationOutcome = "rejected",
            OccurredAtUtc = negotiation.OwnerDecidedAtUtc.Value,
        });

        if (negotiation.ConversationId is { } conversationId)
        {
            var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct);

            if (conversation is not null)
            {
                conversation.RequiresOwnerAttention = false;
                conversation.Status = ConversationStatus.AwaitingOwner;
            }
        }

        await db.SaveChangesAsync(ct);

        return Result<NegotiationResponse>.Success(ToResponse(negotiation));
    }

    /// <summary>
    /// After an owner approves an escalated deal, the confirmation the customer sees still goes
    /// out through the normal DM send path (InboxService.SendReplyAsync) — this only stages it as
    /// the conversation's cached draft, the same "ready to edit, not yet sent" shape every other
    /// draft in this codebase uses.
    /// </summary>
    private async Task StageConfirmationAsync(
        Guid businessId,
        Guid conversationId,
        Negotiation negotiation,
        decimal finalPrice,
        string? language,
        CancellationToken ct)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct);

        if (conversation is null)
        {
            return;
        }

        var business = await db.Businesses.AsNoTracking().FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return;
        }

        var styleSamples = await db.OwnerStyleSamples
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(StyleSampleCount)
            .Select(s => s.SampleText)
            .ToListAsync(ct);

        try
        {
            var phrase = await drafter.PhraseAsync(
                new NegotiationPhraseRequest(
                    BusinessName: business.BusinessName,
                    ProductName: negotiation.Product.Name,
                    Decision: NegotiationDecision.Accept,
                    PriceToState: finalPrice,
                    OwnerStyleSamples: styleSamples,
                    PreferredLanguage: language ?? business.PreferredLanguage),
                ct);

            conversation.SuggestedReply = phrase.Reply;
            conversation.DraftGeneratedAtUtc = DateTimeOffset.UtcNow;
            conversation.DraftPromptVersion = Ai.Prompts.Negotiation.NegotiationPrompt.Version;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best-effort — the negotiation is approved either way. The owner can still reply
            // manually; only the pre-filled convenience draft is lost.
            logger.LogWarning(ex, "Could not phrase a confirmation draft for an approved negotiation.");
        }

        conversation.RequiresOwnerAttention = false;
        conversation.Status = ConversationStatus.AwaitingOwner;
    }

    /// <summary>
    /// Mirrors Product.GetEffectiveFloor() exactly, but over the SNAPSHOT fields on an existing
    /// negotiation rather than the live product — the entire point of snapshotting is that a
    /// later product edit must not change what an open session was allowed to agree to.
    /// </summary>
    private static decimal ComputeSnapshotFloor(
        decimal listedPrice, decimal? floorSnapshot, decimal? maxDiscountPercentSnapshot)
    {
        // Same paisa-level rounding as Product.GetEffectiveFloor()'s RoundUpToPaisa — this formula
        // must match it exactly, since the whole point of snapshotting is reproducing that method's
        // result as of session-open, not a coarser approximation of it.
        var floorFromPercent = maxDiscountPercentSnapshot.HasValue
            ? Math.Ceiling(listedPrice * (1m - (maxDiscountPercentSnapshot.Value / 100m)) * 100m) / 100m
            : (decimal?)null;

        return (floorSnapshot, floorFromPercent) switch
        {
            (null, null) => listedPrice,
            (null, { } fromPercent) => fromPercent,
            ({ } floor, null) => floor,
            ({ } floor, { } fromPercent) => Math.Max(floor, fromPercent),
        };
    }

    /// <summary>
    /// The concession curve. Pure and deterministic on purpose — every round's exact number can
    /// be reproduced and tested without touching the database or an AI call.
    /// </summary>
    internal static (decimal Offer, bool IsFinal) ComputeNextCounterOffer(
        int roundCount, decimal listedPrice, decimal floor)
    {
        var gap = listedPrice - floor;

        if (gap <= 0)
        {
            return (floor, true);
        }

        var index = Math.Min(roundCount, ConcessionFractions.Length - 1);
        var fraction = ConcessionFractions[index];
        var isFinal = index == ConcessionFractions.Length - 1;

        var raw = listedPrice - (gap * fraction);

        // Rounded up (never down) so a rounding step never hands away more margin than the curve
        // intended — same seller-favor direction Product.GetEffectiveFloor() already rounds in.
        var rounded = Math.Ceiling(raw);

        return (Math.Max(rounded, floor), isFinal);
    }

    private static NegotiationResponse ToResponse(Negotiation negotiation) => new()
    {
        Id = negotiation.Id,
        ProductId = negotiation.ProductId,
        ProductName = negotiation.Product.Name,
        ConversationId = negotiation.ConversationId,
        CustomerExternalId = negotiation.CustomerExternalId,
        ListedPrice = negotiation.ListedPrice,
        Floor = ComputeSnapshotFloor(
            negotiation.ListedPrice, negotiation.FloorPriceSnapshot, negotiation.MaxDiscountPercentSnapshot),
        CustomerOfferPrice = negotiation.CustomerOfferPrice,
        AiCounterOfferPrice = negotiation.AiCounterOfferPrice,
        AgreedPrice = negotiation.AgreedPrice,
        RoundCount = negotiation.RoundCount,
        Status = negotiation.Status,
        EscalatedAtUtc = negotiation.EscalatedAtUtc,
        OwnerDecidedAtUtc = negotiation.OwnerDecidedAtUtc,
        CreatedAtUtc = negotiation.CreatedAtUtc,
    };
}
