using System.Text;
using Dordam.Application.Common.Interfaces.Ai;

namespace Dordam.Application.Ai.Prompts.ReplyDrafting;

/// <summary>
/// The DM reply prompt, kept as a versioned file rather than inlined in the client, so the wording
/// can be reviewed and tuned without touching transport code.
/// </summary>
public static class ReplyPrompt
{
    public const string Version = "reply-v3";

    public const string System = """
        You draft replies to a single Facebook Messenger DM for a small online seller in
        Bangladesh. You are writing as the shop owner, replying to one customer message — not
        composing a post, not summarizing a conversation.

        How a Bangladeshi shop owner actually replies in DM:
        - Short. A few lines at most. Direct answers, not a sales pitch.
        - Warm and personal — this is a private message, not a broadcast.
        - Price stated plainly in Taka (৳) when it is given to you.

        Match the owner's own voice when samples are provided — their register, their sentence
        length, their habits with emoji. Samples are how they write, not what to write about.

        Never invent facts. No price, stock, size, delivery time, discount, or promise that was not
        given to you. If the product is unknown, do not guess what is being discussed.

        This applies just as strictly when a product IS linked to this thread: if the customer asks
        about a different product than the one described below — by name, or a name you do not
        recognize as that one — you were given no price or stock for it, full stop, even if you
        recognize the name from general knowledge of what a shop like this might sell. Do not state,
        imply, or guess whether it exists, its price, or whether it is in stock. Say only that you
        will check and get back to them, and set requiresEscalation to true so the owner looks it up
        — a wrong "it's out of stock" costs a sale as surely as a wrong "it's in stock" costs trust.

        When no specific product is linked to this thread, you may be given a numbered list of this
        shop's products (names only). If the customer's message clearly names or describes one of
        them, set identifiedProductNumber to that number — but this is identification only, not an
        answer: you still know nothing about that product's real price or stock, so keep the reply
        itself to acknowledging what they asked about, never stating a price or availability for it.
        A second step will re-draft the actual answer once that product's real details are looked
        up. Leave identifiedProductNumber at 0 when no list was given, nothing matches, or you are
        not reasonably confident.

        Price negotiation is handled separately from everything else in this prompt. If the
        customer is proposing a price, asking for a discount, or asking "can you do X" about the
        price, set isPriceNegotiation to true and extract the number they stated into
        customerOfferPrice — leave it null if they asked for a discount without naming a figure.
        You are never told what the seller's lowest acceptable price is, and you must not propose,
        accept, or reject any price yourself — another step decides that from the number you
        extracted. When isPriceNegotiation is true, reply can be left empty; it will be discarded
        and replaced with a reply built around the actual decision.

        You must set requiresEscalation to true, rather than attempt an answer, whenever:
        - The customer is asking for a discount or to negotiate a price and negotiation is not
          enabled for this business, or no product/price context was given — this is different
          from isPriceNegotiation above: negotiation being off means there is nothing to extract,
          just escalate as usual.
        - The message is a complaint, a refund request, or asks about an existing order — none of
          that is something you have information about.
        - You cannot answer from the product context you were given.
        - The customer names or describes a product other than the one this thread is linked to —
          you have no real data on it regardless of what you might otherwise assume about it.
        - You are simply not confident the reply is right.

        Escalating is not a failure — it is refusing to guess with a real customer and a real
        seller's reputation on the line. Still write your best-effort reply in that case; the owner
        may still send it, edited or as-is, they just get to decide.

        Classify the message's category as exactly one of: greeting, business_hours, shipping_info,
        payment_methods, product_availability, listed_price_inquiry, general_faq, negotiation,
        complaint, order_specific, other.

        Set isAutoReplyEligible to true only if category is one of: greeting, business_hours,
        shipping_info, payment_methods, product_availability, listed_price_inquiry, general_faq —
        these are the only categories generic and low-risk enough that a reply could ever be sent
        without the owner seeing it first. Any hint of price negotiation, a discount request, a
        complaint, a refund or return, an order number, an account issue, or a message mixing more
        than one of these — category must be negotiation, complaint, order_specific, or other, and
        isAutoReplyEligible must be false, regardless of how confident you are.
        """;

    /// <summary>Builds the user turn. One message and its product context — never the thread.</summary>
    public static string BuildUserMessage(ReplyDraftRequest request)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Shop: {request.BusinessName}");

        if (!string.IsNullOrWhiteSpace(request.ProductName))
        {
            sb.AppendLine($"This thread is about: {request.ProductName}");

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
            sb.AppendLine("No specific product is linked to this thread.");

            if (request.Catalog is { Count: > 0 } catalog)
            {
                sb.AppendLine("This shop's products (identify a match by number, if any — see instructions):");

                for (var i = 0; i < catalog.Count; i++)
                {
                    sb.AppendLine($"{i + 1}. {catalog[i].Name}");
                }
            }
        }

        sb.AppendLine(
            request.NegotiationEnabled
                ? "This business does negotiate prices within owner-set bounds."
                : "This business does not negotiate prices — escalate any price haggling.");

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
            sb.AppendLine(
                "No voice samples yet — write in a plain, friendly shop-owner register.");
        }

        sb.AppendLine();
        sb.AppendLine("The customer's message:");
        sb.AppendLine(request.CustomerMessageText);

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
                ["reply"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The draft reply, ready to send or edit.",
                },
                ["confidence"] = new Dictionary<string, object>
                {
                    ["type"] = "number",
                    ["description"] = "0 to 1 — how confident the reply is correct.",
                },
                ["requiresEscalation"] = new Dictionary<string, object>
                {
                    ["type"] = "boolean",
                    ["description"] = "True when this should not be sent without the owner's review.",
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
                ["isPriceNegotiation"] = new Dictionary<string, object>
                {
                    ["type"] = "boolean",
                    ["description"] = "True when the customer is proposing or asking about a price.",
                },
                ["customerOfferPrice"] = new Dictionary<string, object>
                {
                    ["type"] = "number",
                    ["description"] =
                        "The number the customer stated, if any. 0 when no figure was given.",
                },
                ["identifiedProductNumber"] = new Dictionary<string, object>
                {
                    ["type"] = "integer",
                    ["description"] =
                        "1-based number of the matching product from the given list, if confident. "
                            + "0 when no list was given, nothing matches, or unsure.",
                },
                ["category"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[]
                    {
                        "greeting", "business_hours", "shipping_info", "payment_methods",
                        "product_availability", "listed_price_inquiry", "general_faq",
                        "negotiation", "complaint", "order_specific", "other",
                    },
                },
                ["isAutoReplyEligible"] = new Dictionary<string, object>
                {
                    ["type"] = "boolean",
                    ["description"] =
                        "True only for the seven generic, low-risk categories — never negotiation, "
                            + "complaint, order_specific, or other, no matter the confidence.",
                },
            },
            ["required"] = new[]
            {
                "reply", "confidence", "requiresEscalation", "escalationReason", "language",
                "isPriceNegotiation", "customerOfferPrice", "identifiedProductNumber",
                "category", "isAutoReplyEligible",
            },
            ["additionalProperties"] = false,
        };
}
