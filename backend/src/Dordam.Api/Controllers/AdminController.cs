using Dordam.Application.Common.Models;
using Dordam.Application.Common.Security;
using Dordam.Application.Modules.Admin.Dtos;
using Dordam.Application.Modules.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Platform admin's view across every business. Read-only except the plan-tier grant below —
/// a tenant's own data otherwise stays reachable only through that tenant's own authenticated
/// session, and nothing here ever creates, edits, or deletes a seller's own comments, DMs,
/// products or negotiations.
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

    /// <summary>
    /// Stage 0 of billing, before a payment gateway is wired up: the admin verifies a payment
    /// out of band and grants or revokes Pro by hand. See IAdminOverviewService's doc.
    /// </summary>
    [HttpPatch("businesses/{id:guid}/plan")]
    [ProducesResponseType<AdminBusinessDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetPlanTier(Guid id, SetPlanTierRequest request, CancellationToken ct)
    {
        var result = await overview.SetPlanTierAsync(id, request.PlanTier, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("stats")]
    [ProducesResponseType<AdminPlatformStatsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats(CancellationToken ct)
    {
        var result = await overview.GetStatsAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>The App Review evidence trail — see <see cref="MetaPermissionUsageResponse"/>.</summary>
    [HttpGet("meta-permission-usage")]
    [ProducesResponseType<PagedResult<MetaPermissionUsageResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMetaPermissionUsage(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? permission = null)
    {
        var result = await overview.ListMetaPermissionUsageAsync(page, pageSize, permission, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Pilot performance for reporting — see <see cref="PilotMetricsSummaryResponse"/>.</summary>
    [HttpGet("pilot-metrics/summary")]
    [ProducesResponseType<PilotMetricsSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPilotMetricsSummary(
        CancellationToken ct,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] Guid? businessId = null)
    {
        // Defaults to the trailing 30 days — a caller pulling a number "for reporting purposes"
        // almost always means recent performance, not all-time since the pilot's first row.
        var toUtc = to ?? DateTimeOffset.UtcNow;
        var fromUtc = from ?? toUtc.AddDays(-30);

        var result = await overview.GetPilotMetricsSummaryAsync(fromUtc, toUtc, businessId, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
