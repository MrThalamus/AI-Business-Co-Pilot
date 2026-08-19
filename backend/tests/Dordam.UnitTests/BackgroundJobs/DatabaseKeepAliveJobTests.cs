using Dordam.Application.Common.Interfaces.Security;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Infrastructure.BackgroundJobs.Jobs;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.BackgroundJobs;

/// <summary>
/// The keep-alive ping against a real (in-memory SQLite) DbContext. What matters is not that a
/// query runs, but that this query cannot ever be the reason a row changed — it runs unattended
/// every two days for the lifetime of the deployment, on the same tables Analytics aggregates.
/// </summary>
public class DatabaseKeepAliveJobTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;

    public DatabaseKeepAliveJobTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(options, new FixedTenant(BusinessA));
        _db.Database.EnsureCreated();

        _db.Businesses.Add(new Business
        {
            Id = BusinessA, Email = "a@shop.com.bd", PasswordHash = "x",
            OwnerName = "Owner A", BusinessName = "Shop A",
        });

        _db.Products.Add(new Product
        {
            BusinessId = BusinessA, Name = "Jamdani Saree", Price = 3000m, StockQuantity = 5,
        });

        _db.SaveChanges();
    }

    [Fact]
    public async Task PingAsync_ReachesTheDatabaseWithoutThrowing()
    {
        await DatabaseKeepAliveJob.PingAsync(_db, CancellationToken.None);
    }

    [Fact]
    public async Task PingAsync_LeavesBusinessTablesUntouched()
    {
        var businessesBefore = await _db.Businesses.CountAsync();
        var productsBefore = await _db.Products.CountAsync();
        var stockBefore = await _db.Products.Select(p => p.StockQuantity).SingleAsync();

        await DatabaseKeepAliveJob.PingAsync(_db, CancellationToken.None);

        Assert.Equal(businessesBefore, await _db.Businesses.CountAsync());
        Assert.Equal(productsBefore, await _db.Products.CountAsync());
        Assert.Equal(stockBefore, await _db.Products.Select(p => p.StockQuantity).SingleAsync());
    }

    [Fact]
    public async Task PingAsync_TracksNothing()
    {
        // Start from a clean tracker so what is asserted is the ping's own effect, not the
        // seed rows this fixture happens to still be tracking from its constructor.
        _db.ChangeTracker.Clear();

        await DatabaseKeepAliveJob.PingAsync(_db, CancellationToken.None);

        // Nothing entered the change tracker, so a later SaveChanges on a shared scope cannot
        // flush anything this job caused.
        Assert.Empty(_db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task PingAsync_IsSafeToRunRepeatedly()
    {
        for (var i = 0; i < 5; i++)
        {
            await DatabaseKeepAliveJob.PingAsync(_db, CancellationToken.None);
        }

        Assert.Equal(1, await _db.Products.CountAsync());
    }

    // ---- Interval ----

    [Fact]
    public void DefaultInterval_StaysInsideTheSevenDayPauseWindow()
    {
        Assert.Equal(TimeSpan.FromHours(48), new KeepAliveOptions().EffectiveInterval);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(200)]
    public void OutOfRangeInterval_FallsBackToTheDefault(double hours)
    {
        // A zero or negative interval would throw out of PeriodicTimer and take the whole host
        // down; an interval past the pause window is a keep-alive that does not keep anything
        // alive. Both are mistyped configuration, not a reason to fail or to pretend.
        Assert.Equal(
            TimeSpan.FromHours(48),
            new KeepAliveOptions { IntervalHours = hours }.EffectiveInterval);
    }

    [Fact]
    public void ConfiguredInterval_IsHonouredWhenSensible()
    {
        Assert.Equal(
            TimeSpan.FromHours(72),
            new KeepAliveOptions { IntervalHours = 72 }.EffectiveInterval);
    }

    [Fact]
    public void KeepAlive_IsOffUnlessTurnedOn()
    {
        // Local `dotnet run` should not open connections on a timer nobody configured.
        Assert.False(new KeepAliveOptions().Enabled);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
