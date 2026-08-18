namespace Dordam.Application.Modules.Admin.Services;

/// <summary>Seeds the platform admin account at startup. See <see cref="IAdminOverviewService"/> for what that account can see.</summary>
public interface IAdminSeedService
{
    Task SeedAsync(CancellationToken ct = default);
}
