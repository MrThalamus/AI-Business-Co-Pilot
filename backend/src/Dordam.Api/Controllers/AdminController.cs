using Dordam.Application.Common.Models;
using Dordam.Application.Common.Security;
using Dordam.Application.Modules.Admin.Dtos;
using Dordam.Application.Modules.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Platform admin's read-only view across every business. Nothing here creates, edits, or
/// deletes anything — a tenant's own data stays reachable only through that tenant's own
/// authenticated session.
/// </summary>
[Route("api/admin")]
[Authorize(Policy = DordamPolicies.AdminOnly)]
public class AdminController(IAdminOverviewService overview) : ApiControllerBase
{
    [HttpGet("businesses")]
    [ProducesResponseType<PagedResult<AdminBusinessSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBusinesses(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await overview.ListBusinessesAsync(page, pageSize, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("businesses/{id:guid}")]
    [ProducesResponseType<AdminBusinessDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBusiness(Guid id, CancellationToken ct)
    {
        var result = await overview.GetBusinessAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("stats")]
    [ProducesResponseType<AdminPlatformStatsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats(CancellationToken ct)
    {
        var result = await overview.GetStatsAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
