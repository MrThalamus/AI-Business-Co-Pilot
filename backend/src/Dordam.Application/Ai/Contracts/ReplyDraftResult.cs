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
}
