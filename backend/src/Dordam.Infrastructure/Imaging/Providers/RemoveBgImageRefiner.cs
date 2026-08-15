using Dordam.Application.Common.Interfaces.Imaging;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Imaging.Providers;

/// <summary>
/// Background removal via remove.bg's API — the free-trial provider, chosen because there is no
/// budget for a paid image service and a local ML pipeline was judged too large a risk to land
/// unverified. The trial key covers a limited number of calls, so failure here is treated as an
/// ordinary, expected outcome rather than something that should block the rest of the post.
///
/// A failed or unconfigured refinement degrades to the same honest result as
/// <see cref="PassThroughImageRefiner"/> — <c>WasRefined = false</c> — rather than throwing.
/// Refinement is a nice-to-have on top of the caption; running out of free credits should not
/// stop an owner from getting a caption for their photo.
/// </summary>
public class RemoveBgImageRefiner(
    HttpClient http,
    IFileStorage storage,
    IOptions<RemoveBgOptions> options,
    ILogger<RemoveBgImageRefiner> logger) : IImageRefiner
{
    public const string ProviderName = "remove.bg";

    private readonly RemoveBgOptions _options = options.Value;

    public async Task<ImageRefinementResult> RefineAsync(
        Guid businessId,
        string rawImageUrl,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            logger.LogInformation(
                "Image refinement skipped — no remove.bg key configured. The raw photo will be published as-is.");

            return Skipped;
        }

        await using var rawImage = await storage.OpenAsync(rawImageUrl, ct);

        if (rawImage is null)
        {
            logger.LogWarning("Could not open the raw image at {Url} to refine it.", rawImageUrl);

            return Skipped;
        }

        try
        {
            using var form = new MultipartFormDataContent();
            using var imageContent = new StreamContent(rawImage);

            form.Add(imageContent, "image_file", "photo");
            form.Add(new StringContent(_options.Size), "size");

            using var request = new HttpRequestMessage(
                HttpMethod.Post, $"{_options.BaseUrl.TrimEnd('/')}/removebg")
            {
                Content = form,
            };

            request.Headers.Add("X-Api-Key", _options.ApiKey);

            using var response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                // Never log the body — remove.bg's error responses can echo request details.
                // Running out of the free trial's call allowance shows up here as an ordinary
                // 402/403, and that is expected, not a bug.
                logger.LogWarning(
                    "remove.bg declined to refine an image: status {Status}.", (int)response.StatusCode);

                return Skipped;
            }

            var refinedBytes = await response.Content.ReadAsStreamAsync(ct);

            var refinedUrl = await storage.SaveAsync(
                businessId, refinedBytes, "refined.png", "image/png", ct);

            return new ImageRefinementResult(refinedUrl, true, ProviderName);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Could not reach remove.bg to refine an image.");

            return Skipped;
        }
    }

    private static ImageRefinementResult Skipped { get; } =
        new(null, false, PassThroughImageRefiner.ProviderName);
}
