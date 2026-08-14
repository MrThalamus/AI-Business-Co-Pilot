using Dordam.Application.Ai.Contracts;

namespace Dordam.Application.Common.Interfaces.Ai;

/// <summary>Writes a product caption in the seller's own register.</summary>
public interface ICaptionGenerator
{
    Task<CaptionResult> GenerateAsync(CaptionRequest request, CancellationToken ct = default);
}

/// <summary>
/// Everything the model is given. Deliberately narrow: the product being posted and a few samples
/// of the owner's voice — never the customer conversations that happen to mention it.
/// </summary>
/// <param name="BusinessName">Whose shop this is, for voice.</param>
/// <param name="ProductName">What is being sold.</param>
/// <param name="ProductDescription">Optional detail the owner wrote.</param>
/// <param name="Price">List price in BDT.</param>
/// <param name="InStock">Whether to write it as available.</param>
/// <param name="OwnerStyleSamples">Short samples of how the owner actually writes.</param>
/// <param name="PreferredLanguage">bangla, banglish, or english.</param>
public record CaptionRequest(
    string BusinessName,
    string ProductName,
    string? ProductDescription,
    decimal Price,
    bool InStock,
    IReadOnlyList<string> OwnerStyleSamples,
    string PreferredLanguage);
