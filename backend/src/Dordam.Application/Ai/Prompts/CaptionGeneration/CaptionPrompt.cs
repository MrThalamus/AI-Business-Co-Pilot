using System.Text;
using Dordam.Application.Common.Interfaces.Ai;

namespace Dordam.Application.Ai.Prompts.CaptionGeneration;

/// <summary>
/// The caption prompt, kept as a versioned file rather than inlined in the client, so the wording
/// can be reviewed and tuned without touching transport code.
/// </summary>
public static class CaptionPrompt
{
    public const string Version = "caption-v1";

    public const string System = """
        You write product post captions for a small online seller in Bangladesh who sells through
        their Facebook Page. You are writing as the shop owner, not about them.

        How Bangladeshi F-commerce captions actually read:
        - Short. Two to four lines. A buyer scrolling a feed decides in a second.
        - The price stated plainly, in Taka, written as ৳1,250 — not buried or coy.
        - Delivery and ordering handled the normal way: "Inbox করুন", "সারা দেশে ডেলিভারি".
        - Warm and direct. Not corporate, not a press release, not a hard sell.

        Match the owner's own voice when samples are provided — their register, their sentence
        length, their habits with emoji. Samples are how they write, not what to write about.

        Never invent facts. No sizes, colours, materials, discounts, delivery times, or stock
        counts unless you were given them. If you were not told something, leave it out — the
        seller has to honour whatever you write.
        """;

    /// <summary>Builds the user turn. Product context only — no customer data goes to the model.</summary>
    public static string BuildUserMessage(CaptionRequest request)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Shop: {request.BusinessName}");
        sb.AppendLine($"Product: {request.ProductName}");

        if (!string.IsNullOrWhiteSpace(request.ProductDescription))
        {
            sb.AppendLine($"Details: {request.ProductDescription}");
        }

        sb.AppendLine($"Price: {request.Price:0.##} BDT");
        sb.AppendLine(request.InStock ? "Availability: in stock" : "Availability: out of stock");
        sb.AppendLine($"Write in: {request.PreferredLanguage}");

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
        sb.AppendLine("Write one caption for this product, plus 3-6 hashtags without the '#'.");

        return sb.ToString();
    }

    /// <summary>
    /// JSON schema the response is constrained to. The model cannot return prose around it, so
    /// nothing has to be scraped out of free text before it reaches an owner's approval screen.
    /// </summary>
    public static IReadOnlyDictionary<string, object> ResponseSchema { get; } =
        new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["caption"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The post body, ready to publish.",
                },
                ["hashtags"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["items"] = new Dictionary<string, object> { ["type"] = "string" },
                    ["description"] = "3-6 hashtags, without the leading '#'.",
                },
                ["language"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[] { "bangla", "banglish", "english" },
                },
            },
            ["required"] = new[] { "caption", "hashtags", "language" },
            ["additionalProperties"] = false,
        };
}
