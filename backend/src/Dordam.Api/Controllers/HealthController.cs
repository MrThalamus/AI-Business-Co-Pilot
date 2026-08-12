using System.Security.Claims;
using Dordam.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Liveness plus a token check. The secured endpoint exists so the auth pipeline can be verified
/// end to end before any feature endpoints are built.
/// </summary>
[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Get() => Ok(new
    {
        status = "ok",
        utc = DateTimeOffset.UtcNow,
    });

    [HttpGet("secure")]
    [Authorize]
    public IActionResult GetSecure() => Ok(new
    {
        status = "authenticated",
        businessId = User.FindFirstValue(HttpContextTenantProvider.BusinessIdClaim),
    });
}
