using System.Net.Http.Headers;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Integrations.Meta.Graph.Pages;

/// <summary>
/// Lists the Pages a Facebook account administers, via <c>/me/accounts</c>.
/// </summary>
public class GraphPageDirectory(
    HttpClient http,
    IOptions<MetaOptions> options,
    ILogger<GraphPageDirectory> logger) : IPageDirectory
{
    /// <summary>The task Graph reports for an account allowed to publish to a Page.</summary>
    private const string CreateContentTask = "CREATE_CONTENT";

    /// <summary>
    /// Stop following the cursor eventually. A seller with hundreds of Pages is not this product's
    /// user, and an unbounded follow-the-next-link loop against a remote host inside a request is
    /// a hang waiting for a bad day.
    /// </summary>
    private const int MaxPagesOfResults = 3;

    private readonly MetaOptions _options = options.Value;

    public async Task<PageListResult> ListManagedPagesAsync(
        string userAccessToken,
        CancellationToken ct = default)
    {
        var url = BuildFirstUrl(userAccessToken);
        var collected = new List<ManagedPage>();

        try
        {
            for (var fetched = 0; fetched < MaxPagesOfResults && url is not null; fetched++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userAccessToken);

                using var response = await http.SendAsync(request, ct);

                var body = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    var (message, tokenRejected) =
                        GraphError.Read(body, "Facebook would not list your Pages.");

                    logger.LogWarning(
                        "Graph rejected a Page listing: {Status}, token rejected: {TokenRejected}.",
                        (int)response.StatusCode,
                        tokenRejected);

                    return new PageListResult(false, [], message, tokenRejected, false);
                }

                using var document = JsonDocument.Parse(body);

                collected.AddRange(ReadPages(document.RootElement));

                url = ReadNextUrl(document.RootElement);
            }

            return new PageListResult(true, collected, null, false, false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach Facebook to list Pages.");

            return new PageListResult(false, [], "Could not reach Facebook.", false, true);
        }
        catch (JsonException)
        {
            return new PageListResult(
                false, [], "Facebook returned an unreadable response.", false, false);
        }
    }

    private string BuildFirstUrl(string userAccessToken)
    {
        var url = $"{_options.GraphBaseUrl.TrimEnd('/')}/{_options.ApiVersion}"
            + "/me/accounts?fields=id,name,access_token,tasks&limit=100";

        if (_options.RequireAppSecretProof)
        {
            url += $"&appsecret_proof={GraphAppSecretProof.For(userAccessToken, _options.AppSecret)}";
        }

        return url;
    }

    private static IEnumerable<ManagedPage> ReadPages(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data))
        {
            yield break;
        }

        foreach (var element in data.EnumerateArray())
        {
            var id = element.TryGetProperty("id", out var i) ? i.GetString() : null;
            var name = element.TryGetProperty("name", out var n) ? n.GetString() : null;
            var token = element.TryGetProperty("access_token", out var t) ? t.GetString() : null;

            if (id is null || token is null)
            {
                continue;
            }

            var canCreateContent = element.TryGetProperty("tasks", out var tasks)
                && tasks.EnumerateArray().Any(task => task.GetString() == CreateContentTask);

            yield return new ManagedPage(id, name ?? id, token, canCreateContent);
        }
    }

    private static string? ReadNextUrl(JsonElement root) =>
        root.TryGetProperty("paging", out var paging) && paging.TryGetProperty("next", out var next)
            ? next.GetString()
            : null;
}
