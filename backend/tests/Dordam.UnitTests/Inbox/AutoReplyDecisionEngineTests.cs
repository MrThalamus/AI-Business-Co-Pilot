using Dordam.Application.Modules.Inbox.Services;

namespace Dordam.UnitTests.Inbox;

/// <summary>
/// Pure logic, no fakes needed — every rule AutoReplyDecisionEngine applies gets its own case.
/// InboxServiceTests covers the same rules again end to end (draft → send → log), which is
/// deliberate duplication: these pin the rule itself, those pin that InboxService actually wires
/// it up correctly.
/// </summary>
public class AutoReplyDecisionEngineTests
{
    private const string EligibleCategory = "greeting";

    [Fact]
    public void Disabled_is_always_pending_approval_regardless_of_everything_else()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: false,
            confidenceThreshold: 0.5,
            category: EligibleCategory,
            modelSaysEligible: true,
            requiresEscalation: false,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Theory]
    [InlineData("negotiation")]
    [InlineData("complaint")]
    [InlineData("order_specific")]
    [InlineData("other")]
    public void A_non_whitelisted_category_is_pending_approval_even_if_the_model_marks_it_eligible(
        string category)
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.5,
            category: category,
            modelSaysEligible: true, // non-compliant model response — must still be refused
            requiresEscalation: false,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Fact]
    public void A_null_category_is_pending_approval()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.5,
            category: null,
            modelSaysEligible: true,
            requiresEscalation: false,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Fact]
    public void The_model_saying_ineligible_is_pending_approval_even_for_a_whitelisted_category()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.5,
            category: EligibleCategory,
            modelSaysEligible: false,
            requiresEscalation: false,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Fact]
    public void An_explicit_escalation_is_pending_approval_even_for_a_whitelisted_category()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.5,
            category: EligibleCategory,
            modelSaysEligible: true,
            requiresEscalation: true,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Fact]
    public void Confidence_exactly_at_the_threshold_is_auto_send()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.95,
            category: EligibleCategory,
            modelSaysEligible: true,
            requiresEscalation: false,
            confidence: 0.95);

        Assert.Equal(AutoReplyDecision.AutoSend, decision);
    }

    [Fact]
    public void Confidence_just_under_the_threshold_is_pending_approval()
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.95,
            category: EligibleCategory,
            modelSaysEligible: true,
            requiresEscalation: false,
            confidence: 0.94);

        Assert.Equal(AutoReplyDecision.PendingApproval, decision);
    }

    [Theory]
    [InlineData("greeting")]
    [InlineData("business_hours")]
    [InlineData("shipping_info")]
    [InlineData("payment_methods")]
    [InlineData("product_availability")]
    [InlineData("listed_price_inquiry")]
    [InlineData("general_faq")]
    public void Every_whitelisted_category_auto_sends_when_every_other_gate_clears(string category)
    {
        var decision = AutoReplyDecisionEngine.Decide(
            autoReplyEnabled: true,
            confidenceThreshold: 0.5,
            category: category,
            modelSaysEligible: true,
            requiresEscalation: false,
            confidence: 1.0);

        Assert.Equal(AutoReplyDecision.AutoSend, decision);
    }
}
