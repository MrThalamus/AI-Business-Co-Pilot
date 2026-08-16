using Dordam.Application.Modules.Restock.Dtos;
using Dordam.Application.Modules.Restock.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// The restock waitlist. Marking a product back in stock (ProductsController) stages
/// notifications automatically; sending them is always this controller's explicit action.
/// </summary>
[Route("api/restock")]
[Authorize]
public class RestockController(IRestockService restock) : ApiControllerBase
{
    [HttpGet("products/{productId:guid}/waitlist")]
    [ProducesResponseType<IReadOnlyList<WaitlistEntryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWaitlist(Guid productId, CancellationToken ct)
    {
        var result = await restock.GetWaitlistAsync(productId, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Which products have notifications staged and ready to send.</summary>
    [HttpGet("pending")]
    [ProducesResponseType<IReadOnlyList<PendingRestockResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending(CancellationToken ct)
    {
        var result = await restock.GetPendingAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>The owner's explicit action: sends every Pending notification for this product.</summary>
    [HttpPost("products/{productId:guid}/notify")]
    [ProducesResponseType<NotifyResultResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Notify(Guid productId, CancellationToken ct)
    {
        var result = await restock.SendPendingNotificationsAsync(productId, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
