using System.Text.Json;
using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Application.Modules.Auth.Services;
using Dordam.Domain.Enums;
using Dordam.Infrastructure.Identity.Passwords;
using Dordam.Infrastructure.Identity.Jwt;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Auth;

/// <summary>
/// AuthService against an in-memory SQLite DbContext, pinning down the one security requirement
/// that matters most for the admin role: registration can never produce anything but an Owner,
/// no matter what the caller puts in the request body.
/// </summary>
public class AuthServiceRoleTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;

    public AuthServiceRoleTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(null));
        _db.Database.EnsureCreated();
    }

    private AuthService CreateService() =>
        new(_db, new PasswordHasher(), new JwtTokenService(Options.Create(new JwtOptions
        {
            SigningKey = "unit-test-signing-key-unit-test-signing-key",
        })), new FakeGoogleTokenVerifier(), new FixedTenant(null),
            new FakeEmailSender(), new FakeEmailVerificationSettings(), TimeProvider.System,
            NullLogger<AuthService>.Instance);

    [Fact]
    public async Task A_freshly_registered_business_defaults_to_owner()
    {
        var result = await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "shop@example.com.bd",
            Password = "Password123!",
            OwnerName = "Karim",
            BusinessName = "Karim's Shop",
        });

        Assert.True(result.IsSuccess);

        var stored = await _db.Businesses.FirstAsync(b => b.Email == "shop@example.com.bd");
        Assert.Equal(UserRole.Owner, stored.Role);
    }

    [Fact]
    public void RegisterRequest_has_no_role_property_to_bind_from_the_request_body()
    {
        // The DTO itself is the first line of defence: there is no settable Role/role member for
        // model binding to ever populate, regardless of what a caller sends.
        var properties = typeof(RegisterRequest).GetProperties();

        Assert.DoesNotContain(properties, p => p.Name.Equals("Role", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_request_body_carrying_an_unexpected_role_field_still_produces_an_owner_account()
    {
        // Simulates what ASP.NET Core's JSON model binder does with an unrecognised property: it
        // is silently ignored because RegisterRequest has nowhere to put it.
        const string json = """
            {
                "email": "sneaky@example.com.bd",
                "password": "Password123!",
                "ownerName": "Sneaky Seller",
                "businessName": "Sneaky Shop",
                "role": "Admin"
            }
            """;

        var request = JsonSerializer.Deserialize<RegisterRequest>(
            json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var result = await CreateService().RegisterAsync(request);

        Assert.True(result.IsSuccess);

        var stored = await _db.Businesses.FirstAsync(b => b.Email == "sneaky@example.com.bd");
        Assert.Equal(UserRole.Owner, stored.Role);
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
