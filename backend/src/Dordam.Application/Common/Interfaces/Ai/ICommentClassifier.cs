using Dordam.Application.Ai.Contracts;

namespace Dordam.Application.Common.Interfaces.Ai;

/// <summary>Classifies a public comment on a post and drafts a reply, in the seller's own register.</summary>
public interface ICommentClassifier
{
    Task<CommentClassificationResult> ClassifyAsync(
        CommentClassificationRequest request, CancellationToken ct = default);
}

/// <summary>
/// Everything the model is given — narrow for the same reason <see cref="ReplyDraftRequest"/> is:
/// one comment, the product it's on, nothing else. A comment reply is public and permanent, which
/// is more reason, not less, to keep the context tight and auditable.
/// </summary>
/// <param name="BusinessName">Whose shop this is, for voice.</param>
/// <param name="ProductName">What the post is about, if it could be pinned to one product.</param>
/// <param name="ProductDescription">Optional detail the owner wrote.</param>
/// <param name="Price">List price in BDT, when a product is known.</param>
/// <param name="InStock">Whether to write it as available.</param>
/// <param name="NegotiationEnabled">Whether this business bargains at all.</param>
/// <param name="CommentText">The one comment being classified.</param>
/// <param name="OwnerInstructions">Optional per-post guidance the owner set — e.g. "always mention
/// free delivery inside Dhaka". Folded into the prompt, never overrides the escalation rules.</param>
/// <param name="OwnerStyleSamples">Short samples of how the owner actually writes.</param>
/// <param name="PreferredLanguage">bangla, banglish, or english.</param>
public record CommentClassificationRequest(
    string BusinessName,
    string? ProductName,
    string? ProductDescription,
    decimal? Price,
    bool? InStock,
    bool NegotiationEnabled,
    string CommentText,
    string? OwnerInstructions,
    IReadOnlyList<string> OwnerStyleSamples,
    string PreferredLanguage);
