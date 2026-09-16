using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Comments;

/// <summary>
/// Reads a post's comments via <c>GET /{post-id}/comments</c> — same conventions as
/// <see cref="Dordam.Infrastructure.Integrations.Meta.Graph.Messenger.GraphMessengerProfileClient"/>
/// (Bearer header, appsecret_proof as a query parameter, every failure path returns empty rather
/// than throwing).
///
/// Reads only the newest page Graph returns. This is a polling fallback meant to catch comments
/// within a few minutes of posting, not a full history backfill — a comment older than the first
/// page is one this poll cycle will not see, but the next cycle picks up whatever is newest at
/// that point, and <see cref="Dordam.Application.Modules.Webhooks.Handlers.ICommentWebhookIngestService"/>'s
/// own idempotency means nothing already stored is ever reprocessed.
/// </summary>
public class GraphPostCommentsReader(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphPostCommentsReader> logger) : IPostCommentsReader
{
    private readonly MetaOptions _options = options.Value;

    public async Task<IReadOnlyList<PolledComment>> GetCommentsAsync(
        string postExternalId, string pageAccessToken, CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/" +
            $"{Uri.EscapeDataString(postExternalId)}/comments" +
            "?fields=id,message,from{id,name},created_time&filter=stream&order=reverse_chronological";

        if (_options.RequireAppSecretProof)
        {
            url += "&appsecret_proof=" + GraphAppSecretProof.For(pageAccessToken, _options.AppSecret);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pageAccessToken);

        try
        {
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var (message, _) = GraphError.Read(body, "Facebook did not return this post's comments.");

                logger.LogInformation(
                    "Graph API did not return comments for post {PostId}: {Status} {Message}",
                    postExternalId, (int)response.StatusCode, message);

                return [];
            }

            using var document = JsonDocument.Parse(body);

            if (!document.RootElement.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var results = new List<PolledComment>();

            foreach (var item in data.EnumerateArray())
            {
                var id = item.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;

                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                var message = item.TryGetProperty("message", out var messageProp)
                    ? messageProp.GetString()
                    : null;

                string? senderId = null;
                string? senderName = null;

                if (item.TryGetProperty("from", out var from) && from.ValueKind == JsonValueKind.Object)
                {
                    senderId = from.TryGetProperty("id", out var senderIdProp) ? senderIdProp.GetString() : null;
                    senderName = from.TryGetProperty("name", out var senderNameProp) ? senderNameProp.GetString() : null;
                }

                long? createdTime = null;

                if (item.TryGetProperty("created_time", out var createdProp)
                    && createdProp.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(createdProp.GetString(), out var parsed))
                {
                    createdTime = parsed.ToUnixTimeSeconds();
                }

                // Temporary diagnostic: the ingest service silently drops anything missing message
                // or senderId as "malformed" with no detail on which field was absent. This pins
                // down whether Graph is withholding `from` specifically — the same shape a
                // permissions/access-level gate on pages_read_engagement would produce — versus
                // some other field, before this line is removed once the cause is confirmed.
                if (string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(senderId))
                {
                    logger.LogInformation(
                        "Comment {CommentId} on post {PostId}: message present={HasMessage}, "
                            + "from present={HasFrom}, senderId present={HasSenderId}.",
                        id, postExternalId,
                        !string.IsNullOrWhiteSpace(message),
                        item.TryGetProperty("from", out _),
                        !string.IsNullOrWhiteSpace(senderId));
                }

                results.Add(new PolledComment(id, message, senderId, senderName, createdTime));
            }

            return results;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to read comments for post {PostId}.", postExternalId);

            return [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Could not parse the Graph API comments response for post {PostId}.", postExternalId);

            return [];
        }
    }
}
