namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Google Gemini settings — the free-tier caption provider. The key comes from user secrets or
/// the environment, never from appsettings.json, and never from anything the frontend can reach.
/// </summary>
public class GeminiOptions
{
    public const string SectionName = "Gemini";

    /// <summary>
    /// A free key from Google AI Studio (aistudio.google.com/apikey) — no billing account
    /// required. Empty means captioning is unavailable, the same "not configured" behaviour the
    /// rest of the co-pilot uses for missing credentials.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";

    /// <summary>
    /// Gemini's older numbered Flash models (2.0, 2.5) have been retired from the free API as of
    /// this writing — see aistudio.google.com for the current lineup before changing this.
    /// flash-lite specifically: a caption is two lines of text, not a reasoning task, and the
    /// larger Flash models spend hundreds of tokens "thinking" before writing it — pure overhead
    /// against a free quota that counts every token.
    /// </summary>
    public string Model { get; set; } = "gemini-3.1-flash-lite";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
