namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Facebook/Meta app settings. The app secret lives in user secrets or environment variables —
/// never in appsettings.json, and never in anything the frontend can reach.
/// </summary>
public class MetaOptions
{
    public const string SectionName = "Meta";

    public string GraphBaseUrl { get; set; } = "https://graph.facebook.com";

    public string ApiVersion { get; set; } = "v21.0";

    public string AppId { get; set; } = string.Empty;

    public string AppSecret { get; set; } = string.Empty;
}
