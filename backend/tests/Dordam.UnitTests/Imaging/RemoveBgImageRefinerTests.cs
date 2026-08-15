using System.Net;
using System.Text;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Imaging.Providers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Imaging;

/// <summary>
/// remove.bg runs on a free-trial key with a limited call allowance, so the behaviour that
/// matters most here is what happens when it is unconfigured or refuses the call: the pipeline
/// must degrade to the same honest "not refined" result as the no-op refiner, never throw, and
/// never claim a photo was cleaned up when it was not.
/// </summary>
public class RemoveBgImageRefinerTests
{
    private static readonly Guid BusinessId = Guid.CreateVersion7();

    private static RemoveBgImageRefiner CreateRefiner(
        FakeHandler handler, FakeStorage storage, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            storage,
            Options.Create(new RemoveBgOptions
            {
                ApiKey = apiKey,
                BaseUrl = "https://fake.example/v1.0",
                Size = "preview",
            }),
            NullLogger<RemoveBgImageRefiner>.Instance);

    [Fact]
    public async Task An_unconfigured_key_skips_without_any_network_call()
    {
        var handler = new FakeHandler();
        var storage = new FakeStorage();

        var result = await CreateRefiner(handler, storage, apiKey: "")
            .RefineAsync(BusinessId, "raw.png");

        Assert.False(result.WasRefined);
        Assert.Null(result.RefinedImageUrl);
        Assert.Null(handler.LastRequestUri);
        Assert.Empty(storage.Saved);
    }

    [Fact]
    public async Task A_successful_call_saves_the_result_and_reports_it_as_refined()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, [9, 9, 9]);
        var storage = new FakeStorage();

        var result = await CreateRefiner(handler, storage).RefineAsync(BusinessId, "raw.png");

        Assert.True(result.WasRefined);
        Assert.Equal("remove.bg", result.ProviderName);
        Assert.NotNull(result.RefinedImageUrl);

        var saved = Assert.Single(storage.Saved);
        Assert.Equal(BusinessId, saved.BusinessId);
        Assert.Equal("image/png", saved.ContentType);
    }

    [Fact]
    public async Task The_api_key_travels_as_a_header_not_a_query_string()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, [1]);
        var storage = new FakeStorage();

        await CreateRefiner(handler, storage, "secret-trial-key").RefineAsync(BusinessId, "raw.png");

        Assert.DoesNotContain("secret-trial-key", handler.LastRequestUri!.ToString());
        Assert.Equal("secret-trial-key", handler.LastApiKeyHeader);
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired)] // free-trial allowance used up
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task A_provider_refusal_degrades_to_unrefined_instead_of_throwing(HttpStatusCode status)
    {
        var handler = new FakeHandler(status, []);
        var storage = new FakeStorage();

        var result = await CreateRefiner(handler, storage).RefineAsync(BusinessId, "raw.png");

        Assert.False(result.WasRefined);
        Assert.Null(result.RefinedImageUrl);
        Assert.Empty(storage.Saved);
    }

    [Fact]
    public async Task An_unreachable_host_degrades_to_unrefined_instead_of_throwing()
    {
        var handler = new FakeHandler(exceptionToThrow: new HttpRequestException("DNS failure"));
        var storage = new FakeStorage();

        var result = await CreateRefiner(handler, storage).RefineAsync(BusinessId, "raw.png");

        Assert.False(result.WasRefined);
    }

    [Fact]
    public async Task A_missing_raw_image_degrades_to_unrefined_without_calling_the_provider()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, [1]);
        var storage = new FakeStorage { OpenReturnsNull = true };

        var result = await CreateRefiner(handler, storage).RefineAsync(BusinessId, "missing.png");

        Assert.False(result.WasRefined);
        Assert.Null(handler.LastRequestUri);
    }

    private sealed class FakeStorage : IFileStorage
    {
        public bool OpenReturnsNull { get; set; }

        public List<(Guid BusinessId, string FileName, string ContentType)> Saved { get; } = [];

        public Task<string> SaveAsync(
            Guid businessId, Stream content, string fileName, string contentType,
            CancellationToken ct = default)
        {
            Saved.Add((businessId, fileName, contentType));

            return Task.FromResult($"/uploads/{businessId}/{fileName}");
        }

        public Task<Stream?> OpenAsync(string url, CancellationToken ct = default) =>
            Task.FromResult(OpenReturnsNull ? null : (Stream?)new MemoryStream([1, 2, 3]));

        public Task DeleteAsync(string url, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeHandler(
        HttpStatusCode? statusCode = null,
        byte[]? responseBytes = null,
        Exception? exceptionToThrow = null) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        public string? LastApiKeyHeader { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            LastRequestUri = request.RequestUri;
            LastApiKeyHeader = request.Headers.TryGetValues("X-Api-Key", out var values)
                ? values.FirstOrDefault()
                : null;

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            var response = new HttpResponseMessage(statusCode ?? HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(responseBytes ?? []),
            };

            return Task.FromResult(response);
        }
    }
}
