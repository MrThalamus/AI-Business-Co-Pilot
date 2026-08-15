using Dordam.Application.Common.Interfaces.Imaging;
using Microsoft.Extensions.Logging;

namespace Dordam.Infrastructure.Imaging.Providers;

/// <summary>
/// The placeholder refiner: it does nothing and says so.
///
/// No image provider has been chosen yet, and the concept note is explicit that this capability
/// is bought rather than built. Reporting <c>WasRefined = false</c> rather than echoing the raw
/// URL back as if it were processed keeps the approval screen honest — the owner sees their own
/// photo, labelled as their own photo.
/// </summary>
public class PassThroughImageRefiner(ILogger<PassThroughImageRefiner> logger) : IImageRefiner
{
    public const string ProviderName = "none";

    public Task<ImageRefinementResult> RefineAsync(
        Guid businessId,
        string rawImageUrl,
        CancellationToken ct = default)
    {
        logger.LogInformation(
            "Image refinement skipped — no provider configured. The raw photo will be published as-is.");

        return Task.FromResult(new ImageRefinementResult(null, false, ProviderName));
    }
}
