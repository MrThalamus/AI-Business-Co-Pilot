using Dordam.Application.Ai.Contracts;

namespace Dordam.Application.Common.Interfaces.Ai;

/// <summary>
/// Phrases a negotiation reply around a decision already made. This model is never given the
/// floor and never chooses a price — it is handed the exact number NegotiationService already
/// decided is safe to say (or none, for a pure escalation acknowledgement) and writes the message
/// around it. Keeping the phrasing call this narrow is what makes "the AI never crosses the floor"
/// a property of the code rather than a hope about the prompt.
/// </summary>
public interface INegotiationDrafter
{
    Task<NegotiationPhraseResult> PhraseAsync(
        NegotiationPhraseRequest request, CancellationToken ct = default);
}

/// <param name="BusinessName">Whose shop this is, for voice.</param>
/// <param name="ProductName">What is being negotiated.</param>
/// <param name="Decision">What NegotiationService already decided — this call only phrases it.</param>
/// <param name="PriceToState">
/// The exact number to say, when the decision involves one. Never the floor — either the seller's
/// counter-offer or the price being accepted, both numbers already judged safe to state.
/// </param>
/// <param name="OwnerStyleSamples">Short samples of how the owner actually writes.</param>
/// <param name="PreferredLanguage">bangla, banglish, or english.</param>
public record NegotiationPhraseRequest(
    string BusinessName,
    string ProductName,
    NegotiationDecision Decision,
    decimal? PriceToState,
    IReadOnlyList<string> OwnerStyleSamples,
    string PreferredLanguage);

public enum NegotiationDecision
{
    /// <summary>The customer's offer met the floor — accepting at PriceToState.</summary>
    Accept,

    /// <summary>Countering at PriceToState — a concession, not the floor itself.</summary>
    Counter,

    /// <summary>Out of rounds — holding firm at PriceToState (the floor) as a final offer.</summary>
    HoldFirm,

    /// <summary>Below the floor. PriceToState is null — nothing to state, just a holding reply.</summary>
    Escalate,
}
