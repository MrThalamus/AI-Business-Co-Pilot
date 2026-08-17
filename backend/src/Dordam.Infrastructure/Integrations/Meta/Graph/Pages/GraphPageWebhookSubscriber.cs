using System.Net.Http.Headers;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Pages;

/// <summary>
/// Calls <c>POST /{page-id}/subscribed_apps</c> so Meta actually starts delivering webhook events
/// for this Page — see <see cref="IPageWebhookSubscriber"/>'s class doc for why this is a separate
/// step from the app-level Webhooks product configuration.
/// </summary>
public class GraphPageWebhookSubscriber(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphPageWebhookSubscriber> logger) : IPageWebhookSubscriber
{
    /// <summary>
    /// The two event types this app actually handles — see MetaWebhookController /
    /// CommentWebhookIngestService / MessengerWebhookIngestService. Subscribing to more than the
    /// app reads would just be unused traffic.
    /// </summary>
    private const string SubscribedFields = "feed,messages";

    private readonly MetaOptions _options = options.Value;

    public async Task<bool> SubscribeAsync(
        string pageId, string pageAccessToken, CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/{pageId}/subscribed_apps"
            + $"?subscribed_fields={SubscribedFields}";

        if (_options.RequireAppSecretProof)
        {
            url += $"&appsecret_proof={GraphAppSecretProof.For(pageAccessToken, _options.AppSecret)}";
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pageAccessToken);

            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var (message, _) = GraphError.Read(body, "Facebook would not subscribe this Page to webhooks.");

                logger.LogWarning(
                    "Graph rejected a webhook subscription for Page {PageId}: {Message}", pageId, message);

                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Facebook to subscribe Page {PageId} to webhooks.", pageId);

            return false;
        }
    }
}
