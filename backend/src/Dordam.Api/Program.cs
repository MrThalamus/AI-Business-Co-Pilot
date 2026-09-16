using Dordam.Api.BackgroundJobs;
using Dordam.Api.Configuration;
using Dordam.Api.Extensions;
using Dordam.Api.Middleware;
using Dordam.Api.Security;
using Dordam.Application;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Admin.Services;
using Dordam.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Container hosts hand the port down in PORT; locally it is unset and launchSettings.json keeps
// its say. See DeploymentConfiguration.ResolveBindingUrl for why this is not an unconditional
// override.
if (DeploymentConfiguration.ResolveBindingUrl(builder.Configuration) is { } bindingUrl)
{
    builder.WebHost.UseUrls(bindingUrl);
}

const string FrontendCors = "frontend";
const string OAuthCallbackLimiter = "oauth-callback";
const string MetaWebhookLimiter = "meta-webhook";
const string EmailVerificationLimiter = "email-verification";

builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// The tenant always comes from the validated token, never from the request body or route.
builder.Services.AddScoped<ITenantProvider, HttpContextTenantProvider>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDordamAuthentication(builder.Configuration);
builder.Services.AddDordamSwagger();

// Fallback comment delivery for a Page whose app cannot yet receive Meta's webhook push — see
// CommentPollingJob's own doc comment. Off unless CommentPolling__Enabled=true.
builder.Services.AddHostedService<CommentPollingJob>();

var allowedOrigins = DeploymentConfiguration.ResolveAllowedOrigins(builder.Configuration);

// An API deployed with no allowed origin still serves webhooks but rejects every dashboard call,
// which reads as a mysterious server fault rather than a missing setting. Fail at boot instead.
if (allowedOrigins.Length == 0 && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "No CORS origins are configured. Set FRONTEND_URL to the deployed frontend origin "
        + "(for example https://dordam.vercel.app), or populate Cors:AllowedOrigins.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCors, policy => policy
        .WithOrigins(allowedOrigins)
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

    // Shared by verify-email and resend-verification. This is a coarse, whole-endpoint backstop —
    // the per-account cooldown that actually stops one inbox being spammed lives in
    // AuthService.ResendVerificationEmailAsync itself, where it can key off the account rather than
    // the caller's IP.
    options.AddFixedWindowLimiter(EmailVerificationLimiter, limiter =>
    {
        limiter.PermitLimit = 20;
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

if (DeploymentConfiguration.IsSwaggerEnabled(app.Configuration, app.Environment))
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Dordam API v1"));
}

if (app.Environment.IsDevelopment())
{
    // Only meaningful when this process owns both an HTTP and an HTTPS port, which is the
    // launchSettings "https" profile. Behind a TLS-terminating platform proxy there is no HTTPS
    // port inside the container, so the same call would log a warning on every request and
    // redirect nothing.
    app.UseHttpsRedirection();
}
else
{
    // Railway terminates TLS at its edge and forwards plain HTTP into the container. Without
    // this, Request.IsHttps is false for every request, and IntegrationsController downgrades the
    // Facebook connect binding cookie to its unhardened dev variant on a connection that is
    // actually HTTPS end to end.
    //
    // KnownProxies/KnownIPNetworks are cleared because the edge's address is not stable or
    // published, which is the documented trade-off for this class of host: X-Forwarded-* becomes
    // caller-influenced. Nothing here makes a trust decision from it — the rate limiters are
    // global rather than per-IP, and the tenant always comes from the validated token.
    app.UseForwardedHeaders(new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        KnownIPNetworks = { },
        KnownProxies = { },
    });
}

app.UseCors(FrontendCors);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

