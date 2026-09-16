using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Imaging;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Application.Modules.Admin.Services;
using Dordam.Infrastructure.Ai.Providers;
using Dordam.Infrastructure.BackgroundJobs.Jobs;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Identity.Admin;
using Dordam.Infrastructure.Identity.Google;
using Dordam.Infrastructure.Identity.Jwt;
using Dordam.Infrastructure.Identity.Passwords;
using Dordam.Infrastructure.Imaging.Providers;
using Dordam.Infrastructure.Integrations.Meta.Graph.Comments;
using Dordam.Infrastructure.Integrations.Meta.Graph.Messenger;
using Dordam.Infrastructure.Integrations.Meta.Graph.Pages;
using Dordam.Infrastructure.Integrations.Meta.Graph.Posts;
using Dordam.Infrastructure.Integrations.Meta.OAuth;
using Dordam.Infrastructure.Notifications.Resend;
using Dordam.Infrastructure.Persistence;
using Dordam.Infrastructure.Persistence.Interceptors;
using Dordam.Infrastructure.Security.TokenProtection;
using Dordam.Infrastructure.Storage.Providers;
using Microsoft.AspNetCore.DataProtection;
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
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
        services.Configure<RemoveBgOptions>(configuration.GetSection(RemoveBgOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<MetaOptions>(configuration.GetSection(MetaOptions.SectionName));
        services.Configure<GoogleOptions>(configuration.GetSection(GoogleOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<ResendOptions>(configuration.GetSection(ResendOptions.SectionName));
        services.Configure<EmailVerificationOptions>(
            configuration.GetSection(EmailVerificationOptions.SectionName));

        // Fails here, at startup, rather than on the first Graph call. A bad or missing token key
        // makes every stored Page token unreadable, and that failure is graceful by design — which
        // is exactly why it has to be shouted about at boot instead of discovered later.
        ConfiguredKeyTokenProtector.DeriveKey(
            configuration[$"{SecurityOptions.SectionName}:{nameof(SecurityOptions.TokenEncryptionKey)}"]);
        services.Configure<KeepAliveOptions>(configuration.GetSection(KeepAliveOptions.SectionName));
        services.Configure<CommentPollingOptions>(configuration.GetSection(CommentPollingOptions.SectionName));

        services.AddSingleton<AuditingInterceptor>();

        // appsettings.json ships this key as an empty string so the shape is discoverable, which
        // means a null check alone never fires — an unset connection string would reach Npgsql and
        // surface later as a parse error with no hint about what to set.
        var connectionString = configuration.GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'Default' is not configured. In development set it with "
                + "dotnet user-secrets; in a container set "
                + "the environment variable ConnectionStrings__Default (note the double "
                + "underscore) to the Supabase connection string.");
        }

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
        services.AddScoped<IGoogleTokenVerifier, GoogleTokenVerifier>();
        services.AddScoped<IAdminSeedService, AdminSeedService>();
        services.AddSingleton<IEmailVerificationSettings, EmailVerificationSettings>();

        services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
        {
            client.BaseAddress = new Uri("https://api.resend.com/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        // Data Protection still backs the short-lived OAuth state below. Both calls matter:
        //
        // SetApplicationName pins the key discriminator, which otherwise derives from the content
        // root path. Dordam.Api and Dordam.Jobs have different content roots, so without this the
        // background worker cannot read what the API wrote.
        //
        // PersistKeysToFileSystem stops the key ring being ephemeral. With no writable profile
        // directory — any Linux container — the default repository is in-memory.
        services.AddDataProtection()
            .SetApplicationName("Dordam")
            .PersistKeysToFileSystem(ResolveKeyRingDirectory(configuration));

        // Page tokens are deliberately NOT on the Data Protection key ring. Those keys are
        // per-machine and per-filesystem, so a Page connected on the deployed instance produced a
        // token this machine could not decrypt — and reconnecting locally would have broken the
        // deployed one right back, forever, because both share one database. Keyed from
        // configuration instead, the ciphertext is portable across every environment that carries
        // the same Security:TokenEncryptionKey. See ConfiguredKeyTokenProtector's class doc.
        services.AddSingleton<ITokenProtector, ConfiguredKeyTokenProtector>();

        // A separate purpose from the page-token protector, so a stored token can never be
        // replayed as an OAuth state or the other way round.
        //
        // Left on Data Protection on purpose: a state lives for ten minutes between the connect
        // dialog and the callback, so a regenerated key ring costs at worst one retry of a flow
        // the owner is actively watching — unlike a Page token, which has to survive for months.
        services.AddSingleton<IOAuthStateProtector, DataProtectionOAuthStateProtector>();

        services.AddSingleton<IFileStorage, LocalFileStorage>();

        // Stops the free-tier Postgres instance being paused for inactivity. Opt-in via
        // KeepAlive:Enabled, so it only runs where something is actually keeping it awake.
        services.AddHostedService<DatabaseKeepAliveJob>();

        // remove.bg's free trial — no image provider budget, so this degrades to the same honest
        // "skipped" result as PassThroughImageRefiner (still registered, unused) whenever the key
        // is missing or the trial's call allowance runs out.
        services.AddHttpClient<IImageRefiner, RemoveBgImageRefiner>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        // Gemini rather than Claude: this deployment has no paid Anthropic key, and Gemini's free
        // tier (aistudio.google.com/apikey, no billing account) covers the same job. Both
        // implementations sit behind ICaptionGenerator — ClaudeCaptionGenerator is left in place,
        // unregistered, for when a paid key is available; swapping back is a one-line change here.
        services.AddHttpClient<ICaptionGenerator, GeminiCaptionGenerator>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        // Same free-tier reasoning as captions — a DM reply is not a heavier task.
        services.AddHttpClient<IReplyDrafter, GeminiReplyDrafter>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        // Same free-tier reasoning as captions — classifying a comment is not a heavier task.
        services.AddHttpClient<ICommentClassifier, GeminiCommentClassifier>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        // Same free-tier reasoning as captions — phrasing one negotiation line is not a heavier task.
        services.AddHttpClient<INegotiationDrafter, GeminiNegotiationDrafter>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IPagePublisher, GraphPagePublisher>(client =>
        {
            // Photo uploads are slower than a JSON call; the default 100s is not generous here.
            client.Timeout = TimeSpan.FromMinutes(2);
        });

        services.AddSingleton<IFacebookConnectSettings, FacebookConnectSettings>();

        // The OAuth and Pages calls are small JSON round trips, not uploads.
        services.AddHttpClient<IFacebookOAuthClient, FacebookOAuthClient>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IPageDirectory, GraphPageDirectory>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IPageWebhookSubscriber, GraphPageWebhookSubscriber>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IMessengerClient, GraphMessengerClient>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IMessengerProfileClient, GraphMessengerProfileClient>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<ICommentReplier, GraphCommentReplier>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<IPostCommentsReader, GraphPostCommentsReader>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        services.AddHttpClient<ICommentPrivateReplySender, GraphCommentPrivateReplySender>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));

        return services;
    }

    /// <summary>
    /// Where the Data Protection key ring lives. Deliberately not the database: keys sitting in
    /// the same store as the ciphertext they protect means one dump yields both, and
    /// encryption-at-rest stops meaning anything against the likeliest breach.
    /// </summary>
    private static DirectoryInfo ResolveKeyRingDirectory(IConfiguration configuration)
    {
        var configured = configuration["DataProtection:KeyRingPath"];

        var path = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "keys")
            : configured;

        return Directory.CreateDirectory(path);
    }
}
