using Dordam.Api.Extensions;
using Dordam.Api.Middleware;
using Dordam.Api.Security;
using Dordam.Application;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Admin.Services;
using Dordam.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

const string FrontendCors = "frontend";
const string OAuthCallbackLimiter = "oauth-callback";
const string MetaWebhookLimiter = "meta-webhook";

builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// The tenant always comes from the validated token, never from the request body or route.
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDordamAuthentication(builder.Configuration);
builder.Services.AddDordamSwagger();

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCors, policy => policy
        .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .AllowAnyHeader()
        .AllowAnyMethod()

        // Needed for the Facebook connect flow: the browser will not store the binding cookie the
        // API sets unless the response allows credentials and the frontend calls with
        // credentials: 'include'. Safe here only because the origins are an explicit list —
        // AllowCredentials cannot be combined with AllowAnyOrigin.
        .AllowCredentials());
});

// The OAuth callback is the only anonymous endpoint that has side effects and makes outbound
// calls, so it gets its own budget.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter(OAuthCallbackLimiter, limiter =>
    {
        limiter.PermitLimit = 20;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });

    // The Meta webhook is the other anonymous, side-effecting, outbound-calling endpoint — a
    // real Page can legitimately burst several DMs at once, so this budget is more generous.
    options.AddFixedWindowLimiter(MetaWebhookLimiter, limiter =>
    {
        limiter.PermitLimit = 120;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();

// Idempotent and silent when Admin:Email/Admin:Password are not configured — see AdminSeedService.
using (var seedScope = app.Services.CreateScope())
{
    await seedScope.ServiceProvider.GetRequiredService<IAdminSeedService>().SeedAsync();
}

// First in the pipeline: an unhandled exception anywhere below becomes a ProblemDetails response
// with the stack trace logged rather than sent to the caller.
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Dordam API v1"));
}

app.UseHttpsRedirection();
app.UseCors(FrontendCors);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

