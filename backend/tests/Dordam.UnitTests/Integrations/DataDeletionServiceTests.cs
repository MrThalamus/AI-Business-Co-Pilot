using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Integrations.Services;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// DataDeletionService against an in-memory SQLite DbContext. Confirms the one thing that matters
/// for App Review: a request for a connected Facebook user actually clears that connection, and
/// every request — connected or not — completes with a confirmation code that later resolves back
/// to the same outcome.
/// </summary>
public class DataDeletionServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.Parse("2026-08-28T12:00:00Z"));

    public DataDeletionServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(options, new FixedTenant(null));
        _db.Database.EnsureCreated();
    }

    private DataDeletionService CreateService() =>
        new(_db, _clock, NullLogger<DataDeletionService>.Instance);

    [Fact]
    public async Task A_request_for_a_connected_facebook_user_clears_the_connection()
    {
        _db.Businesses.Add(new Business
        {
            Id = BusinessA,
            Email = "a@shop.com.bd",
            PasswordHash = "x",
            OwnerName = "Owner A",
            BusinessName = "Shop A",
            FacebookUserId = "fb-user-123",
            FacebookPageId = "page-a",
            FacebookPageName = "Shop A Page",
            EncryptedPageAccessToken = "enc:token",
            PageTokenIsValid = true,
            PageConnectedAtUtc = DateTimeOffset.UtcNow,
        });
        await _db.SaveChangesAsync();

        var result = await CreateService().RequestDeletionAsync("fb-user-123");

        Assert.NotEmpty(result.ConfirmationCode);

        var business = await _db.Businesses.AsNoTracking().SingleAsync(b => b.Id == BusinessA);
        Assert.Null(business.FacebookUserId);
        Assert.Null(business.FacebookPageId);
        Assert.Null(business.EncryptedPageAccessToken);
        Assert.False(business.PageTokenIsValid);

        // Everything that is the seller's own, not Facebook's, must survive untouched.
        Assert.Equal("a@shop.com.bd", business.Email);
        Assert.Equal("Shop A", business.BusinessName);
    }

    [Fact]
    public async Task A_request_for_an_unknown_facebook_user_still_completes()
    {
        var result = await CreateService().RequestDeletionAsync("fb-user-nobody-ever-connected");

        var status = await CreateService().GetStatusAsync(result.ConfirmationCode);

        Assert.NotNull(status);
        Assert.True(status!.Completed);
    }

    [Fact]
    public async Task Each_request_gets_its_own_confirmation_code()
    {
        var first = await CreateService().RequestDeletionAsync("fb-user-a");
        var second = await CreateService().RequestDeletionAsync("fb-user-b");

        Assert.NotEqual(first.ConfirmationCode, second.ConfirmationCode);
    }

    [Fact]
    public async Task GetStatusAsync_reports_the_recorded_request_and_completion_time()
    {
        var result = await CreateService().RequestDeletionAsync("fb-user-123");

        var status = await CreateService().GetStatusAsync(result.ConfirmationCode);

        Assert.NotNull(status);
        Assert.Equal(result.ConfirmationCode, status!.ConfirmationCode);
        Assert.True(status.Completed);
        Assert.Equal(_clock.GetUtcNow(), status.RequestedAtUtc);
        Assert.Equal(_clock.GetUtcNow(), status.CompletedAtUtc);
    }

    [Fact]
    public async Task GetStatusAsync_returns_null_for_a_code_this_app_never_issued()
    {
        var status = await CreateService().GetStatusAsync("never-issued-code");

        Assert.Null(status);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
