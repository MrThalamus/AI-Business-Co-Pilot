namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Subscribes a connected Page to this app's webhook. Configuring the Webhooks product in the Meta
/// App dashboard only makes the app *able* to receive events — each individual Page still has to
/// opt in separately via <c>POST /{page-id}/subscribed_apps</c>, using that Page's own access
/// token, or Meta never actually delivers comment/message events for it.
/// </summary>
public interface IPageWebhookSubscriber
{
    /// <summary>
    /// Best-effort by design: a failure here should never block connecting the Page for
    /// publishing, which is why callers treat the return value as informational, not fatal.
    /// </summary>
    Task<bool> SubscribeAsync(string pageId, string pageAccessToken, CancellationToken ct = default);
}
