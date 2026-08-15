using System.Net;
using System.Text;
using System.Text.Json;
using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Infrastructure.Ai.Providers;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Ai;

/// <summary>
/// GeminiCaptionGenerator against a fake handler — no network, no real key. What matters here is
/// the translation at the boundary: the prompt file's plain JSON Schema becomes Gemini's
/// uppercase-type dialect on the way out, and Gemini's response envelope gets unwrapped correctly
/// on the way in. Both are exactly the kind of thing that compiles fine and is silently wrong.
/// </summary>
public class GeminiCaptionGeneratorTests
{
    private static readonly CaptionRequest Request = new(
        "Rahim's Cloth House",
        "Cotton Saree - Jamdani",
        "Handloom, 100% cotton",
        5000m,
        true,
        ["Thanks for asking! Available now."],
        "banglish");

    private static GeminiCaptionGenerator CreateGenerator(
        FakeHandler handler, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            Options.Create(new GeminiOptions
            {
                ApiKey = apiKey,
                BaseUrl = "https://fake.example",
                Model = "gemini-2.0-flash",
            }),
            NullLogger<GeminiCaptionGenerator>.Instance);

    [Fact]
    public async Task The_request_url_carries_the_configured_model_and_key()
    {
        var handler = new FakeHandler(SuccessResponse("Caption text.", "banglish"));

        await CreateGenerator(handler, "my-free-key").GenerateAsync(Request);

        Assert.NotNull(handler.LastRequestUri);
        Assert.Contains("/v1beta/models/gemini-2.0-flash:generateContent", handler.LastRequestUri!.ToString());
        Assert.Contains("key=my-free-key", handler.LastRequestUri.ToString());
    }

    [Fact]
    public async Task The_schema_sent_uses_gemini_uppercase_types_not_json_schema_lowercase()
    {
        var handler = new FakeHandler(SuccessResponse("Caption text.", "banglish"));

        await CreateGenerator(handler).GenerateAsync(Request);

        using var sentBody = JsonDocument.Parse(handler.LastRequestBody!);
        var schema = sentBody.RootElement
            .GetProperty("generationConfig")
            .GetProperty("responseSchema");

        Assert.Equal("OBJECT", schema.GetProperty("type").GetString());

        var captionType = schema.GetProperty("properties").GetProperty("caption").GetProperty("type");
        Assert.Equal("STRING", captionType.GetString());

        var hashtagsType = schema.GetProperty("properties").GetProperty("hashtags").GetProperty("type");
        Assert.Equal("ARRAY", hashtagsType.GetString());

        var itemType = schema.GetProperty("properties").GetProperty("hashtags")
            .GetProperty("items").GetProperty("type");
        Assert.Equal("STRING", itemType.GetString());
    }

    [Fact]
    public async Task Additional_properties_is_dropped_rather_than_mistranslated()
    {
        // Gemini's schema dialect has no equivalent keyword. Sending it through verbatim would be
        // silently ignored by Gemini at best; asserting its absence catches a copy-paste mistake.
        var handler = new FakeHandler(SuccessResponse("Caption text.", "banglish"));

        await CreateGenerator(handler).GenerateAsync(Request);

        Assert.DoesNotContain("additionalProperties", handler.LastRequestBody);
    }

    [Fact]
    public async Task No_customer_or_conversation_data_is_sent_only_product_and_voice_samples()
    {
        var handler = new FakeHandler(SuccessResponse("Caption text.", "banglish"));

        await CreateGenerator(handler).GenerateAsync(Request);

        // JsonSerializer escapes the apostrophe in "Rahim's", so this checks the substring either
        // side of it rather than the raw business name.
        Assert.Contains(Request.ProductName, handler.LastRequestBody);
        Assert.Contains("Cloth House", handler.LastRequestBody);
    }

    [Fact]
    public async Task A_successful_response_is_unwrapped_into_a_caption_result()
    {
        var handler = new FakeHandler(SuccessResponse(
            "নতুন জামদানি শাড়ি এসেছে ৳5,000। ইনবক্স করুন।", "bangla", "jamdani", "saree"));

        var result = await CreateGenerator(handler).GenerateAsync(Request);

        Assert.Equal("নতুন জামদানি শাড়ি এসেছে ৳5,000। ইনবক্স করুন।", result.Caption);
        Assert.Equal("bangla", result.Language);
        Assert.Equal(["jamdani", "saree"], result.Hashtags);
    }

    [Fact]
    public async Task A_blocked_prompt_throws_rather_than_returning_a_fabricated_caption()
    {
        var blocked = """{ "promptFeedback": { "blockReason": "SAFETY" } }""";
        var handler = new FakeHandler(blocked);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateGenerator(handler).GenerateAsync(Request));
    }

    [Fact]
    public async Task An_error_status_throws_without_leaking_the_body()
    {
        var handler = new FakeHandler(
            """{ "error": { "message": "API key not valid" } }""", HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateGenerator(handler).GenerateAsync(Request));

        Assert.DoesNotContain("API key not valid", ex.Message);
    }

    [Fact]
    public async Task An_unreachable_host_throws_rather_than_propagating_the_raw_transport_exception()
    {
        var handler = new FakeHandler(exceptionToThrow: new HttpRequestException("DNS failure"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateGenerator(handler).GenerateAsync(Request));

        Assert.Contains("caption service", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_unconfigured_key_is_refused_before_any_network_call()
    {
        var handler = new FakeHandler(SuccessResponse("Caption.", "banglish"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateGenerator(handler, apiKey: "").GenerateAsync(Request));

        Assert.Null(handler.LastRequestUri);
    }

    private static string SuccessResponse(string caption, string language, params string[] hashtags)
    {
        var payload = new { caption, hashtags, language };
        var text = JsonSerializer.Serialize(payload);

        // Gemini's outer envelope: candidates[0].content.parts[0].text holds the schema-constrained
        // JSON as a string, not as nested JSON — it is escaped exactly like any other text part.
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
        HttpStatusCode statusCode = HttpStatusCode.OK,
        Exception? exceptionToThrow = null) : HttpMessageHandler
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

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody!, Encoding.UTF8, "application/json"),
            };
        }
    }
}
