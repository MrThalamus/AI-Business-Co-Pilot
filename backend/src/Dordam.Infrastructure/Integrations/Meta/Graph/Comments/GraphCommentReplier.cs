using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Comments;

/// <summary>
/// Posts a reply to a Facebook comment via <c>POST /{comment-id}/comments</c>. Same conventions as
/// <see cref="Dordam.Infrastructure.Integrations.Meta.Graph.Messenger.GraphMessengerClient"/> —
/// Bearer header for the token, appsecret_proof in the body, <see cref="GraphError"/> for the
/// failure path.
/// </summary>
public class GraphCommentReplier(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphCommentReplier> logger) : ICommentReplier
{
    private readonly MetaOptions _options = options.Value;

    public async Task<ReplyToCommentResult> ReplyAsync(
        ReplyToCommentRequest request,
        CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/" +
            $"{Uri.EscapeDataString(request.ExternalCommentId)}/comments";

        var body = new Dictionary<string, object>
        {
            ["message"] = request.Text,
        };

        if (_options.RequireAppSecretProof)
        {
            body["appsecret_proof"] =
                GraphAppSecretProof.For(request.PageAccessToken, _options.AppSecret);
        }

        using var content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", request.PageAccessToken);

        try
        {
            using var response = await http.SendAsync(httpRequest, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(responseBody);
                var replyId = document.RootElement.TryGetProperty("id", out var id)
                    ? id.GetString()
                    : null;

                logger.LogInformation(
                    "Posted a reply to comment {CommentId}.", request.ExternalCommentId);

                return new ReplyToCommentResult(true, replyId, null, false);
            }

            var (message, tokenRejected) =
                GraphError.Read(responseBody, "Facebook rejected the comment reply.");

            logger.LogWarning(
                "Graph API rejected a comment reply to {CommentId}: {Status} {Message}",
                request.ExternalCommentId,
                (int)response.StatusCode,
                message);

            return new ReplyToCommentResult(false, null, message, tokenRejected);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to post a comment reply.");

            return new ReplyToCommentResult(false, null, "Could not reach Facebook. Try again.", false);
        }
    }
}
