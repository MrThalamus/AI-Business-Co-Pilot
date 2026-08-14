using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Middleware;

/// <summary>
/// Turns any unhandled exception into a ProblemDetails response.
///
/// The exception is logged in full server-side and never serialized to the caller — a stack
/// trace tells an attacker the framework versions, file paths and internal structure of the app,
/// and tells a legitimate user nothing they can act on.
/// </summary>
public class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unhandled exception for {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            if (context.Response.HasStarted)
            {
                // The response is already on the wire; anything written now would corrupt it.
                throw;
            }

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = "The request could not be completed. Please try again.",
                Instance = context.Request.Path,
            };

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";

            await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }
    }
}
