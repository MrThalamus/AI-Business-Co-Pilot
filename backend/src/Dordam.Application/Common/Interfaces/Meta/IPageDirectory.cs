namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Lists the Pages a Facebook account administers, along with the per-Page token that publishing
/// will need.
/// </summary>
public interface IPageDirectory
{
    Task<PageListResult> ListManagedPagesAsync(
        string userAccessToken,
        CancellationToken ct = default);
}

/// <param name="AccessToken">
/// The Page token. Derived from a long-lived user token, so it does not expire. This is the only
/// place it exists outside the database, and it must never reach a DTO.
/// </param>
/// <param name="CanCreateContent">
/// False for roles like Analyst. Those Pages appear in the list but cannot post, so offering one
/// would produce a permissions failure at publish time that looks like a bug in the co-pilot.
/// </param>
public record ManagedPage(
    string Id,
    string Name,
    string AccessToken,
    bool CanCreateContent);

public record PageListResult(
    bool Success,
    IReadOnlyList<ManagedPage> Pages,
    string? FailureReason,
    bool TokenRejected,
    bool Unreachable);
