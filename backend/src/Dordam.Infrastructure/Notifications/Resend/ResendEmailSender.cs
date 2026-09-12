using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Notifications.Resend;

/// <summary>
/// Sends transactional email through Resend's HTTP API — a plain POST, not their SDK, matching this
/// codebase's usual hand-rolled HttpClient style for a small JSON call (see GraphMessengerClient).
///
/// Never throws. A missing Resend:ApiKey or a failed send is logged and swallowed rather than
/// propagated, because the only callers (registration, resend-verification) must still succeed for
/// the owner even when the mail provider is unreachable or unconfigured — the same "degrade
/// honestly" choice RemoveBgImageRefiner makes.
/// </summary>
public class ResendEmailSender(
    HttpClient http,
    IOptions<ResendOptions> options,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    private readonly ResendOptions _options = options.Value;

    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            logger.LogWarning(
                "Resend is not configured (Resend:ApiKey is empty) — skipped sending \"{Subject}\" to {Email}.",
                subject,
                toEmail);

            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new
            {
                from = _options.FromEmail,
                to = new[] { toEmail },
                subject,
                html = htmlBody,
            }),
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        try
        {
            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation("Sent \"{Subject}\" via Resend.", subject);
                return;
            }

            var body = await response.Content.ReadAsStringAsync(ct);

            logger.LogWarning(
                "Resend rejected an email: {Status} {Body}", (int)response.StatusCode, body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Resend to send \"{Subject}\".", subject);
        }
    }
}
