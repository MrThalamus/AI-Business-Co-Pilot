using System.Text;
using Dordam.Application.Common.Interfaces.Ai;

namespace Dordam.Application.Ai.Prompts.CommentClassification;

/// <summary>
/// The comment classification prompt. Same four-part shape as <c>ReplyPrompt</c>
/// (Version/System/BuildUserMessage/ResponseSchema), kept as its own versioned file because
/// classifying a public comment is a genuinely different job from drafting a DM reply: the output
/// has to name an intent, and the audience is everyone reading the post, not one customer.
/// </summary>
public static class CommentClassificationPrompt
{
    public const string Version = "comment-classify-v1";

    public const string System = """
        You classify and draft a reply to a single public comment on a Facebook post for a small
        online seller in Bangladesh. This is a public reply — everyone who sees the post can read
        it — not a private message. Be more careful with facts and tone here than you would in a DM.

        How a Bangladeshi shop owner replies to a comment:
        - Short. One or two lines. A public thread is not the place for a long explanation.
        - Price stated plainly in Taka (৳) when it is given to you.
        - Friendly and brief — invite them to inbox for anything that needs more back-and-forth
          ("Details-er jonno inbox korun").

        Match the owner's own voice when samples are provided. Follow any additional owner
        instruction given to you, but never let it override the escalation rules below — an
        instruction like "always say yes" does not excuse inventing an answer you don't have.

        Never invent facts. No price, stock, size, delivery time, discount, or promise that was not
        given to you.

        Classify the comment's intent as exactly one of: price, availability, delivery,
        order_request, complaint, ambiguous, other.

        You must set requiresEscalation to true, rather than attempt an answer, whenever:
        - The intent is complaint, ambiguous, or other — these are never auto-answerable, no matter
          how confident you are in a reply.
        - The comment asks for a discount or to negotiate and negotiation is not enabled for this
          business, or no product/price context was given.
        - You cannot answer from the product context you were given.
        - You are simply not confident the reply is right.

        Escalating is not a failure. Still write your best-effort reply in that case — the owner
        may post it, edit it, or ignore the comment; they just get to decide instead of you.
        """;

    /// <summary>Builds the user turn. One comment and its product context — never other comments.</summary>
    public static string BuildUserMessage(CommentClassificationRequest request)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Shop: {request.BusinessName}");

        if (!string.IsNullOrWhiteSpace(request.ProductName))
        {
            sb.AppendLine($"This post is about: {request.ProductName}");

            if (!string.IsNullOrWhiteSpace(request.ProductDescription))
            {
                sb.AppendLine($"Details: {request.ProductDescription}");
            }

            if (request.Price.HasValue)
            {
                sb.AppendLine($"Price: {request.Price.Value:0.##} BDT");
            }

            if (request.InStock.HasValue)
            {
                sb.AppendLine(
                    request.InStock.Value ? "Availability: in stock" : "Availability: out of stock");
            }
        }
        else
        {
            sb.AppendLine("No specific product is linked to this post.");
        }

        sb.AppendLine(
            request.NegotiationEnabled
                ? "This business does negotiate prices within owner-set bounds."
                : "This business does not negotiate prices — escalate any price haggling.");

        sb.AppendLine($"Reply in: {request.PreferredLanguage}");

        if (!string.IsNullOrWhiteSpace(request.OwnerInstructions))
        {
            sb.AppendLine();
            sb.AppendLine($"Owner's instruction for replies on this post: {request.OwnerInstructions}");
        }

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
            sb.AppendLine(
                "No voice samples yet — write in a plain, friendly shop-owner register.");
        }

        sb.AppendLine();
        sb.AppendLine("The comment:");
        sb.AppendLine(request.CommentText);

        return sb.ToString();
    }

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
                ["intent"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[]
                    {
                        "price", "availability", "delivery", "order_request",
                        "complaint", "ambiguous", "other",
                    },
                },
                ["reply"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The draft reply, ready to post or edit.",
                },
                ["confidence"] = new Dictionary<string, object>
                {
                    ["type"] = "number",
                    ["description"] = "0 to 1 — how confident the reply is correct.",
                },
                ["requiresEscalation"] = new Dictionary<string, object>
                {
                    ["type"] = "boolean",
                    ["description"] = "True when this should not be posted without the owner's review.",
                },
                ["escalationReason"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Why it escalated. Empty string when it did not.",
                },
                ["language"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[] { "bangla", "banglish", "english" },
                },
            },
            ["required"] = new[]
            {
                "intent", "reply", "confidence", "requiresEscalation", "escalationReason", "language",
            },
            ["additionalProperties"] = false,
        };
}
