using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Admin.Dtos;

namespace Dordam.Application.Modules.Admin.Services;

/// <summary>
/// Cross-tenant views for the platform admin. Everything here is read-only except
/// <see cref="SetPlanTierAsync"/>, the one deliberate exception — see its own doc.
/// </summary>
public interface IAdminOverviewService
{
    Task<Result<PagedResult<AdminBusinessSummaryResponse>>> ListBusinessesAsync(
        int page, int pageSize, CancellationToken ct = default);

    Task<Result<AdminBusinessDetailResponse>> GetBusinessAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Stage 0 of billing: no payment gateway is wired up yet, so this is the only way a
    /// business's plan changes — the admin verifies a payment out of band (bKash/Nagad/bank
    /// transfer, tracked outside this system for now) and grants or revokes Pro by hand.
    /// </summary>
    Task<Result<AdminBusinessDetailResponse>> SetPlanTierAsync(
        Guid id, string planTier, CancellationToken ct = default);

    Task<Result<AdminPlatformStatsResponse>> GetStatsAsync(CancellationToken ct = default);

    /// <summary>
    /// The App Review evidence trail — which permissions this app actually exercises in
    /// production, and when. <paramref name="permission"/> filters to one scope; null returns
    /// every permission, newest first.
    /// </summary>
    Task<Result<PagedResult<MetaPermissionUsageResponse>>> ListMetaPermissionUsageAsync(
        int page, int pageSize, string? permission, CancellationToken ct = default);

    /// <summary>
    /// Averages and negotiation-outcome counts across <paramref name="fromUtc"/>–<paramref name="toUtc"/>,
    /// across every tenant unless <paramref name="businessId"/> narrows it to one.
    /// </summary>
    Task<Result<PilotMetricsSummaryResponse>> GetPilotMetricsSummaryAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? businessId, CancellationToken ct = default);
}
