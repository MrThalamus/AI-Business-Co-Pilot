using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Analytics.Dtos;

namespace Dordam.Application.Modules.Analytics.Services;

/// <summary>
/// Business Growth Analytics — rule-based per the concept note ("keep recommendation logic
/// rule-based for v1... a foundation, not a finished forecasting model"), so nothing here calls an
/// AI provider. See AnalyticsService's class doc for what each number actually means.
/// </summary>
public interface IAnalyticsService
{
    Task<Result<PagedResult<ProductGrowthResponse>>> ListProductGrowthAsync(
        int page, int pageSize, bool? staleOnly, CancellationToken ct = default);

    Task<Result<ProductGrowthResponse>> GetProductGrowthAsync(Guid productId, CancellationToken ct = default);

    Task<Result<GrowthSummaryResponse>> GetSummaryAsync(CancellationToken ct = default);
}
