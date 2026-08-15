using System.Net;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Integrations.Meta.Graph.Messenger;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// GraphMessengerClient against a fake handler — no real Graph call. What matters: the request
/// shape Meta actually expects, that the token never appears in a logged URI, and that a rejected
/// token (code 190) is detected the same way it already is for publishing a post.
/// </summary>
public class GraphMessengerClientTests
{
    private static GraphMessengerClient CreateClient(FakeHandler handler) =>
        new(
            new HttpClient(handler),
            Options.Create(new MetaOptions
            {
                GraphBaseUrl = "https://fake.example",
                ApiVersion = "v21.0",
                AppSecret = "test-secret",
                RequireAppSecretProof = true,
            }),
            NullLogger<GraphMessengerClient>.Instance);

    private static readonly SendMessageRequest Request = new(
        PageId: "1001",
        PageAccessToken: "page-token-1001",
        RecipientId: "customer-psid-1",
        Text: "Thanks for asking! Yes, it's in stock.");

    [Fact]
    public async Task The_request_hits_me_messages_with_the_recipient_and_text()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"recipient_id":"customer-psid-1","message_id":"mid.123"}""");

        await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.Equal("https://fake.example/v21.0/me/messages", handler.LastRequestUri!.ToString());

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("customer-psid-1", body.RootElement.GetProperty("recipient").GetProperty("id").GetString());
        Assert.Equal(Request.Text, body.RootElement.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal("RESPONSE", body.RootElement.GetProperty("messaging_type").GetString());
    }

    [Fact]
    public async Task The_page_token_travels_as_a_header_never_in_the_url_or_logged_body_key()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"message_id":"mid.123"}""");

        await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.DoesNotContain("page-token-1001", handler.LastRequestUri!.ToString());
        Assert.Equal("Bearer page-token-1001", handler.LastAuthorizationHeader);
    }

    [Fact]
    public async Task Appsecret_proof_is_included_when_required()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"message_id":"mid.123"}""");

        await CreateClient(handler).SendTextMessageAsync(Request);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.True(body.RootElement.TryGetProperty("appsecret_proof", out _));
    }

    [Fact]
    public async Task A_successful_send_reports_the_graph_message_id()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"message_id":"mid.999"}""");

        var result = await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.True(result.Success);
        Assert.Equal("mid.999", result.ExternalMessageId);
        Assert.False(result.TokenRejected);
    }

    [Fact]
    public async Task A_code_190_error_is_reported_as_a_rejected_token()
    {
        var handler = new FakeHandler(
            HttpStatusCode.BadRequest,
            """{"error":{"message":"Error validating access token","code":190}}""");

        var result = await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.False(result.Success);
        Assert.True(result.TokenRejected);
    }

    [Fact]
    public async Task An_ordinary_graph_error_is_not_a_token_rejection()
    {
        var handler = new FakeHandler(
            HttpStatusCode.BadRequest,
            """{"error":{"message":"Recipient not reachable","code":551}}""");

        var result = await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.False(result.Success);
        Assert.False(result.TokenRejected);
    }

    [Fact]
    public async Task An_unreachable_host_degrades_to_a_failure_result_instead_of_throwing()
    {
        var handler = new FakeHandler(exceptionToThrow: new HttpRequestException("DNS failure"));

        var result = await CreateClient(handler).SendTextMessageAsync(Request);

        Assert.False(result.Success);
        Assert.False(result.TokenRejected);
    }

    private sealed class FakeHandler(
        HttpStatusCode? statusCode = null,
        string? responseBody = null,
        Exception? exceptionToThrow = null) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        public string? LastRequestBody { get; private set; }

        public string? LastAuthorizationHeader { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            LastRequestUri = request.RequestUri;
            LastAuthorizationHeader = request.Headers.Authorization?.ToString();
            LastRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(ct);

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            return new HttpResponseMessage(statusCode ?? HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody ?? "{}", Encoding.UTF8, "application/json"),
            };
        }
    }
}
