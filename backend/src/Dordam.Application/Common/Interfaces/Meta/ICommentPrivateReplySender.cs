namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Sends a private reply to a commenter via <c>POST /{comment-id}/private_replies</c> — the one
/// Graph endpoint that can message someone who has never messaged the Page directly, because it is
/// triggered by their own public comment rather than an existing conversation. This is how a
/// price-negotiation comment moves into a real Messenger thread: the ordinary Send API
/// (<see cref="IMessengerClient"/>) would be rejected outright with no messaging window open yet,
/// but Meta treats a private reply as opening one, the same as if the customer had messaged first —
/// everything after this first message goes through the normal DM path unchanged.
/// </summary>
public interface ICommentPrivateReplySender
{
    Task<PrivateReplyResult> SendAsync(PrivateReplyRequest request, CancellationToken ct = default);
}

/// <param name="PageAccessToken">Decrypted immediately before the call and never logged.</param>
/// <param name="ExternalCommentId">The Facebook comment id whose author will receive the message.</param>
/// <param name="Text">
/// A short, content-free acknowledgment only — never the negotiation reply itself. The actual
/// negotiated reply is drafted through the normal Inbox pipeline and stays suggest-only, same as
/// every other DM.
/// </param>
public record PrivateReplyRequest(
    string PageAccessToken,
    string ExternalCommentId,
    string Text);

/// <param name="TokenRejected">Same signal every other Graph call in this codebase surfaces.</param>
public record PrivateReplyResult(
    bool Success,
    string? FailureReason,
    bool TokenRejected);
