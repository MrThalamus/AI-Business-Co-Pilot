namespace Dordam.Application.Common.Interfaces.Storage;

/// <summary>
/// Where product photos live. Files are stored per business, so one seller's uploads are never
/// reachable under another seller's path.
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves a file and returns the URL the frontend can load it from.</summary>
    Task<string> SaveAsync(
        Guid businessId,
        Stream content,
        string fileName,
        string contentType,
        CancellationToken ct = default);

    Task<Stream?> OpenAsync(string url, CancellationToken ct = default);

    Task DeleteAsync(string url, CancellationToken ct = default);
}
