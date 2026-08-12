using Microsoft.OpenApi;

namespace Dordam.Api.Extensions;

public static class SwaggerExtensions
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddDordamSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Dordam API",
                Version = "v1",
                Description =
                    "AI Business Operations Co-Pilot for small online sellers in Bangladesh. "
                    + "This document is the contract the Next.js frontend generates its types from.",
            });

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Description = "Paste the access token only — Swagger adds the \"Bearer \" prefix.",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
            });

            // Applies the bearer scheme to every operation, so [Authorize] endpoints are callable
            // straight from the Swagger UI once a token is pasted in.
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [],
            });
        });

        return services;
    }
}
