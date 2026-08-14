namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Claude API settings. The key comes from user secrets or the environment, never from
/// appsettings.json.
/// </summary>
public class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>
    /// Leave empty to fall back to the SDK's own credential resolution (ANTHROPIC_API_KEY, or an
    /// `ant auth login` profile).
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "claude-opus-5";

    /// <summary>Captions are short; this is headroom, not a target.</summary>
    public int MaxTokens { get; set; } = 2000;

    /// <summary>low | medium | high | xhigh | max. A caption does not need deep reasoning.</summary>
    public string Effort { get; set; } = "low";
}
