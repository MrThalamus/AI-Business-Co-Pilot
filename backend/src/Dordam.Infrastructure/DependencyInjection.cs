using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Imaging;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Infrastructure.Ai.Providers;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Identity.Jwt;
using Dordam.Infrastructure.Identity.Passwords;
using Dordam.Infrastructure.Imaging.Providers;
using Dordam.Infrastructure.Integrations.Meta.Graph.Posts;
using Dordam.Infrastructure.Persistence;
using Dordam.Infrastructure.Persistence.Interceptors;
using Dordam.Infrastructure.Security.TokenProtection;
using Dordam.Infrastructure.Storage.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dordam.Infrastructure;

/// <summary>
/// Registers everything the outer layers need from Infrastructure. Callers must also register an
/// <c>ITenantProvider</c> — the API supplies one backed by the current request's claims.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<MetaOptions>(configuration.GetSection(MetaOptions.SectionName));

        services.AddSingleton<AuditingInterceptor>();

        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'Default' is not configured.");

        services.AddDbContext<DordamDbContext>((provider, options) =>
        {
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(DordamDbContext).Assembly.FullName));

            options.AddInterceptors(provider.GetRequiredService<AuditingInterceptor>());
        });

        services.AddScoped<IDordamDbContext>(provider =>
            provider.GetRequiredService<DordamDbContext>());

        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Page access tokens are encrypted at rest with the app's Data Protection key ring.
        services.AddDataProtection();
        services.AddSingleton<ITokenProtector, DataProtectionTokenProtector>();

        services.AddSingleton<IFileStorage, LocalFileStorage>();

        // No image provider is configured yet — this one reports that it skipped the work rather
        // than pretending the photo was processed. Swap it when a provider is chosen.
        services.AddSingleton<IImageRefiner, PassThroughImageRefiner>();

        services.AddSingleton<ICaptionGenerator, ClaudeCaptionGenerator>();

        services.AddHttpClient<IPagePublisher, GraphPagePublisher>(client =>
        {
            // Photo uploads are slower than a JSON call; the default 100s is not generous here.
            client.Timeout = TimeSpan.FromMinutes(2);
        });

        return services;
    }
}
