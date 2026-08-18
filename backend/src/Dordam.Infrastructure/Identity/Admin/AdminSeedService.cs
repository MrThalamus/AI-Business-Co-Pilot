using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Admin.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Identity.Admin;

/// <summary>
/// Creates the one platform admin account on startup, from <c>Admin:Email</c> and
/// <c>Admin:Password</c>. Silent no-op when either is absent — this deployment simply has no
/// admin yet, not a startup failure — and idempotent once the account exists: an existing row's
/// role and password are never touched here again.
/// </summary>
public class AdminSeedService(
    IDordamDbContext db,
    IPasswordHasher passwordHasher,
    IOptions<AdminSeedOptions> options) : IAdminSeedService
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.Email) || string.IsNullOrWhiteSpace(settings.Password))
        {
            return;
        }

        var email = settings.Email.Trim().ToLowerInvariant();

        var exists = await db.Businesses.AnyAsync(b => b.Email == email, ct);

        if (exists)
        {
            return;
        }

        db.Businesses.Add(new Business
        {
            Email = email,
            PasswordHash = passwordHasher.Hash(settings.Password),
            OwnerName = "Platform Admin",
            BusinessName = "Dordam",
            Role = UserRole.Admin,
        });

        await db.SaveChangesAsync(ct);
    }
}
