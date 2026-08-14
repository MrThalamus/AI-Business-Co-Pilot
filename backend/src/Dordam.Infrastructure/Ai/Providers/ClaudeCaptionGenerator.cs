using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Ai.Prompts.CaptionGeneration;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Ai.Providers;

/// <summary>
/// Caption generation through the Claude API. The response is constrained to a JSON schema, so
/// what comes back is parsed rather than scraped — a preamble or an apology can never reach an
/// owner's approval screen as if it were the caption.
/// </summary>
public class ClaudeCaptionGenerator : ICaptionGenerator
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly AnthropicClient _client;
    private readonly AiOptions _options;
    private readonly ILogger<ClaudeCaptionGenerator> _logger;

    public ClaudeCaptionGenerator(
        IOptions<AiOptions> options,
        ILogger<ClaudeCaptionGenerator> logger)
    {
        _options = options.Value;
        _logger = logger;

        // An empty key is not an error here: the SDK also resolves ANTHROPIC_API_KEY and an
        // `ant auth login` profile on its own.
        _client = string.IsNullOrWhiteSpace(_options.ApiKey)
            ? new AnthropicClient()
            : new AnthropicClient { ApiKey = _options.ApiKey };
    }

    public async Task<CaptionResult> GenerateAsync(
        CaptionRequest request,
        CancellationToken ct = default)
    {
        var parameters = new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = _options.MaxTokens,
            System = CaptionPrompt.System,
            OutputConfig = new OutputConfig
            {
                Effort = ParseEffort(_options.Effort),
                Format = new JsonOutputFormat
                {
                    Schema = ToSchemaElements(CaptionPrompt.ResponseSchema),
                },
            },
            Messages =
            [
                new()
                {
                    Role = Role.User,
                    Content = CaptionPrompt.BuildUserMessage(request),
                },
            ],
        };

        var response = await _client.Messages.Create(parameters, cancellationToken: ct);

        if (response.StopReason == "refusal")
        {
            _logger.LogWarning(
                "Caption generation was declined for product '{Product}'.", request.ProductName);

            throw new InvalidOperationException(
                "The caption could not be generated for this product.");
        }

        var json = response.Content
            .Select(block => block.Value)
            .OfType<TextBlock>()
            .Select(text => text.Text)
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("The caption response was empty.");
        }

        var result = JsonSerializer.Deserialize<CaptionResult>(json, SerializerOptions);

        if (result is null || string.IsNullOrWhiteSpace(result.Caption))
        {
            throw new InvalidOperationException("The caption response could not be read.");
        }

        _logger.LogInformation(
            "Generated a {Language} caption with {Prompt} ({Input} in, {Output} out).",
            result.Language,
            CaptionPrompt.Version,
            response.Usage.InputTokens,
            response.Usage.OutputTokens);

        return result;
    }

    private static Effort ParseEffort(string value) => value.ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "high" => Effort.High,
        _ => Effort.Low,
    };

    /// <summary>The SDK takes the schema as JSON elements; the prompt file keeps it readable.</summary>
    private static Dictionary<string, JsonElement> ToSchemaElements(
        IReadOnlyDictionary<string, object> schema) =>
        schema.ToDictionary(
            pair => pair.Key,
            pair => JsonSerializer.SerializeToElement(pair.Value));
}
