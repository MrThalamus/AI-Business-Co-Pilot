using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Comments;

/// <summary>
/// Posts a private reply to a Facebook comment via <c>POST /{comment-id}/private_replies</c>. Same
/// conventions as <see cref="GraphCommentReplier"/> — Bearer header for the token, appsecret_proof
/// in the body, <see cref="GraphError"/> for the failure path.
/// </summary>
public class GraphCommentPrivateReplySender(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphCommentPrivateReplySender> logger) : ICommentPrivateReplySender
{
    private readonly MetaOptions _options = options.Value;

    public async Task<PrivateReplyResult> SendAsync(PrivateReplyRequest request, CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/" +
            $"{Uri.EscapeDataString(request.ExternalCommentId)}/private_replies";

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

            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation(
                    "Sent a private reply to the author of comment {CommentId}.", request.ExternalCommentId);

                return new PrivateReplyResult(true, null, false);
            }

            var responseBody = await response.Content.ReadAsStringAsync(ct);
            var (message, tokenRejected) =
                GraphError.Read(responseBody, "Facebook rejected the private reply.");

            logger.LogWarning(
                "Graph API rejected a private reply to comment {CommentId}: {Status} {Message}",
                request.ExternalCommentId,
                (int)response.StatusCode,
                message);

            return new PrivateReplyResult(false, message, tokenRejected);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to send a private reply.");

            return new PrivateReplyResult(false, "Could not reach Facebook. Try again.", false);
        }
    }
}
