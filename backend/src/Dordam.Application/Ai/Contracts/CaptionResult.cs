namespace Dordam.Application.Ai.Contracts;

/// <summary>
/// The shape the model must return for a caption. Parsed from a JSON schema-constrained response
/// rather than scraped out of free text, so a chatty preamble can never end up in a live post.
/// </summary>
public class CaptionResult
{
    /// <summary>The post body, ready to publish.</summary>
    public string Caption { get; set; } = null!;

    /// <summary>Hashtags without the leading '#', appended by the caller.</summary>
    public List<string> Hashtags { get; set; } = [];

    /// <summary>Which register the model actually wrote in: bangla, banglish, or english.</summary>
    public string Language { get; set; } = "banglish";
}
