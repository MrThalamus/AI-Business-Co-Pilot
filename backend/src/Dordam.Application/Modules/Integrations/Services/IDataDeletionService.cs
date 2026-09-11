using Dordam.Application.Modules.Integrations.Dtos;

namespace Dordam.Application.Modules.Integrations.Services;

/// <summary>
/// Handles a Meta data deletion request once the caller (an anonymous controller action, which is
/// the only place that can reach the Infrastructure-layer signed-request verifier) has already
/// authenticated it and extracted the Facebook user id. This service never sees the raw
/// <c>signed_request</c> string — only what it names.
/// </summary>
public interface IDataDeletionService
{
    Task<DataDeletionAcceptedResult> RequestDeletionAsync(
        string facebookUserId, CancellationToken ct = default);

    /// <summary>Null for a confirmation code this app never issued.</summary>
    Task<DataDeletionStatusResponse?> GetStatusAsync(
        string confirmationCode, CancellationToken ct = default);
}
