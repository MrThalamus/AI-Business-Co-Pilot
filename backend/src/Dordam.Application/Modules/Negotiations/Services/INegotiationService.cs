using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Negotiations.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;

namespace Dordam.Application.Modules.Negotiations.Services;

/// <summary>
/// Price negotiation. The one rule every method here exists to enforce: a deal below the floor
/// never closes without the owner. <see cref="ProcessOfferAsync"/> is the only place a price is
/// ever decided, and it decides in plain C# — see the class doc on NegotiationService.
/// </summary>
public interface INegotiationService
{
    /// <summary>
    /// Called from InboxService when a drafted reply is flagged as a price negotiation. Finds or
    /// opens a session for this (conversation, product), decides Accept/Counter/HoldFirm/Escalate
    /// deterministically, and returns a ready-to-cache reply — never a price the caller has to
    /// trust was safe.
    /// </summary>
    Task<NegotiationTurnResult> ProcessOfferAsync(
        Business business,
        Product product,
        Guid conversationId,
        string customerExternalId,
        decimal? customerOfferPrice,
        IReadOnlyList<string> ownerStyleSamples,
        string preferredLanguage,
        CancellationToken ct = default);

    /// <summary>
    /// Promotes this conversation's PendingAcceptance session (if any) to a real, closed deal.
    /// Called from InboxService.SendReplyAsync right after a reply actually sends — an in-bounds
    /// offer is a decision the moment it is made, but not a deal until the customer is actually
    /// told. Returns false when there was no pending session to finalize.
    /// </summary>
    Task<bool> FinalizePendingAcceptanceAsync(Guid conversationId, CancellationToken ct = default);

    Task<Result<PagedResult<NegotiationResponse>>> ListAsync(
        int page,
        int pageSize,
        NegotiationStatus? status,
        CancellationToken ct = default);

    Task<Result<NegotiationResponse>> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>Owner override on an EscalatedBelowFloor session — approves at the requested or a custom price.</summary>
    Task<Result<NegotiationResponse>> ApproveAsync(
        Guid id, ApproveNegotiationRequest request, CancellationToken ct = default);

    Task<Result<NegotiationResponse>> RejectAsync(
        Guid id, RejectNegotiationRequest request, CancellationToken ct = default);
}

/// <param name="ReplyText">Ready to cache as the conversation's suggested reply.</param>
/// <param name="RequiresEscalation">True only when the offer was below the floor.</param>
public record NegotiationTurnResult(
    Guid NegotiationId,
    string ReplyText,
    bool RequiresEscalation,
    string? EscalationReason,
    NegotiationStatus Status);
