namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Posts a reply to a Facebook comment. Public and permanent, unlike a DM send — the same care
/// (result-as-value, never throw, token-rejection surfaced explicitly) applies for the same
/// reasons <see cref="IMessengerClient"/> and <see cref="IPagePublisher"/> already follow it.
/// </summary>
public interface ICommentReplier
{
    Task<ReplyToCommentResult> ReplyAsync(
        ReplyToCommentRequest request,
        CancellationToken ct = default);
}

/// <param name="PageAccessToken">Decrypted immediately before the call and never logged.</param>
/// <param name="ExternalCommentId">The Facebook comment id being replied to.</param>
/// <param name="Text">Exactly what will post — the owner's edit, or the auto-reply as classified.</param>
public record ReplyToCommentRequest(
    string PageAccessToken,
    string ExternalCommentId,
    string Text);

/// <param name="ExternalReplyId">Graph API comment id of the reply, when it worked.</param>
/// <param name="TokenRejected">Same signal every other Graph call in this codebase surfaces.</param>
public record ReplyToCommentResult(
    bool Success,
    string? ExternalReplyId,
    string? FailureReason,
    bool TokenRejected);
