using System.Text;
using System.Text.Json;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Ai.Prompts.Negotiation;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Ai.Providers;

/// <summary>
/// Negotiation phrasing through Gemini — same free-tier provider, same
/// schema-constrained-response discipline as <see cref="GeminiReplyDrafter"/>. Deliberately never
/// receives the floor: <see cref="NegotiationPhraseRequest"/> only carries the price already
/// decided safe to state, so there is nothing for this call to leak even if it ignored the prompt.
/// </summary>
public class GeminiNegotiationDrafter(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiNegotiationDrafter> logger) : INegotiationDrafter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly GeminiOptions _options = options.Value;

    public async Task<NegotiationPhraseResult> PhraseAsync(
        NegotiationPhraseRequest request,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException(
                "Negotiation phrasing is not configured. Set Gemini:ApiKey (a free key from " +
                "aistudio.google.com/apikey).");
        }

        var body = new
        {
            system_instruction = new { parts = new[] { new { text = NegotiationPrompt.System } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = NegotiationPrompt.BuildUserMessage(request) } },
                },
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseSchema = GeminiSchemaTranslator.ToGeminiSchema(NegotiationPrompt.ResponseSchema),

                // Same reasoning as GeminiReplyDrafter: a bargaining line should sound natural, not
                // wander into flourish that could imply a number other than the one it was given.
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
            logger.LogWarning(ex, "Could not reach Gemini to phrase a negotiation reply.");

            throw new InvalidOperationException("Could not reach the reply service.", ex);
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            // Never log the body — it can echo request fragments, and the URL carries the key.
            logger.LogWarning(
                "Gemini rejected a negotiation-phrasing request with status {Status}.",
                (int)response.StatusCode);

            throw new InvalidOperationException(
                $"The reply service returned an error ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(responseBody);

        if (document.RootElement.TryGetProperty("promptFeedback", out var feedback)
            && feedback.TryGetProperty("blockReason", out _))
        {
            logger.LogWarning("Negotiation phrasing was blocked for this conversation.");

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
            throw new InvalidOperationException("The negotiation-phrasing response was empty.");
        }

        var result = JsonSerializer.Deserialize<NegotiationPhraseResult>(text, SerializerOptions);

        if (result is null || string.IsNullOrWhiteSpace(result.Reply))
        {
            throw new InvalidOperationException("The negotiation-phrasing response could not be read.");
        }

        logger.LogInformation(
            "Phrased a {Decision} negotiation reply in {Language} with {Prompt} via Gemini.",
            request.Decision,
            result.Language,
            NegotiationPrompt.Version);

        return result;
    }
}
