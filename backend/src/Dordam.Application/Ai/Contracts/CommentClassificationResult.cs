namespace Dordam.Application.Ai.Contracts;

/// <summary>
/// The shape the model must return for a comment. Two independent signals, same reasoning as
/// <see cref="ReplyDraftResult"/> — confidence and escalation are not the same axis. Adds an
/// intent classification on top, which a DM reply never needed: a comment's intent is what decides
/// whether it is even eligible for auto-reply at all, before confidence is considered.
/// </summary>
public class CommentClassificationResult
{
    /// <summary>
    /// One of: price, availability, delivery, order_request, complaint, ambiguous, other —
    /// matching <see cref="Dordam.Domain.Enums.CommentIntent"/>'s members, translated at the
    /// boundary rather than trusting the model to emit a C# enum name.
    /// </summary>
    public string Intent { get; set; } = "other";

    /// <summary>The draft reply. Always populated, even when escalating.</summary>
    public string Reply { get; set; } = null!;

    public double Confidence { get; set; }

    public bool RequiresEscalation { get; set; }

    public string? EscalationReason { get; set; }

    public string Language { get; set; } = "banglish";
}
