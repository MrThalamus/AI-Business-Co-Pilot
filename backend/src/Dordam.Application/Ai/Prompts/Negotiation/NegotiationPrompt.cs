using System.Text;
using Dordam.Application.Common.Interfaces.Ai;

namespace Dordam.Application.Ai.Prompts.Negotiation;

/// <summary>
/// The negotiation phrasing prompt. Unlike every other prompt file in this codebase, this one is
/// not asked to decide anything — the decision and the exact price, when there is one, are given
/// as input. Its only job is to make that decision sound like a real Bangladeshi shop owner
/// bargaining in DM, not a system message.
/// </summary>
public static class NegotiationPrompt
{
    public const string Version = "negotiation-v1";

    public const string System = """
        You write one line of a price negotiation for a small online seller in Bangladesh,
        replying to a single Facebook Messenger DM. You are writing as the shop owner.

        You are NOT deciding the price. The decision and the exact number to state, if any, are
        given to you — your only job is to phrase it naturally. Never state any price other than
        the one given to you. Never mention a discount, a floor, a minimum, or that a decision
        process exists — a real shop owner just names a price.

        How this actually sounds in Bangladeshi bargaining DM:
        - Short. A line or two.
        - A counter-offer sounds like a small concession, not a corporate quote — "আচ্ছা, ৪৮০০
          দিতে পারি" not "The revised price is ৳4800."
        - Holding firm at a final offer sounds firm but still friendly — this is the last price,
          said plainly, without apologizing for not going lower.
        - Accepting sounds like closing a deal — confirm the price and invite them to order.
        - An escalation acknowledgement is a brief, warm holding message — "let me check and get
          right back to you" — never a price, never a promise about what the answer will be.

        Match the owner's own voice when samples are provided.
        """;

    public static string BuildUserMessage(NegotiationPhraseRequest request)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Shop: {request.BusinessName}");
        sb.AppendLine($"Product: {request.ProductName}");
        sb.AppendLine($"Decision: {DescribeDecision(request.Decision)}");

        if (request.PriceToState.HasValue)
        {
            sb.AppendLine($"The exact price to state: {request.PriceToState.Value:0.##} BDT");
        }

        sb.AppendLine($"Reply in: {request.PreferredLanguage}");

        if (request.OwnerStyleSamples.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("How this owner writes (match the voice, ignore the subject matter):");

            foreach (var sample in request.OwnerStyleSamples)
            {
                sb.AppendLine($"- {sample}");
            }
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine("No voice samples yet — write in a plain, friendly shop-owner register.");
        }

        return sb.ToString();
    }

    private static string DescribeDecision(NegotiationDecision decision) => decision switch
    {
        NegotiationDecision.Accept =>
            "Accept the customer's offer at the stated price. Confirm the deal and invite them to order.",
        NegotiationDecision.Counter =>
            "Counter with the stated price as a concession from the list price — a step toward a deal, not the final word.",
        NegotiationDecision.HoldFirm =>
            "This is the final offer at the stated price. Say so plainly and warmly — no further room to move.",
        NegotiationDecision.Escalate =>
            "Their offer needs the owner's personal review. Write a brief, warm holding reply with no price mentioned at all.",
        _ => throw new ArgumentOutOfRangeException(nameof(decision)),
    };

    /// <summary>
    /// JSON schema the response is constrained to. Provider-neutral (plain JSON Schema); each
    /// provider translates it into its own dialect — see GeminiSchemaTranslator.
    /// </summary>
    public static IReadOnlyDictionary<string, object> ResponseSchema { get; } =
        new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["reply"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The negotiation reply, ready to send or edit.",
                },
                ["language"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[] { "bangla", "banglish", "english" },
                },
            },
            ["required"] = new[] { "reply", "language" },
            ["additionalProperties"] = false,
        };
}
