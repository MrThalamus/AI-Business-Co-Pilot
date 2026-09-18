using Dordam.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// Shared translation from an Application <see cref="Result{T}"/> to an HTTP status. Kept in one
/// place so a new error kind cannot be handled one way in one controller and another way in the
/// next.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult Problem<T>(Result<T> result) => Problem(
        detail: result.Message,
        statusCode: result.Error switch
        {
            ResultError.Validation => StatusCodes.Status400BadRequest,
            ResultError.Unauthorized => StatusCodes.Status401Unauthorized,
            ResultError.NotFound => StatusCodes.Status404NotFound,
            ResultError.Conflict => StatusCodes.Status409Conflict,
            ResultError.Unavailable => StatusCodes.Status503ServiceUnavailable,
            ResultError.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ResultError.PlanRequired => StatusCodes.Status402PaymentRequired,
            _ => StatusCodes.Status500InternalServerError,
        });
}
