using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Messenger;

/// <summary>
/// Reads a customer's name via <c>GET /{psid}?fields=name</c>. Only available within Meta's
/// messaging window for that PSID (and only once the app has the relevant permission approved) —
/// a failure or empty result here is expected for some senders, not a sign anything is broken.
/// </summary>
public class GraphMessengerProfileClient(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphMessengerProfileClient> logger) : IMessengerProfileClient
{
    private readonly MetaOptions _options = options.Value;

    public async Task<string?> GetUserNameAsync(
        string psid, string pageAccessToken, CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/{psid}?fields=name";

        if (_options.RequireAppSecretProof)
        {
            url += $"&appsecret_proof={GraphAppSecretProof.For(pageAccessToken, _options.AppSecret)}";
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pageAccessToken);

        try
        {
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogInformation(
                    "Could not look up a Messenger sender's name: {Status} {Body}",
                    (int)response.StatusCode,
                    body);

                return null;
            }

            using var document = JsonDocument.Parse(body);

            return document.RootElement.TryGetProperty("name", out var name)
                ? name.GetString()
                : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogInformation(ex, "Could not reach Facebook to look up a Messenger sender's name.");

            return null;
        }
    }
}
