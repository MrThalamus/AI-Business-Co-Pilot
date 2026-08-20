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
/// GeminiReplyDrafter against a fake handler. The two things that matter most here, beyond the
/// mechanics already proven for GeminiCaptionGenerator: the escalation and confidence signals
/// round-trip correctly, and only the single latest customer message is ever sent — never a
/// thread history, which is the concept note's own privacy line.
/// </summary>
public class GeminiReplyDrafterTests
{
    private static readonly ReplyDraftRequest Request = new(
        BusinessName: "Rahim's Cloth House",
        ProductName: "Cotton Saree - Jamdani",
        ProductDescription: "Handloom, 100% cotton",
        Price: 5000m,
        InStock: true,
        NegotiationEnabled: false,
        CustomerMessageText: "Is this available in blue?",
        OwnerStyleSamples: ["Thanks for asking! Available now."],
        PreferredLanguage: "banglish");

    private static GeminiReplyDrafter CreateDrafter(FakeHandler handler, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            Options.Create(new GeminiOptions
            {
                ApiKey = apiKey,
                BaseUrl = "https://fake.example",
                Model = "gemini-3.1-flash-lite",
            }),
            NullLogger<GeminiReplyDrafter>.Instance);

    [Fact]
    public async Task A_successful_response_is_unwrapped_with_both_escalation_and_confidence()
    {
        var handler = new FakeHandler(Success(
            reply: "Ei muhurte blue color ta nei, kintu red ache.",
            confidence: 0.8,
            requiresEscalation: false,
            escalationReason: "",
            language: "banglish"));

        var result = await CreateDrafter(handler).DraftAsync(Request);

        Assert.Equal("Ei muhurte blue color ta nei, kintu red ache.", result.Reply);
        Assert.Equal(0.8, result.Confidence);
        Assert.False(result.RequiresEscalation);
        Assert.Null(result.EscalationReason);
    }

    [Fact]
    public async Task Category_and_auto_reply_eligibility_round_trip()
    {
        var handler = new FakeHandler(Success(
            reply: "We're open 10am-8pm every day.",
            confidence: 0.97,
            requiresEscalation: false,
            escalationReason: "",
            language: "banglish",
            category: "business_hours",
            isAutoReplyEligible: true));

        var result = await CreateDrafter(handler).DraftAsync(Request);

        Assert.Equal("business_hours", result.Category);
        Assert.True(result.IsAutoReplyEligible);
    }

    [Fact]
    public async Task An_empty_escalation_reason_is_normalized_to_null()
    {
        var handler = new FakeHandler(Success("reply", 0.9, false, "", "banglish"));

        var result = await CreateDrafter(handler).DraftAsync(Request);

        Assert.Null(result.EscalationReason);
    }

    [Fact]
    public async Task A_populated_escalation_reason_survives()
    {
        var handler = new FakeHandler(Success(
            "reply", 0.9, true, "Customer is asking for a discount.", "banglish"));

        var result = await CreateDrafter(handler).DraftAsync(Request);

        Assert.True(result.RequiresEscalation);
        Assert.Equal("Customer is asking for a discount.", result.EscalationReason);
    }

    [Fact]
    public async Task Only_the_single_customer_message_is_sent_never_a_thread()
    {
        var handler = new FakeHandler(Success("reply", 0.9, false, "", "banglish"));

        await CreateDrafter(handler).DraftAsync(Request);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var userMessage = sentBody.RootElement
            .GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();

        Assert.Contains(Request.CustomerMessageText, userMessage);

        // The narrowness is structural, not a filter applied here — ReplyDraftRequest simply has
        // no field for a message history, so there is nothing for BuildUserMessage to include.
        Assert.DoesNotContain("history", userMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_schema_sent_uses_gemini_uppercase_types()
    {
        var handler = new FakeHandler(Success("reply", 0.9, false, "", "banglish"));

        await CreateDrafter(handler).DraftAsync(Request);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var schema = sentBody.RootElement.GetProperty("generationConfig").GetProperty("responseSchema");

        Assert.Equal("OBJECT", schema.GetProperty("type").GetString());
        Assert.Equal("BOOLEAN", schema.GetProperty("properties").GetProperty("requiresEscalation").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_blocked_prompt_throws_rather_than_returning_a_fabricated_reply()
    {
        var blocked = """{ "promptFeedback": { "blockReason": "SAFETY" } }""";
        var handler = new FakeHandler(blocked);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler).DraftAsync(Request));
    }

    [Fact]
    public async Task An_error_status_throws_without_leaking_the_body()
    {
        var handler = new FakeHandler(
            """{ "error": { "message": "API key not valid" } }""", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler).DraftAsync(Request));

        Assert.DoesNotContain("API key not valid", ex.Message);
    }

    [Fact]
    public async Task An_unconfigured_key_is_refused_before_any_network_call()
    {
        var handler = new FakeHandler(Success("reply", 0.9, false, "", "banglish"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler, apiKey: "").DraftAsync(Request));

        Assert.Null(handler.LastRequestUri);
    }

    private static string Success(
        string reply,
        double confidence,
        bool requiresEscalation,
        string escalationReason,
        string language,
        string? category = null,
        bool isAutoReplyEligible = false)
    {
        var payload = new
        {
            reply, confidence, requiresEscalation, escalationReason, language,
            category, isAutoReplyEligible,
        };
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
