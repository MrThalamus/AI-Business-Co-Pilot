using Dordam.Application.Modules.Usage.Dtos;
using Dordam.Application.Modules.Usage.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// The signed-in business's metered AI usage this month — read-only, so the frontend can show
/// "X of N used" ahead of time rather than the caller only finding out from a 402.
/// </summary>
[Route("api/usage")]
[Authorize]
public class UsageController(IUsageService usage) : ApiControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<UsageSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var result = await usage.GetSummaryAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
