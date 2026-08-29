using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Integrations.Dtos;

namespace Dordam.Application.Modules.Integrations.Services;

/// <summary>
/// Connecting a seller's Facebook Page. Four steps: start, callback, choose a Page, done.
///
/// Only <see cref="HandleCallbackAsync"/> runs without a tenant — it is reached by a browser
/// redirect carrying no token, so the business it acts on comes from the validated state and
/// every query it makes says which business it means.
/// </summary>
public interface IFacebookConnectService
{
    Task<Result<ConnectStart>> StartConnectAsync(bool force, CancellationToken ct = default);

    Task<CallbackOutcome> HandleCallbackAsync(
        FacebookCallbackInput input,
        CancellationToken ct = default);

    Task<Result<FacebookPagesResponse>> ListPagesAsync(CancellationToken ct = default);

    Task<Result<FacebookConnectionStatusResponse>> ConnectPageAsync(
        string pageId,
        CancellationToken ct = default);

    Task<Result<FacebookConnectionStatusResponse>> GetStatusAsync(CancellationToken ct = default);

    /// <summary>
    /// Live-checks Meta rather than trusting what <see cref="ConnectPageAsync"/> recorded, since
    /// the subscription call it makes is best-effort and its failure never rolls back the
    /// connection — this is how that gap gets caught after the fact.
    /// </summary>
    Task<Result<FacebookWebhookStatusResponse>> GetWebhookStatusAsync(CancellationToken ct = default);

    Task<Result<bool>> CancelAsync(CancellationToken ct = default);

    Task<Result<bool>> DisconnectAsync(CancellationToken ct = default);
}
