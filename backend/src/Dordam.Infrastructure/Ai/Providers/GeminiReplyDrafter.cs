using System.Text;
using System.Text.Json;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Ai.Prompts.ReplyDrafting;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Ai.Providers;

/// <summary>
/// DM reply drafting through Gemini — the same free-tier provider and the same
/// schema-constrained-response discipline as <see cref="GeminiCaptionGenerator"/>. The two share
/// <see cref="GeminiOptions"/> (a short reply is the same cost profile as a caption) and
/// <see cref="GeminiSchemaTranslator"/>.
/// </summary>
public class GeminiReplyDrafter(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiReplyDrafter> logger) : IReplyDrafter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly GeminiOptions _options = options.Value;

    public async Task<ReplyDraftResult> DraftAsync(
        ReplyDraftRequest request,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException(
                "Reply drafting is not configured. Set Gemini:ApiKey (a free key from " +
                "aistudio.google.com/apikey).");
        }

        var body = new
        {
            system_instruction = new { parts = new[] { new { text = ReplyPrompt.System } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = ReplyPrompt.BuildUserMessage(request) } },
                },
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseSchema = GeminiSchemaTranslator.ToGeminiSchema(ReplyPrompt.ResponseSchema),

                // Lower than captions: a DM reply should stay close to what was given, not add
                // flourish to something a real customer is about to read as an answer.
                temperature = 0.4,
            },
        };

        var url = $"{_options.BaseUrl.TrimEnd('/')}/v1beta/models/{_options.Model}:generateContent" +
            $"?key={Uri.EscapeDataString(_options.ApiKey)}";

        using var content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        HttpResponseMessage response;

        try
        {
            response = await http.PostAsync(url, content, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Gemini to draft a reply.");

            throw new InvalidOperationException("Could not reach the reply service.", ex);
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            // Never log the body — it can echo request fragments, and the URL carries the key.
            logger.LogWarning(
                "Gemini rejected a reply-draft request with status {Status}.",
                (int)response.StatusCode);

            throw new InvalidOperationException(
                $"The reply service returned an error ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(responseBody);

        if (document.RootElement.TryGetProperty("promptFeedback", out var feedback)
            && feedback.TryGetProperty("blockReason", out _))
        {
            logger.LogWarning("Reply drafting was blocked for this conversation.");

            throw new InvalidOperationException("The reply could not be drafted.");
        }

        var text = document.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("The reply-draft response was empty.");
        }

        var result = JsonSerializer.Deserialize<ReplyDraftResult>(text, SerializerOptions);

        if (result is null)
        {
            throw new InvalidOperationException("The reply-draft response could not be read.");
        }

        // Reply is allowed to come back empty exactly once: when the model flagged a price
        // negotiation, it was told to leave it blank because NegotiationService replaces it with
        // a reply built around the price it actually decided on. Any other empty reply is a
        // response that could not be read.
        if (string.IsNullOrWhiteSpace(result.Reply) && !result.IsPriceNegotiation)
        {
            throw new InvalidOperationException("The reply-draft response could not be read.");
        }

        // The schema requires escalationReason as a string (no null in a required field), so "not
        // escalating" comes back as "" — normalized here rather than asking every caller to know
        // that empty and absent mean the same thing.
        if (string.IsNullOrWhiteSpace(result.EscalationReason))
        {
            result.EscalationReason = null;
        }

        // Same reasoning as escalationReason: 0 is the schema's stand-in for "no figure given",
        // normalized to null so callers don't have to remember that convention.
        if (result.CustomerOfferPrice == 0)
        {
            result.CustomerOfferPrice = null;
        }

        // Same 0-sentinel convention as CustomerOfferPrice — "no match" rather than "matched item 0".
        if (result.IdentifiedProductNumber == 0)
        {
            result.IdentifiedProductNumber = null;
        }

        logger.LogInformation(
            "Drafted a {Language} reply with {Prompt} via Gemini (escalate: {Escalate}).",
            result.Language,
            ReplyPrompt.Version,
            result.RequiresEscalation);

        return result;
    }
}
