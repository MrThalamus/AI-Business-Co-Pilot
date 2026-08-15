using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Messenger;

/// <summary>
/// Sends a DM through the Messenger Send API. The Page token travels as a header, not a form
/// field — this call has no multipart form to hide it in the way <c>GraphPagePublisher</c> does,
/// so a header is the log-safe equivalent instead of a query string.
/// </summary>
public class GraphMessengerClient(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphMessengerClient> logger) : IMessengerClient
{
    private readonly MetaOptions _options = options.Value;

    public async Task<SendMessageResult> SendTextMessageAsync(
        SendMessageRequest request,
        CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/me/messages";

        var body = new Dictionary<string, object>
        {
            ["recipient"] = new { id = request.RecipientId },
            ["message"] = new { text = request.Text },
            ["messaging_type"] = "RESPONSE",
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
                var messageId = document.RootElement.TryGetProperty("message_id", out var id)
                    ? id.GetString()
                    : null;

                logger.LogInformation(
                    "Sent a Messenger reply to page {PageId}.", request.PageId);

                return new SendMessageResult(true, messageId, null, false);
            }

            var (message, tokenRejected) =
                GraphError.Read(responseBody, "Facebook rejected the message.");

            logger.LogWarning(
                "Graph API rejected a Messenger send for page {PageId}: {Status} {Message}",
                request.PageId,
                (int)response.StatusCode,
                message);

            return new SendMessageResult(false, null, message, tokenRejected);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to send a Messenger reply.");

            return new SendMessageResult(false, null, "Could not reach Facebook. Try again.", false);
        }
    }
}
