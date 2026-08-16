using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Negotiations.Dtos;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Price negotiation. Read-only for the automatic side of it — NegotiationService decides the
/// price and InboxService is what caches the drafted reply. The only writes here are the owner's
/// resolution of an EscalatedBelowFloor session: approve or reject a deal the AI was never allowed
/// to close on its own.
/// </summary>
[Route("api/negotiations")]
[Authorize]
public class NegotiationsController(INegotiationService negotiations) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<NegotiationResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] NegotiationStatus? status = null)
    {
        var result = await negotiations.ListAsync(page, pageSize, status, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<NegotiationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await negotiations.GetAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Approves an escalated deal at the customer's offer, or a custom FinalPrice.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<NegotiationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Approve(
        Guid id, ApproveNegotiationRequest request, CancellationToken ct)
    {
        var result = await negotiations.ApproveAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<NegotiationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(
        Guid id, RejectNegotiationRequest request, CancellationToken ct)
    {
        var result = await negotiations.RejectAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
