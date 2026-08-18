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
}
