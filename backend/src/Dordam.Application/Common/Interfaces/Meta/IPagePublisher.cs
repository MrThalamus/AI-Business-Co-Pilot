namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Publishes an approved post to the connected Page. The only thing in the system that writes to
/// a seller's real audience.
/// </summary>
public interface IPagePublisher
{
    Task<PublishResult> PublishPhotoPostAsync(
        PublishRequest request,
        CancellationToken ct = default);
}

/// <param name="PageId">The connected Facebook Page.</param>
/// <param name="PageAccessToken">Decrypted immediately before the call and never logged.</param>
/// <param name="Caption">Exactly what the owner approved.</param>
/// <param name="ImageStream">The image bytes to upload.</param>
/// <param name="FileName">Original file name, for the multipart part.</param>
public record PublishRequest(
    string PageId,
    string PageAccessToken,
    string Caption,
    Stream ImageStream,
    string FileName);

/// <param name="ExternalPostId">Graph API post id when it worked.</param>
/// <param name="TokenRejected">
/// True when Graph rejected the token itself. The owner is prompted to reconnect rather than
/// left with a co-pilot that has silently stopped publishing.
/// </param>
public record PublishResult(
    bool Success,
    string? ExternalPostId,
    string? FailureReason,
    bool TokenRejected);
