using Dordam.Application.Modules.Admin.Services;
using Dordam.Application.Modules.Analytics.Services;
using Dordam.Application.Modules.Auth.Services;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Application.Modules.Demo.Services;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Application.Modules.Integrations.Services;
using Dordam.Application.Modules.Marketing.Services;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Application.Modules.Products.Services;
using Dordam.Application.Modules.Restock.Services;
using Dordam.Application.Modules.StyleCalibration.Services;
using Dordam.Application.Modules.Usage.Services;
using Dordam.Application.Modules.Webhooks.Handlers;
using Microsoft.Extensions.DependencyInjection;

namespace Dordam.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IRestockService, RestockService>();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IFacebookConnectService, FacebookConnectService>();
        services.AddScoped<IDataDeletionService, DataDeletionService>();
        services.AddScoped<INegotiationService, NegotiationService>();
        services.AddScoped<IInboxService, InboxService>();
        services.AddScoped<IStyleCalibrationService, StyleCalibrationService>();
        services.AddScoped<IMessengerWebhookIngestService, MessengerWebhookIngestService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<ICommentWebhookIngestService, CommentWebhookIngestService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IAdminOverviewService, AdminOverviewService>();
        services.AddScoped<IDemoSeedService, DemoSeedService>();
        services.AddScoped<IUsageService, UsageService>();

        // Injected rather than DateTimeOffset.UtcNow so expiry and single-use consumption can be
        // tested without waiting for real minutes to pass.
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
