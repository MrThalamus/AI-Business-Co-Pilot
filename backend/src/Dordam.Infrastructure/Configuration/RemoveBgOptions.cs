namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// remove.bg settings. The key comes from user secrets or the environment, never from
/// appsettings.json.
/// </summary>
public class RemoveBgOptions
{
    public const string SectionName = "RemoveBg";

    /// <summary>
    /// A free-trial key from remove.bg — no card required to sign up, and the trial covers a
    /// small number of calls. Empty means refinement is skipped, the same as no provider at all.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.remove.bg/v1.0";

    /// <summary>
    /// "preview" (≤0.25MP) rather than "auto" or "full" — full resolution costs more of the free
    /// quota per call, and a Facebook feed photo does not need it.
    /// </summary>
    public string Size { get; set; } = "preview";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
