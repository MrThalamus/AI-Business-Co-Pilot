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
    /// Called by ProductService when stock transitions OutOfStock → InStock. Does not send
    /// anything — that is a separate, owner-triggered action.
    /// </summary>
    Task PrepareNotificationsAsync(Guid businessId, Guid productId, CancellationToken ct = default);

    Task<Result<IReadOnlyList<WaitlistEntryResponse>>> GetWaitlistAsync(
        Guid productId, CancellationToken ct = default);

    Task<Result<IReadOnlyList<PendingRestockResponse>>> GetPendingAsync(CancellationToken ct = default);

    /// <summary>The owner's explicit action: actually sends every Pending notification for a product.</summary>
    Task<Result<NotifyResultResponse>> SendPendingNotificationsAsync(
        Guid productId, CancellationToken ct = default);
}
