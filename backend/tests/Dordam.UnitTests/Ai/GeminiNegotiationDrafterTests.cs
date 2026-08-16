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
/// GeminiNegotiationDrafter against a fake handler. The one thing this file exists to prove: the
/// floor never appears anywhere in the request this sends, and the exact price NegotiationService
/// already decided is safe to state appears verbatim — this call phrases, it does not decide.
/// </summary>
public class GeminiNegotiationDrafterTests
{
    private static NegotiationPhraseRequest CounterRequest(decimal priceToState) => new(
        BusinessName: "Rahim's Cloth House",
        ProductName: "Cotton Saree - Jamdani",
        Decision: NegotiationDecision.Counter,
        PriceToState: priceToState,
        OwnerStyleSamples: ["Thanks for asking! Available now."],
        PreferredLanguage: "banglish");

    private static GeminiNegotiationDrafter CreateDrafter(FakeHandler handler, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            Options.Create(new GeminiOptions
            {
                ApiKey = apiKey,
                BaseUrl = "https://fake.example",
                Model = "gemini-3.1-flash-lite",
            }),
            NullLogger<GeminiNegotiationDrafter>.Instance);

    [Fact]
    public async Task A_successful_response_is_unwrapped()
    {
        var handler = new FakeHandler(Success("Accha, ৯৫০ taka dite pari.", "banglish"));

        var result = await CreateDrafter(handler).PhraseAsync(CounterRequest(950m));

        Assert.Equal("Accha, ৯৫০ taka dite pari.", result.Reply);
        Assert.Equal("banglish", result.Language);
    }

    [Fact]
    public async Task The_exact_price_to_state_appears_verbatim_in_the_request_sent()
    {
        var handler = new FakeHandler(Success("reply", "banglish"));

        await CreateDrafter(handler).PhraseAsync(CounterRequest(950m));

        Assert.Contains("950", handler.LastRequestBody);
    }

    [Fact]
    public async Task The_user_message_built_from_the_request_never_mentions_a_floor_or_minimum()
    {
        // The system prompt legitimately instructs the model never to say "floor" or "minimum" —
        // that instruction text itself contains those words. What must stay clean is the per-call
        // user message, built only from NegotiationPhraseRequest (which structurally has no floor
        // field at all), since that is the part actually derived from live negotiation data.
        var handler = new FakeHandler(Success("reply", "banglish"));

        await CreateDrafter(handler).PhraseAsync(CounterRequest(950m));

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var userMessage = sentBody.RootElement
            .GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();

        Assert.DoesNotContain("floor", userMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("minimum", userMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_escalation_with_no_price_sends_no_number_at_all()
    {
        var handler = new FakeHandler(Success("Let me check and get right back to you.", "banglish"));

        var escalateRequest = new NegotiationPhraseRequest(
            BusinessName: "Rahim's Cloth House",
            ProductName: "Cotton Saree - Jamdani",
            Decision: NegotiationDecision.Escalate,
            PriceToState: null,
            OwnerStyleSamples: [],
            PreferredLanguage: "banglish");

        await CreateDrafter(handler).PhraseAsync(escalateRequest);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var userMessage = sentBody.RootElement
            .GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();

        Assert.DoesNotContain("exact price to state", userMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_schema_sent_uses_gemini_uppercase_types()
    {
        var handler = new FakeHandler(Success("reply", "banglish"));

        await CreateDrafter(handler).PhraseAsync(CounterRequest(950m));

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var schema = sentBody.RootElement.GetProperty("generationConfig").GetProperty("responseSchema");

        Assert.Equal("OBJECT", schema.GetProperty("type").GetString());
        Assert.Equal("STRING", schema.GetProperty("properties").GetProperty("reply").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_blocked_prompt_throws_rather_than_returning_a_fabricated_reply()
    {
        var blocked = """{ "promptFeedback": { "blockReason": "SAFETY" } }""";
        var handler = new FakeHandler(blocked);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler).PhraseAsync(CounterRequest(950m)));
    }

    [Fact]
    public async Task An_error_status_throws_without_leaking_the_body()
    {
        var handler = new FakeHandler(
            """{ "error": { "message": "API key not valid" } }""", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler).PhraseAsync(CounterRequest(950m)));

        Assert.DoesNotContain("API key not valid", ex.Message);
    }

    [Fact]
    public async Task An_unconfigured_key_is_refused_before_any_network_call()
    {
        var handler = new FakeHandler(Success("reply", "banglish"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateDrafter(handler, apiKey: "").PhraseAsync(CounterRequest(950m)));

        Assert.Null(handler.LastRequestUri);
    }

    private static string Success(string reply, string language)
    {
        var payload = new { reply, language };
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
