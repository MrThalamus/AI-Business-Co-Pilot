using System.Net;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Integrations.Meta.Graph.Comments;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// GraphCommentReplier against a fake handler. What matters: the request hits
/// /{comment-id}/comments, the token never appears in a logged URI, and a rejected token (code
/// 190) is detected the same way it already is for publishing and Messenger sends.
/// </summary>
public class GraphCommentReplierTests
{
    private static GraphCommentReplier CreateReplier(FakeHandler handler) =>
        new(
            new HttpClient(handler),
            Options.Create(new MetaOptions
            {
                GraphBaseUrl = "https://fake.example",
                ApiVersion = "v21.0",
                AppSecret = "test-secret",
                RequireAppSecretProof = true,
            }),
            NullLogger<GraphCommentReplier>.Instance);

    private static readonly ReplyToCommentRequest Request = new(
        PageAccessToken: "page-token-1001",
        ExternalCommentId: "1001_555",
        Text: "Ji, available ache!");

    [Fact]
    public async Task The_request_hits_comment_id_comments_with_the_message()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"id":"1001_556"}""");

        await CreateReplier(handler).ReplyAsync(Request);

        Assert.Equal("https://fake.example/v21.0/1001_555/comments", handler.LastRequestUri!.ToString());

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal(Request.Text, body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_page_token_travels_as_a_header_never_in_the_url()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"id":"1001_556"}""");

        await CreateReplier(handler).ReplyAsync(Request);

        Assert.DoesNotContain("page-token-1001", handler.LastRequestUri!.ToString());
        Assert.Equal("Bearer page-token-1001", handler.LastAuthorizationHeader);
    }

    [Fact]
    public async Task Appsecret_proof_is_included_when_required()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"id":"1001_556"}""");

        await CreateReplier(handler).ReplyAsync(Request);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.True(body.RootElement.TryGetProperty("appsecret_proof", out _));
    }

    [Fact]
    public async Task A_successful_reply_reports_the_graph_reply_id()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"id":"1001_999"}""");

        var result = await CreateReplier(handler).ReplyAsync(Request);

        Assert.True(result.Success);
        Assert.Equal("1001_999", result.ExternalReplyId);
        Assert.False(result.TokenRejected);
    }

    [Fact]
    public async Task A_code_190_error_is_reported_as_a_rejected_token()
    {
        var handler = new FakeHandler(
            HttpStatusCode.BadRequest,
            """{"error":{"message":"Error validating access token","code":190}}""");

        var result = await CreateReplier(handler).ReplyAsync(Request);

        Assert.False(result.Success);
        Assert.True(result.TokenRejected);
    }

    [Fact]
    public async Task An_unreachable_host_degrades_to_a_failure_result_instead_of_throwing()
    {
        var handler = new FakeHandler(exceptionToThrow: new HttpRequestException("DNS failure"));

        var result = await CreateReplier(handler).ReplyAsync(Request);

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
