using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Restock.Dtos;

namespace Dordam.Application.Modules.Restock.Services;

/// <summary>
/// The restock waitlist: who asked about an out-of-stock product, and notifying only them once it
/// comes back — never the whole audience.
/// </summary>
public interface IRestockService
{
    /// <summary>
    /// Stages a Pending notification for every waitlisted contact who hasn't been notified yet.
    /// Called by ProductService when stock transitions OutOfStock → InStock, immediately followed
    /// by <see cref="SendPendingNotificationsAsync"/> in that same transition — see
    /// ProductService.UpdateStockAsync for why sending is auto-triggered here specifically.
    /// </summary>
    Task PrepareNotificationsAsync(Guid businessId, Guid productId, CancellationToken ct = default);

    Task<Result<IReadOnlyList<WaitlistEntryResponse>>> GetWaitlistAsync(
        Guid productId, CancellationToken ct = default);

    Task<Result<IReadOnlyList<PendingRestockResponse>>> GetPendingAsync(CancellationToken ct = default);

    /// <summary>
    /// Sends every Pending notification for a product. Called automatically right after a restock
    /// (see PrepareNotificationsAsync's doc), and also exposed as an explicit owner action
    /// (RestockController's /notify) for anyone who joins the waitlist afterward or was missed.
    /// </summary>
    Task<Result<NotifyResultResponse>> SendPendingNotificationsAsync(
        Guid productId, CancellationToken ct = default);
}
