using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Messenger;

/// <summary>
/// Reads a customer's name via <c>GET /{psid}?fields=first_name,last_name</c> using the Page
/// token — the same conventions as <see cref="GraphMessengerClient"/> (Bearer header for the
/// token, <see cref="GraphError"/> for the failure path), except the proof travels as a query
/// parameter because this is a GET with no body to carry it.
///
/// Meta only returns a profile when the Page holds <c>pages_messaging</c> and the person has
/// actually messaged it, and people can withhold their profile — so "no name" is an ordinary
/// outcome here, not a fault. Every failure path returns null rather than throwing, because the
/// caller is webhook ingest and a display name is never worth failing a delivery over.
/// </summary>
public class GraphMessengerProfileClient(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphMessengerProfileClient> logger) : IMessengerProfileClient
{
    private readonly MetaOptions _options = options.Value;

    public async Task<string?> GetUserNameAsync(
        string customerExternalId,
        string pageAccessToken,
        CancellationToken ct = default)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}/" +
            $"{Uri.EscapeDataString(customerExternalId)}?fields=first_name,last_name";

        if (_options.RequireAppSecretProof)
        {
            url += "&appsecret_proof=" +
                GraphAppSecretProof.For(pageAccessToken, _options.AppSecret);
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, url);
        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", pageAccessToken);

        try
        {
            using var response = await http.SendAsync(httpRequest, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var (message, _) = GraphError.Read(
                    responseBody, "Facebook did not return the customer's profile.");

                // Information rather than Warning: a Page without pages_messaging granted hits
                // this on every new thread, which is a setup gap to notice, not an incident.
                logger.LogInformation(
                    "Graph API did not return a Messenger profile: {Status} {Message}",
                    (int)response.StatusCode,
                    message);

                return null;
            }

            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;

            var first = root.TryGetProperty("first_name", out var firstName)
                ? firstName.GetString()
                : null;

            var last = root.TryGetProperty("last_name", out var lastName)
                ? lastName.GetString()
                : null;

            var name = string.Join(
                ' ',
                new[] { first, last }.Where(part => !string.IsNullOrWhiteSpace(part)));

            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach the Graph API to read a Messenger profile.");

            return null;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Could not parse the Graph API Messenger profile response.");

            return null;
        }
    }
}
