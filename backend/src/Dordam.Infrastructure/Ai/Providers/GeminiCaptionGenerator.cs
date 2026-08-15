using System.Text;
using System.Text.Json;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Ai.Prompts.CaptionGeneration;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Ai.Providers;

/// <summary>
/// Caption generation through Google's Gemini API — the free-tier provider, chosen because the
/// product cannot assume a paid Anthropic key exists. Same contract as
/// <see cref="ClaudeCaptionGenerator"/>, same prompt file, same schema-constrained response: the
/// caller and <c>PostService</c> do not know or care which model actually wrote the caption.
///
/// The response is constrained to a JSON schema via <c>responseSchema</c>, so what comes back is
/// parsed rather than scraped — a preamble or a refusal note can never reach an owner's approval
/// screen as if it were the caption.
/// </summary>
public class GeminiCaptionGenerator(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiCaptionGenerator> logger) : ICaptionGenerator
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly GeminiOptions _options = options.Value;

    public async Task<CaptionResult> GenerateAsync(
        CaptionRequest request,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException(
                "Caption generation is not configured. Set Gemini:ApiKey (a free key from " +
                "aistudio.google.com/apikey).");
        }

        var body = new
        {
            system_instruction = new { parts = new[] { new { text = CaptionPrompt.System } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = CaptionPrompt.BuildUserMessage(request) } },
                },
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseSchema = GeminiSchemaTranslator.ToGeminiSchema(CaptionPrompt.ResponseSchema),

                // Some room for personality without drifting from what was actually given.
                temperature = 0.6,
            },
        };

        // The key travels as a query parameter here because that is Google's documented contract
        // for this API, unlike Graph — there is no header alternative to fall back to.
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
            logger.LogWarning(ex, "Could not reach Gemini to generate a caption.");

            throw new InvalidOperationException("Could not reach the caption service.", ex);
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            // Never log the body — it can echo back fragments of the request, and the URL above
            // carries the API key, so only the status is worth keeping.
            logger.LogWarning(
                "Gemini rejected a caption request with status {Status}.", (int)response.StatusCode);

            throw new InvalidOperationException(
                $"The caption service returned an error ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(responseBody);

        if (document.RootElement.TryGetProperty("promptFeedback", out var feedback)
            && feedback.TryGetProperty("blockReason", out _))
        {
            logger.LogWarning(
                "Caption generation was blocked for product '{Product}'.", request.ProductName);

            throw new InvalidOperationException(
                "The caption could not be generated for this product.");
        }

        var text = document.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("The caption response was empty.");
        }

        var result = JsonSerializer.Deserialize<CaptionResult>(text, SerializerOptions);

        if (result is null || string.IsNullOrWhiteSpace(result.Caption))
        {
            throw new InvalidOperationException("The caption response could not be read.");
        }

        logger.LogInformation(
            "Generated a {Language} caption with {Prompt} via Gemini.",
            result.Language,
            CaptionPrompt.Version);

        return result;
    }
}
