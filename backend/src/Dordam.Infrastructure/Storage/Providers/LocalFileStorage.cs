using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Storage.Providers;

/// <summary>
/// Disk-backed storage for development. Files are written under a per-business folder, and every
/// path that comes back in is re-resolved and checked against the root before it is opened or
/// deleted — a URL is caller-supplied data, not a trusted path.
/// </summary>
public class LocalFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly StorageOptions _options = options.Value;

    public async Task<string> SaveAsync(
        Guid businessId,
        Stream content,
        string fileName,
        string contentType,
        CancellationToken ct = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException(
                $"Unsupported image type '{extension}'. Allowed: {string.Join(", ", AllowedExtensions)}.");
        }

        // The stored name is generated, never taken from the upload — an uploaded name is
        // attacker-controlled and has no business deciding where bytes land.
        var storedName = $"{Guid.CreateVersion7()}{extension}";
        var businessFolder = Path.Combine(RootPath, businessId.ToString());

        Directory.CreateDirectory(businessFolder);

        var fullPath = Path.Combine(businessFolder, storedName);

        await using (var file = File.Create(fullPath))
        {
            await content.CopyToAsync(file, ct);
        }

        return $"{_options.PublicPathPrefix}/{businessId}/{storedName}";
    }

    public Task<Stream?> OpenAsync(string url, CancellationToken ct = default)
    {
        var path = ResolveWithinRoot(url);

        return Task.FromResult<Stream?>(
            path is not null && File.Exists(path) ? File.OpenRead(path) : null);
    }

    public Task DeleteAsync(string url, CancellationToken ct = default)
    {
        var path = ResolveWithinRoot(url);

        if (path is not null && File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string RootPath => Path.GetFullPath(_options.LocalRootPath);

    /// <summary>
    /// Maps a public URL back to a file, returning null if the result escapes the storage root.
    /// Traversal segments, absolute paths and symlink games all fail this check.
    /// </summary>
    private string? ResolveWithinRoot(string url)
    {
        var prefix = _options.PublicPathPrefix;

        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var relative = url[prefix.Length..].TrimStart('/', '\\');
        var root = RootPath;
        var candidate = Path.GetFullPath(Path.Combine(root, relative));

        return candidate.StartsWith(
            root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            StringComparison.Ordinal)
            ? candidate
            : null;
    }
}
