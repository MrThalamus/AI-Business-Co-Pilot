namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Resend (resend.com) settings for transactional email. Empty by default: unset, ResendEmailSender
/// logs and skips instead of failing the request that triggered the send — the same "degrade
/// honestly" choice RemoveBgImageRefiner makes when its own key is missing.
/// </summary>
public class ResendOptions
{
    public const string SectionName = "Resend";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Resend's own shared sandbox address. Works with no domain verification, but Resend only lets
    /// it deliver to the email the Resend account itself was signed up with — enough to develop and
    /// test this flow end to end. Verifying a real domain in Resend and setting this to an address
    /// on it is what lifts that restriction for production.
    /// </summary>
    public string FromEmail { get; set; } = "SalesPilot <onboarding@resend.dev>";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
