namespace Dordam.Application.Common.Interfaces.Notifications;

/// <summary>
/// Sends a single transactional email. Implementations never throw — a mail provider hiccup is not
/// a reason to fail the request that triggered it (registering, resending a verification link);
/// see ResendEmailSender's own doc for how that is handled.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}
