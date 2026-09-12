using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Application.Modules.Auth.Services;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Identity.Jwt;
using Dordam.Infrastructure.Identity.Passwords;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Auth;

/// <summary>
/// The settings round trip for DM auto-send. What matters here: it defaults off with a strict
/// threshold for a freshly registered business, GET/PUT agree, and one business can never touch
/// another's settings through this endpoint — same tenant-isolation shape as every other
/// business-scoped write in this codebase.
/// </summary>
public class AuthServiceDmAutoReplySettingsTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;

    public AuthServiceDmAutoReplySettingsTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(BusinessA));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = BusinessA,
                Email = "a@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner A",
                BusinessName = "Shop A",
            },
            new Business
            {
                Id = BusinessB,
                Email = "b@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner B",
                BusinessName = "Shop B",
            });

        _db.SaveChanges();
    }

    private AuthService CreateService(Guid? tenantId) =>
        new(_db, new PasswordHasher(), new JwtTokenService(Options.Create(new JwtOptions
        {
            SigningKey = "unit-test-signing-key-unit-test-signing-key",
        })), new FakeGoogleTokenVerifier(), new FixedTenant(tenantId),
            new FakeEmailSender(), new FakeEmailVerificationSettings(), TimeProvider.System,
            NullLogger<AuthService>.Instance);

    [Fact]
    public async Task A_freshly_seeded_business_defaults_to_disabled_with_a_strict_threshold()
    {
        var stored = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);

        Assert.False(stored.DmAutoReplyEnabled);
        Assert.Equal(0.95, stored.DmAutoReplyConfidenceThreshold);
    }

    [Fact]
    public async Task Updating_settings_is_reflected_immediately_in_the_profile_response()
    {
        var result = await CreateService(BusinessA).UpdateDmAutoReplySettingsAsync(
            new UpdateDmAutoReplySettingsRequest { Enabled = true, ConfidenceThreshold = 0.8 });

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.DmAutoReplyEnabled);
        Assert.Equal(0.8, result.Value.DmAutoReplyConfidenceThreshold);

        var stored = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);
        Assert.True(stored.DmAutoReplyEnabled);
        Assert.Equal(0.8, stored.DmAutoReplyConfidenceThreshold);
    }

    [Fact]
    public async Task A_business_cannot_change_another_businesss_settings()
    {
        await CreateService(BusinessB).UpdateDmAutoReplySettingsAsync(
            new UpdateDmAutoReplySettingsRequest { Enabled = true, ConfidenceThreshold = 0.1 });

        var stored = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);

        Assert.False(stored.DmAutoReplyEnabled);
        Assert.Equal(0.95, stored.DmAutoReplyConfidenceThreshold);
    }

    [Fact]
    public async Task No_signed_in_business_is_refused()
    {
        var result = await CreateService(null).UpdateDmAutoReplySettingsAsync(
            new UpdateDmAutoReplySettingsRequest { Enabled = true, ConfidenceThreshold = 0.5 });

        Assert.False(result.IsSuccess);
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

    private sealed class FakeGoogleTokenVerifier : IGoogleTokenVerifier
    {
        public GoogleTokenVerificationResult? Next { get; set; }

        public Task<GoogleTokenVerificationResult?> VerifyAsync(string idToken, CancellationToken ct = default) =>
            Task.FromResult(Next);
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeEmailVerificationSettings : IEmailVerificationSettings
    {
        public string FrontendBaseUrl => "http://localhost:3000";

        public TimeSpan TokenLifetime => TimeSpan.FromHours(24);

        public TimeSpan ResendCooldown => TimeSpan.FromSeconds(60);
    }
}
