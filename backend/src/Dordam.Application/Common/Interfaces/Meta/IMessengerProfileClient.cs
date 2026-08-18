namespace Dordam.Application.Common.Interfaces.Meta;

/// <summary>
/// Looks up a customer's display name from their PSID. Best-effort only — a conversation is
/// perfectly usable without it, so callers should treat a null result as "show a generic label,"
/// never as a reason to fail the ingest.
/// </summary>
public interface IMessengerProfileClient
{
    Task<string?> GetUserNameAsync(
        string psid, string pageAccessToken, CancellationToken ct = default);
}
