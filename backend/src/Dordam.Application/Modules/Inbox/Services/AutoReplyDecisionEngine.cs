namespace Dordam.Application.Modules.Inbox.Services;

public enum AutoReplyDecision
{
    AutoSend,
    PendingApproval,
}

/// <summary>
/// The one place that decides whether a DM reply may reach a customer without the owner seeing it
/// first. Pure and stateless on purpose — no DB, no HTTP — so every rule is a plain unit test with
/// no fakes required. <see cref="InboxService"/> is the only caller.
/// </summary>
public static class AutoReplyDecisionEngine
{
    /// <summary>
    /// Fixed in code, not owner-configurable in v1 — the same shape as <c>CommentService</c>'s
    /// <c>RoutineIntents</c>. Checked independently of <see cref="Ai.Contracts.ReplyDraftResult.IsAutoReplyEligible"/>
    /// rather than trusting the model's own flag, so a non-compliant model response still can't
    /// auto-send a negotiation, complaint, or order-specific reply.
    /// </summary>
    public static readonly IReadOnlySet<string> EligibleCategories = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase)
    {
        "greeting",
        "business_hours",
        "shipping_info",
        "payment_methods",
        "product_availability",
        "listed_price_inquiry",
        "general_faq",
    };

    public static AutoReplyDecision Decide(
        bool autoReplyEnabled,
        double confidenceThreshold,
        string? category,
        bool modelSaysEligible,
        bool requiresEscalation,
        double confidence)
    {
        if (!autoReplyEnabled)
        {
            return AutoReplyDecision.PendingApproval;
        }

        if (requiresEscalation || !modelSaysEligible)
        {
            return AutoReplyDecision.PendingApproval;
        }

        if (category is null || !EligibleCategories.Contains(category))
        {
            return AutoReplyDecision.PendingApproval;
        }

        return confidence >= confidenceThreshold
            ? AutoReplyDecision.AutoSend
            : AutoReplyDecision.PendingApproval;
    }
}
