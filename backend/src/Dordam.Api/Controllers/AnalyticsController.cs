using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Analytics.Dtos;
using Dordam.Application.Modules.Analytics.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Business Growth Analytics. Rule-based, no AI call — see AnalyticsService's class doc for what
/// each number means, and its honest limitation: "sale" is a proxy from agreed negotiations, since
/// there is no Orders module in this build.
/// </summary>
[Route("api/analytics")]
[Authorize]
public class AnalyticsController(IAnalyticsService analytics) : ApiControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<GrowthSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var result = await analytics.GetSummaryAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("products")]
    [ProducesResponseType<PagedResult<ProductGrowthResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListProducts(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? staleOnly = null)
    {
        var result = await analytics.ListProductGrowthAsync(page, pageSize, staleOnly, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("products/{id:guid}")]
    [ProducesResponseType<ProductGrowthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProduct(Guid id, CancellationToken ct)
    {
        var result = await analytics.GetProductGrowthAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
