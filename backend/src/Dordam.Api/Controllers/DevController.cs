using Dordam.Application.Modules.Demo.Dtos;
using Dordam.Application.Modules.Demo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Local/dev conveniences that must never touch real seller data. Every action 404s in
/// Production — the same shape as a route that doesn't exist, rather than a 403 that would
/// confirm it's there — so a stray call against the deployed API can't seed fake rows into a
/// shared database.
/// </summary>
[Route("api/dev")]
[Authorize]
public class DevController(IDemoSeedService demoSeed, IWebHostEnvironment environment)
    : ApiControllerBase
{
    /// <summary>
    /// Seeds one demo post and a handful of comments (auto-replied, flagged, owner-replied,
    /// ignored, freshly received) for the signed-in business, so the /comments dashboard has
    /// something to show. Safe to call more than once — a second call is a no-op.
    /// </summary>
    [HttpPost("seed-demo-comments")]
    [ProducesResponseType<DemoSeedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SeedDemoComments(CancellationToken ct)
    {
        if (environment.IsProduction())
        {
            return NotFound();
        }

        var result = await demoSeed.SeedCommentsAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
