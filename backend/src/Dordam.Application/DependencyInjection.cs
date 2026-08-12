using Dordam.Application.Modules.Auth.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Dordam.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
