using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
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
/// AuthService.GoogleSignInAsync against an in-memory SQLite DbContext. Pins down the two things
/// that matter most: a token that does not verify is refused outright, and an existing
/// email/password account is linked rather than duplicated when the same email signs in with
/// Google — the unique index on Email would reject a duplicate anyway, but this confirms the
/// service reaches the same row deliberately, not by accident of a constraint violation.
/// </summary>
public class AuthServiceGoogleSignInTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly FakeGoogleTokenVerifier _google = new();
    private readonly PasswordHasher _hasher = new();

    public AuthServiceGoogleSignInTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(null));
        _db.Database.EnsureCreated();
    }

    private AuthService CreateService() =>
        new(_db, _hasher, new JwtTokenService(Options.Create(new JwtOptions
        {
            SigningKey = "unit-test-signing-key-unit-test-signing-key",
        })), _google, new FixedTenant(null),
            new FakeEmailSender(), new FakeEmailVerificationSettings(), TimeProvider.System,
            NullLogger<AuthService>.Instance);

    [Fact]
    public async Task A_new_email_creates_exactly_one_account_already_marked_verified()
    {
        _google.Next = new GoogleTokenVerificationResult("google-sub-1", "new@example.com", true, "Karim Hossain");

        var result = await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token" });

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value!.AccessToken);

        var count = await _db.Businesses.CountAsync(b => b.Email == "new@example.com");
        Assert.Equal(1, count);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "new@example.com");
        Assert.True(stored.IsEmailVerified);
        Assert.Equal("google-sub-1", stored.GoogleId);
        Assert.Null(stored.PasswordHash);
        Assert.Equal("Karim Hossain", stored.OwnerName);
    }

    [Fact]
    public async Task An_existing_email_password_account_is_linked_not_duplicated()
    {
        _db.Businesses.Add(new Business
        {
            Email = "shop@example.com",
            PasswordHash = _hasher.Hash("Password123!"),
            OwnerName = "Rima",
            BusinessName = "Rima's Shop",
            IsEmailVerified = false,
        });
        await _db.SaveChangesAsync();

        _google.Next = new GoogleTokenVerificationResult("google-sub-2", "shop@example.com", true, "Rima Akter");

        var result = await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token" });

        Assert.True(result.IsSuccess);

        var count = await _db.Businesses.CountAsync(b => b.Email == "shop@example.com");
        Assert.Equal(1, count);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "shop@example.com");
        Assert.Equal("google-sub-2", stored.GoogleId);

        // The password the account was created with must survive linking — Google is now an
        // additional way in, not a replacement for the existing one.
        Assert.True(_hasher.Verify("Password123!", stored.PasswordHash!));

        // Google vouching for the address is enough to promote a previously-unverified account.
        Assert.True(stored.IsEmailVerified);
    }

    [Fact]
    public async Task An_invalid_or_tampered_token_is_rejected_and_creates_nothing()
    {
        _google.Next = null;

        var result = await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "garbage" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Unauthorized, result.Error);
        Assert.Equal(0, await _db.Businesses.CountAsync());
    }

    [Fact]
    public async Task The_existing_email_password_login_flow_is_unaffected_by_google_support_existing()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "plain@example.com",
            Password = "Password123!",
            OwnerName = "Karim",
            BusinessName = "Karim's Shop",
        });

        var result = await CreateService().LoginAsync(
            new LoginRequest { Email = "plain@example.com", Password = "Password123!" });

        Assert.True(result.IsSuccess);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "plain@example.com");
        Assert.False(stored.IsEmailVerified);
        Assert.Null(stored.GoogleId);
    }

    [Fact]
    public async Task A_google_only_account_cannot_log_in_with_a_password_and_gets_a_clear_reason()
    {
        _google.Next = new GoogleTokenVerificationResult("google-sub-3", "googleonly@example.com", true, "Nusrat");
        await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token" });

        var result = await CreateService().LoginAsync(
            new LoginRequest { Email = "googleonly@example.com", Password = "anything" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Unauthorized, result.Error);
        Assert.Contains("Google", result.Message);
    }

    [Fact]
    public async Task A_second_google_account_on_the_same_email_is_refused_not_relinked()
    {
        _google.Next = new GoogleTokenVerificationResult("google-sub-original", "shared@example.com", true, "Owner");
        await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token-1" });

        _google.Next = new GoogleTokenVerificationResult("google-sub-different", "shared@example.com", true, "Owner");
        var result = await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token-2" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Conflict, result.Error);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "shared@example.com");
        Assert.Equal("google-sub-original", stored.GoogleId);
    }

    [Fact]
    public async Task A_disabled_accounts_google_sign_in_is_refused()
    {
        _db.Businesses.Add(new Business
        {
            Email = "disabled@example.com",
            GoogleId = "google-sub-4",
            OwnerName = "Owner",
            BusinessName = "Shop",
            IsActive = false,
        });
        await _db.SaveChangesAsync();

        _google.Next = new GoogleTokenVerificationResult("google-sub-4", "disabled@example.com", true, "Owner");

        var result = await CreateService().GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Unauthorized, result.Error);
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
