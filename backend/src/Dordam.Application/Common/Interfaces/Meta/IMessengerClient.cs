namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Sends a DM through Messenger. The only thing in the inbox module that writes to a real
/// customer — every call here follows an explicit owner action, never an automatic one.
/// </summary>
public interface IMessengerClient
{
    Task<SendMessageResult> SendTextMessageAsync(
        SendMessageRequest request,
        CancellationToken ct = default);
}

/// <param name="PageId">The connected Facebook Page the message sends from.</param>
/// <param name="PageAccessToken">Decrypted immediately before the call and never logged.</param>
/// <param name="RecipientId">The customer's PSID, as seen on the inbound message.</param>
/// <param name="Text">Exactly what the owner approved — edited or not.</param>
public record SendMessageRequest(
    string PageId,
    string PageAccessToken,
    string RecipientId,
    string Text);

/// <param name="ExternalMessageId">Graph API message id when it worked.</param>
/// <param name="TokenRejected">
/// True when Graph rejected the token itself. The owner is prompted to reconnect, same as a
/// rejected publish.
/// </param>
public record SendMessageResult(
    bool Success,
    string? ExternalMessageId,
    string? FailureReason,
    bool TokenRejected);
