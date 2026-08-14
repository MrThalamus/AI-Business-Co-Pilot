using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Posts;

/// <summary>
/// Publishes a photo post via the Facebook Graph API. The Page token is sent as a form field and
/// never appears in the URL, so it cannot leak into request logs or proxy access logs.
/// </summary>
public class GraphPagePublisher(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphPagePublisher> logger) : IPagePublisher
{
    private readonly MetaOptions _options = options.Value;

    public async Task<PublishResult> PublishPhotoPostAsync(
        PublishRequest request,
        CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl}/{_options.ApiVersion}/{request.PageId}/photos";

        using var form = new MultipartFormDataContent();
        using var imageContent = new StreamContent(request.ImageStream);
        imageContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        form.Add(imageContent, "source", request.FileName);
        form.Add(new StringContent(request.Caption), "caption");
        form.Add(new StringContent("true"), "published");
        form.Add(new StringContent(request.PageAccessToken), "access_token");

        try
        {
            using var response = await http.PostAsync(url, form, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(body);
                var postId = document.RootElement.TryGetProperty("post_id", out var post)
                    ? post.GetString()
                    : document.RootElement.TryGetProperty("id", out var id)
                        ? id.GetString()
                        : null;

                logger.LogInformation("Published post {PostId} to page {PageId}.", postId, request.PageId);

                return new PublishResult(true, postId, null, false);
            }

            var (message, tokenRejected) = ReadGraphError(body);

            logger.LogWarning(
                "Graph API rejected a publish for page {PageId}: {Status} {Message}",
                request.PageId,
                (int)response.StatusCode,
                message);

            return new PublishResult(false, null, message, tokenRejected);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to publish a post.");

            return new PublishResult(false, null, "Could not reach Facebook. Try again.", false);
        }
    }

    /// <summary>
    /// Graph reports an expired or revoked token as error code 190 (subcodes distinguish the
    /// reason). That case is separated out so the owner is prompted to reconnect rather than
    /// shown a generic failure.
    /// </summary>
    private static (string Message, bool TokenRejected) ReadGraphError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            if (!document.RootElement.TryGetProperty("error", out var error))
            {
                return ("Facebook rejected the post.", false);
            }

            var message = error.TryGetProperty("message", out var m)
                ? m.GetString() ?? "Facebook rejected the post."
                : "Facebook rejected the post.";

            var code = error.TryGetProperty("code", out var c) && c.TryGetInt32(out var value)
                ? value
                : 0;

            return (message, code == 190);
        }
        catch (JsonException)
        {
            return ("Facebook returned an unreadable error.", false);
        }
    }
}
