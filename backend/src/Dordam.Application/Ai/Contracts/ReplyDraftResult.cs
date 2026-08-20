namespace Dordam.Application.Ai.Contracts;

/// <summary>
/// The shape the model must return for a DM reply draft. Two independent signals rather than one
/// collapsed confidence float, because "unconfident but answerable" and "confident this should
/// not be auto-suggested" are different situations — a refund complaint can be answered fluently
/// and still be exactly the kind of thing that must not reach a customer without the owner's eyes
/// on it first.
/// </summary>
public class ReplyDraftResult
{
    /// <summary>The draft reply. Always populated, even when escalating — a starting point to edit.</summary>
    public string Reply { get; set; } = null!;

    /// <summary>The model's own confidence in the reply, 0-1.</summary>
    public double Confidence { get; set; }

    /// <summary>
    /// Explicit, not inferred from confidence alone — a complaint or a price ask outside the
    /// business's bounds can be answered confidently and still need to escalate.
    /// </summary>
    public bool RequiresEscalation { get; set; }

    public string? EscalationReason { get; set; }

    /// <summary>Which register the model actually wrote in: bangla, banglish, or english.</summary>
    public string Language { get; set; } = "banglish";

    /// <summary>
    /// True when the customer is proposing or asking about a price. This model is never told the
    /// floor and never decides a counter-offer — it only detects and extracts, so there is nothing
    /// price-sensitive for it to get wrong. <see cref="Reply"/> is discarded by the caller when
    /// this is true; a second, narrower call (INegotiationDrafter) phrases the actual reply around
    /// a price NegotiationService already chose deterministically.
    /// </summary>
    public bool IsPriceNegotiation { get; set; }

    /// <summary>
    /// The number the customer stated, if any — null for "can you do a discount?" with no figure
    /// given. Only meaningful when <see cref="IsPriceNegotiation"/> is true.
    /// </summary>
    public decimal? CustomerOfferPrice { get; set; }

    /// <summary>
    /// 1-based position in <see cref="ReplyDraftRequest.Catalog"/> the model matched the customer's
    /// message to, or null for no match / no catalog offered / not confident. A number, not a
    /// product id — the model never sees or states a real product id, price, or stock fact here;
    /// the caller resolves this back to an actual <c>Product</c> and re-drafts with its verified
    /// details before anything reaches the customer. Only meaningful when the request carried a
    /// non-empty <see cref="ReplyDraftRequest.Catalog"/>.
    /// </summary>
    public int? IdentifiedProductNumber { get; set; }

    /// <summary>
    /// One of the fixed categories the drafter is instructed to choose from — see
    /// <c>ReplyPrompt</c>. Never trusted alone for auto-send eligibility: the caller checks it
    /// against its own fixed whitelist too, the same way <c>CommentService</c> never trusts a
    /// classified intent without its own <c>RoutineIntents</c> check.
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// The model's own opinion on whether this is generic and low-risk enough to auto-send. Only
    /// one of several gates <c>AutoReplyDecisionEngine</c> applies — never sufficient on its own.
    /// </summary>
    public bool IsAutoReplyEligible { get; set; }
}
