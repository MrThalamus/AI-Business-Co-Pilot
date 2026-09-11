using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Admin.Dtos;

namespace Dordam.Application.Modules.Admin.Services;

/// <summary>Read-only, cross-tenant views for the platform admin. Nothing here writes anything.</summary>
public interface IAdminOverviewService
{
    Task<Result<PagedResult<AdminBusinessSummaryResponse>>> ListBusinessesAsync(
        int page, int pageSize, CancellationToken ct = default);

    Task<Result<AdminBusinessDetailResponse>> GetBusinessAsync(Guid id, CancellationToken ct = default);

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
