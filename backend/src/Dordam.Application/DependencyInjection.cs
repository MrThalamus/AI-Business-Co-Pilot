using Dordam.Application.Modules.Auth.Services;
using Dordam.Application.Modules.Marketing.Services;
using Dordam.Application.Modules.Products.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Dordam.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IPostService, PostService>();

        return services;
    }
}
