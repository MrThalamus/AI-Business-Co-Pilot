using Dordam.Api.Extensions;
using Dordam.Api.Middleware;
using Dordam.Api.Security;
using Dordam.Application;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

const string FrontendCors = "frontend";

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
        .AllowAnyMethod());
});

var app = builder.Build();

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
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

