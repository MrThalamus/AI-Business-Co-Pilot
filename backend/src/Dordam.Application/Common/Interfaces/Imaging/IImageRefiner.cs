namespace Dordam.Application.Common.Interfaces.Imaging;

/// <summary>
/// Cleans up a raw product photo — background removal, consistent framing. Deliberately a port:
/// the concept note is explicit that image processing is bought, not built, and the provider is
/// still an open choice.
/// </summary>
public interface IImageRefiner
{
    Task<ImageRefinementResult> RefineAsync(string rawImageUrl, CancellationToken ct = default);
}

/// <param name="RefinedImageUrl">Where the cleaned-up image landed, or null when nothing was done.</param>
/// <param name="WasRefined">
/// False when refinement was skipped rather than attempted — the owner should see the raw photo
/// and know it has not been touched, not be shown an unchanged image as if it were processed.
/// </param>
/// <param name="ProviderName">Which service did the work, for the audit trail.</param>
public record ImageRefinementResult(string? RefinedImageUrl, bool WasRefined, string ProviderName);
