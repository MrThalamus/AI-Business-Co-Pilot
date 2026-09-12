using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Identity.Admin;
using Dordam.Infrastructure.Identity.Passwords;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Admin;

/// <summary>
/// AdminSeedService against an in-memory SQLite DbContext. Pins down: seeding is a silent no-op
/// with no configuration; it never runs twice; and it never touches an admin row that already
/// exists, even if the configured password has since changed.
/// </summary>
public class AdminSeedServiceTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly PasswordHasher _hasher = new();

    public AdminSeedServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(null));
        _db.Database.EnsureCreated();
    }

    private AdminSeedService CreateService(string? email, string? password) =>
        new(_db, _hasher, Options.Create(new AdminSeedOptions { Email = email, Password = password }));

    [Fact]
    public async Task Seeding_with_both_settings_present_creates_an_admin_business()
    {
        await CreateService("admin@dordam.app", "SuperSecret#2026").SeedAsync();

        var admin = await _db.Businesses.SingleAsync(b => b.Email == "admin@dordam.app");

        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.True(_hasher.Verify("SuperSecret#2026", admin.PasswordHash!));
    }

    [Theory]
    [InlineData(null, "SuperSecret#2026")]
    [InlineData("admin@dordam.app", null)]
    [InlineData(null, null)]
    [InlineData("", "SuperSecret#2026")]
    [InlineData("admin@dordam.app", "")]
    public async Task Seeding_skips_silently_when_either_setting_is_absent(string? email, string? password)
    {
        await CreateService(email, password).SeedAsync();

        Assert.False(await _db.Businesses.AnyAsync());
    }

    [Fact]
    public async Task Seeding_twice_creates_only_one_admin_account()
    {
        var service = CreateService("admin@dordam.app", "SuperSecret#2026");

        await service.SeedAsync();
        await service.SeedAsync();

        Assert.Equal(1, await _db.Businesses.CountAsync(b => b.Email == "admin@dordam.app"));
    }

    [Fact]
    public async Task Seeding_never_overwrites_an_existing_account_with_the_same_email()
    {
        var existing = new Business
        {
            Email = "admin@dordam.app",
            PasswordHash = _hasher.Hash("OriginalPassword#1"),
            OwnerName = "Original Owner",
            BusinessName = "Original Business",
            Role = UserRole.Owner,
        };

        _db.Businesses.Add(existing);
        await _db.SaveChangesAsync();

        // A differently-cased email and a different configured password: neither should matter —
        // an existing row at that email is left exactly as it was.
        await CreateService("Admin@Dordam.app", "SuperSecret#2026").SeedAsync();

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "admin@dordam.app");

        Assert.Equal(UserRole.Owner, stored.Role);
        Assert.True(_hasher.Verify("OriginalPassword#1", stored.PasswordHash!));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid? businessId) : Dordam.Application.Common.Interfaces.Security.ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
