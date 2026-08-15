using Dordam.Application.Ai.Contracts;

namespace Dordam.Application.Common.Interfaces.Ai;

/// <summary>Drafts a reply to one inbound DM, in the seller's own register.</summary>
public interface IReplyDrafter
{
    Task<ReplyDraftResult> DraftAsync(ReplyDraftRequest request, CancellationToken ct = default);
}

/// <summary>
/// Everything the model is given. Deliberately narrow, for the same reason
/// <see cref="Dordam.Application.Common.Interfaces.Ai.CaptionRequest"/> is: the concept note is
/// explicit that only the minimum necessary text goes to the AI, never a full chat history — so
/// this carries the single latest customer message, not the thread.
/// </summary>
/// <param name="BusinessName">Whose shop this is, for voice.</param>
/// <param name="ProductName">What the thread is about, if it could be pinned to one product.</param>
/// <param name="ProductDescription">Optional detail the owner wrote.</param>
/// <param name="Price">List price in BDT, when a product is known.</param>
/// <param name="InStock">Whether to write it as available.</param>
/// <param name="NegotiationEnabled">Whether this business bargains at all — an unset product or a
/// negotiation-off business means a price ask is out of scope and should escalate, not be answered.</param>
/// <param name="CustomerMessageText">The one message being replied to. Never the thread history.</param>
/// <param name="OwnerStyleSamples">Short samples of how the owner actually writes.</param>
/// <param name="PreferredLanguage">bangla, banglish, or english.</param>
public record ReplyDraftRequest(
    string BusinessName,
    string? ProductName,
    string? ProductDescription,
    decimal? Price,
    bool? InStock,
    bool NegotiationEnabled,
    string CustomerMessageText,
    IReadOnlyList<string> OwnerStyleSamples,
    string PreferredLanguage);
