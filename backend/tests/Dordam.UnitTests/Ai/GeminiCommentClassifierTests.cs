using System.Net;
using System.Text;
using System.Text.Json;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Ai.Providers;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Ai;

/// <summary>
/// GeminiCommentClassifier against a fake handler. Beyond the mechanics already proven for
/// GeminiReplyDrafter, this pins down the one thing unique to comments: the intent enum round
/// trips correctly, since that is what decides auto-reply eligibility before confidence is even
/// considered.
/// </summary>
public class GeminiCommentClassifierTests
{
    private static readonly CommentClassificationRequest Request = new(
        BusinessName: "Rahim's Cloth House",
        ProductName: "Cotton Saree - Jamdani",
        ProductDescription: "Handloom, 100% cotton",
        Price: 5000m,
        InStock: true,
        NegotiationEnabled: false,
        CommentText: "Is this available in blue?",
        OwnerInstructions: "Always mention free delivery inside Dhaka.",
        OwnerStyleSamples: ["Thanks for asking! Available now."],
        PreferredLanguage: "banglish");

    private static GeminiCommentClassifier CreateClassifier(FakeHandler handler, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            Options.Create(new GeminiOptions
            {
                ApiKey = apiKey,
                BaseUrl = "https://fake.example",
                Model = "gemini-3.1-flash-lite",
            }),
            NullLogger<GeminiCommentClassifier>.Instance);

    [Fact]
    public async Task A_successful_response_carries_intent_reply_and_confidence()
    {
        var handler = new FakeHandler(Success(
            intent: "availability",
            reply: "Ji available ache!",
            confidence: 0.85,
            requiresEscalation: false,
            escalationReason: "",
            language: "banglish"));

        var result = await CreateClassifier(handler).ClassifyAsync(Request);

        Assert.Equal("availability", result.Intent);
        Assert.Equal("Ji available ache!", result.Reply);
        Assert.Equal(0.85, result.Confidence);
        Assert.False(result.RequiresEscalation);
        Assert.Null(result.EscalationReason);
    }

    [Fact]
    public async Task An_empty_escalation_reason_is_normalized_to_null()
    {
        var handler = new FakeHandler(Success("price", "reply", 0.9, false, "", "banglish"));

        var result = await CreateClassifier(handler).ClassifyAsync(Request);

        Assert.Null(result.EscalationReason);
    }

    [Fact]
    public async Task A_complaint_intent_carries_through_even_when_the_reply_sounds_confident()
    {
        var handler = new FakeHandler(Success(
            "complaint", "Sorry to hear that, we'll look into it.", 0.95, true,
            "Complaint — needs owner review.", "banglish"));

        var result = await CreateClassifier(handler).ClassifyAsync(Request);

        Assert.Equal("complaint", result.Intent);
        Assert.True(result.RequiresEscalation);
    }

    [Fact]
    public async Task Only_the_single_comment_is_sent_never_other_comments()
    {
        var handler = new FakeHandler(Success("availability", "reply", 0.9, false, "", "banglish"));

        await CreateClassifier(handler).ClassifyAsync(Request);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var userMessage = sentBody.RootElement
            .GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();

        Assert.Contains(Request.CommentText, userMessage);
        Assert.Contains(Request.OwnerInstructions!, userMessage);
    }

    [Fact]
    public async Task The_schema_sent_includes_the_intent_enum_in_gemini_dialect()
    {
        var handler = new FakeHandler(Success("availability", "reply", 0.9, false, "", "banglish"));

        await CreateClassifier(handler).ClassifyAsync(Request);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var schema = sentBody.RootElement.GetProperty("generationConfig").GetProperty("responseSchema");
        var intentProperty = schema.GetProperty("properties").GetProperty("intent");

        Assert.Equal("STRING", intentProperty.GetProperty("type").GetString());

        var enumValues = intentProperty.GetProperty("enum").EnumerateArray()
            .Select(e => e.GetString())
            .ToList();

        Assert.Contains("availability", enumValues);
        Assert.Contains("complaint", enumValues);
        Assert.Contains("ambiguous", enumValues);
    }

    [Fact]
    public async Task A_blocked_prompt_throws_rather_than_returning_a_fabricated_reply()
    {
        var blocked = """{ "promptFeedback": { "blockReason": "SAFETY" } }""";
        var handler = new FakeHandler(blocked);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateClassifier(handler).ClassifyAsync(Request));
    }

    [Fact]
    public async Task An_error_status_throws_without_leaking_the_body()
    {
        var handler = new FakeHandler(
            """{ "error": { "message": "API key not valid" } }""", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateClassifier(handler).ClassifyAsync(Request));

        Assert.DoesNotContain("API key not valid", ex.Message);
    }

    [Fact]
    public async Task An_unconfigured_key_is_refused_before_any_network_call()
    {
        var handler = new FakeHandler(Success("availability", "reply", 0.9, false, "", "banglish"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateClassifier(handler, apiKey: "").ClassifyAsync(Request));

        Assert.Null(handler.LastRequestUri);
    }

    private static string Success(
        string intent, string reply, double confidence, bool requiresEscalation,
        string escalationReason, string language)
    {
        var payload = new { intent, reply, confidence, requiresEscalation, escalationReason, language };
        var text = JsonSerializer.Serialize(payload);

        return JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new { content = new { parts = new[] { new { text } }, role = "model" } },
            },
        });
    }

    private sealed class FakeHandler(
        string? responseBody = null,
        HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            LastRequestUri = request.RequestUri;
            LastRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(ct);

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody!, Encoding.UTF8, "application/json"),
            };
        }
    }
}
