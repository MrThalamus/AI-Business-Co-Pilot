using System.Text;
using System.Text.Json;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Ai.Prompts.CommentClassification;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Ai.Providers;

/// <summary>
/// Comment classification through Gemini — same free-tier provider, same
/// schema-constrained-response discipline, same shared <see cref="GeminiOptions"/> and
/// <see cref="GeminiSchemaTranslator"/> as <see cref="GeminiCaptionGenerator"/> and
/// <see cref="GeminiReplyDrafter"/>. Third consumer of the translator now.
/// </summary>
public class GeminiCommentClassifier(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiCommentClassifier> logger) : ICommentClassifier
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly GeminiOptions _options = options.Value;

    public async Task<CommentClassificationResult> ClassifyAsync(
        CommentClassificationRequest request,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException(
                "Comment classification is not configured. Set Gemini:ApiKey (a free key from " +
                "aistudio.google.com/apikey).");
        }

        var body = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = CommentClassificationPrompt.System } },
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = CommentClassificationPrompt.BuildUserMessage(request) },
                    },
                },
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseSchema =
                    GeminiSchemaTranslator.ToGeminiSchema(CommentClassificationPrompt.ResponseSchema),

                // Public and permanent — kept close to what was given, same as DM replies.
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
            logger.LogWarning(ex, "Could not reach Gemini to classify a comment.");

            throw new InvalidOperationException("Could not reach the comment service.", ex);
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            // Never log the body — it can echo request fragments, and the URL carries the key.
            logger.LogWarning(
                "Gemini rejected a comment classification request with status {Status}.",
                (int)response.StatusCode);

            throw new InvalidOperationException(
                $"The comment service returned an error ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(responseBody);

        if (document.RootElement.TryGetProperty("promptFeedback", out var feedback)
            && feedback.TryGetProperty("blockReason", out _))
        {
            logger.LogWarning("Comment classification was blocked.");

            throw new InvalidOperationException("The comment could not be classified.");
        }

        var text = document.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("The classification response was empty.");
        }

        var result = JsonSerializer.Deserialize<CommentClassificationResult>(text, SerializerOptions);

        if (result is null || string.IsNullOrWhiteSpace(result.Reply))
        {
            throw new InvalidOperationException("The classification response could not be read.");
        }

        if (string.IsNullOrWhiteSpace(result.EscalationReason))
        {
            result.EscalationReason = null;
        }

        logger.LogInformation(
            "Classified a comment as {Intent} with {Prompt} via Gemini (escalate: {Escalate}).",
            result.Intent,
            CommentClassificationPrompt.Version,
            result.RequiresEscalation);

        return result;
    }
}
