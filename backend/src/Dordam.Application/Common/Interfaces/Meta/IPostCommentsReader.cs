namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Reads a post's comments via a direct, authenticated <c>GET</c> — a pull, not Meta's webhook
/// push. Exists as a fallback for a Page whose app cannot yet receive webhook deliveries (an
/// unpublished app, or one still pending Meta Business Verification): a Page's own comments on its
/// own posts are ordinary content the Page's token can read regardless of that status, which
/// webhook delivery cannot.
/// </summary>
public interface IPostCommentsReader
{
    /// <summary>Never throws; returns an empty list on any failure so a poll cycle degrades to a
    /// no-op for that post rather than taking down the whole run.</summary>
    Task<IReadOnlyList<PolledComment>> GetCommentsAsync(
        string postExternalId, string pageAccessToken, CancellationToken ct = default);
}

public record PolledComment(
    string CommentId,
    string? Message,
    string? SenderId,
    string? SenderName,
    long? CreatedTimeUnixSeconds);
