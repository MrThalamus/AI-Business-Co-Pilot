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

        // Proves the call comes from this app and not just from whoever holds the token. Meta only
        // enforces it when "Require app secret" is enabled in the dashboard, so without this the
        // day someone flips that switch is the day publishing stops.
        if (_options.RequireAppSecretProof)
        {
            form.Add(
                new StringContent(
                    GraphAppSecretProof.For(request.PageAccessToken, _options.AppSecret)),
                "appsecret_proof");
        }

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

            var (message, tokenRejected) = GraphError.Read(body, "Facebook rejected the post.");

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

}
