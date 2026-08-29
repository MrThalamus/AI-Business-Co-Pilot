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

    /// <summary>
    /// Reads back what Meta currently has on file for this Page — a plain <c>GET</c>, so it can be
    /// called any time to check whether <see cref="SubscribeAsync"/> actually stuck, without
    /// re-subscribing. Exists because that call is best-effort and its failure does not roll back
    /// the Page connection, so this is the only way to later confirm the subscription is real.
    /// </summary>
    Task<PageWebhookSubscriptionStatus> GetSubscriptionStatusAsync(
        string pageId, string pageAccessToken, CancellationToken ct = default);
}

/// <summary>
/// <paramref name="Reachable"/> is false when Meta could not be asked at all (network failure,
/// rejected token) — distinct from a successful call that reports an empty
/// <paramref name="SubscribedFields"/>, which means the Page is genuinely not subscribed to
/// anything.
/// </summary>
public record PageWebhookSubscriptionStatus(bool Reachable, IReadOnlyList<string> SubscribedFields)
{
    public bool MessagesSubscribed => SubscribedFields.Contains("messages");

    public bool FeedSubscribed => SubscribedFields.Contains("feed");
}
