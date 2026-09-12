using System.Text.RegularExpressions;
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
using Microsoft.Extensions.Time.Testing;

namespace Dordam.UnitTests.Auth;

/// <summary>
/// The email/password verification flow end to end against an in-memory SQLite DbContext: a fresh
/// registration sends exactly one link, the token in it verifies the right account and only once,
/// an expired or already-used token is refused, the resend cooldown is enforced per account, and a
/// Google sign-up never receives one of these emails at all (it is verified by Google instead — see
/// AuthService.GoogleSignInAsync).
/// </summary>
public class AuthServiceEmailVerificationTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.Parse("2026-09-12T10:00:00Z"));
    private readonly FakeEmailSender _emailSender = new();
    private readonly FakeEmailVerificationSettings _settings = new();
    private readonly PasswordHasher _hasher = new();

    public AuthServiceEmailVerificationTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(options, new FixedTenant(null));
        _db.Database.EnsureCreated();
    }

    private AuthService CreateService() =>
        new(_db, _hasher, new JwtTokenService(Options.Create(new JwtOptions
        {
            SigningKey = "unit-test-signing-key-unit-test-signing-key",
        })), new FakeGoogleTokenVerifier(), new FixedTenant(null),
            _emailSender, _settings, _clock, NullLogger<AuthService>.Instance);

    [Fact]
    public async Task Registering_sends_exactly_one_verification_email_with_a_working_link()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "shop@example.com.bd",
            Password = "Password123!",
            OwnerName = "Karim",
            BusinessName = "Karim's Shop",
        });

        Assert.Single(_emailSender.Sent);
        Assert.Equal("shop@example.com.bd", _emailSender.Sent[0].ToEmail);

        var token = ExtractToken(_emailSender.Sent[0].HtmlBody);
        var result = await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = token });

        Assert.True(result.IsSuccess);
        Assert.Equal("shop@example.com.bd", result.Value!.Email);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "shop@example.com.bd");
        Assert.True(stored.IsEmailVerified);
    }

    [Fact]
    public async Task A_verified_tokens_link_cannot_be_used_a_second_time()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "twice@example.com.bd",
            Password = "Password123!",
            OwnerName = "Rima",
            BusinessName = "Rima's Shop",
        });

        var token = ExtractToken(_emailSender.Sent[0].HtmlBody);
        await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = token });

        var replay = await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = token });

        Assert.False(replay.IsSuccess);
        Assert.Equal(ResultError.NotFound, replay.Error);
    }

    [Fact]
    public async Task An_expired_token_is_refused_and_leaves_the_account_unverified()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "late@example.com.bd",
            Password = "Password123!",
            OwnerName = "Nusrat",
            BusinessName = "Nusrat's Shop",
        });

        var token = ExtractToken(_emailSender.Sent[0].HtmlBody);
        _clock.Advance(_settings.TokenLifetime + TimeSpan.FromMinutes(1));

        var result = await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = token });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);

        var stored = await _db.Businesses.SingleAsync(b => b.Email == "late@example.com.bd");
        Assert.False(stored.IsEmailVerified);
    }

    [Fact]
    public async Task A_garbage_token_is_refused()
    {
        var result = await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = "not-a-real-token" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);
    }

    [Fact]
    public async Task Resend_within_the_cooldown_is_refused_with_a_wait_time_and_sends_nothing_new()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "impatient@example.com.bd",
            Password = "Password123!",
            OwnerName = "Owner",
            BusinessName = "Shop",
        });

        Assert.Single(_emailSender.Sent);

        var result = await CreateService().ResendVerificationEmailAsync(
            new ResendVerificationEmailRequest { Email = "impatient@example.com.bd" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.TooManyRequests, result.Error);
        Assert.Single(_emailSender.Sent);
    }

    [Fact]
    public async Task Resend_after_the_cooldown_sends_a_new_working_link()
    {
        await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "patient@example.com.bd",
            Password = "Password123!",
            OwnerName = "Owner",
            BusinessName = "Shop",
        });

        _clock.Advance(_settings.ResendCooldown + TimeSpan.FromSeconds(1));

        var result = await CreateService().ResendVerificationEmailAsync(
            new ResendVerificationEmailRequest { Email = "patient@example.com.bd" });

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _emailSender.Sent.Count);

        var newToken = ExtractToken(_emailSender.Sent[1].HtmlBody);
        var verify = await CreateService().VerifyEmailAsync(new VerifyEmailRequest { Token = newToken });

        Assert.True(verify.IsSuccess);
    }

    [Fact]
    public async Task Resend_for_an_unknown_email_reports_the_same_generic_success_and_sends_nothing()
    {
        var result = await CreateService().ResendVerificationEmailAsync(
            new ResendVerificationEmailRequest { Email = "nobody@example.com.bd" });

        Assert.True(result.IsSuccess);
        Assert.Empty(_emailSender.Sent);
    }

    [Fact]
    public async Task Resend_for_an_already_verified_account_reports_success_and_sends_nothing()
    {
        _db.Businesses.Add(new Business
        {
            Email = "already@example.com.bd",
            PasswordHash = _hasher.Hash("Password123!"),
            OwnerName = "Owner",
            BusinessName = "Shop",
            IsEmailVerified = true,
        });
        await _db.SaveChangesAsync();

        var result = await CreateService().ResendVerificationEmailAsync(
            new ResendVerificationEmailRequest { Email = "already@example.com.bd" });

        Assert.True(result.IsSuccess);
        Assert.Empty(_emailSender.Sent);
    }

    [Fact]
    public async Task A_google_sign_up_never_receives_a_verification_email()
    {
        var google = new FakeGoogleTokenVerifier
        {
            Next = new GoogleTokenVerificationResult("google-sub-1", "googleowner@example.com", true, "Karim"),
        };

        var service = new AuthService(_db, _hasher, new JwtTokenService(Options.Create(new JwtOptions
        {
            SigningKey = "unit-test-signing-key-unit-test-signing-key",
        })), google, new FixedTenant(null), _emailSender, _settings, _clock, NullLogger<AuthService>.Instance);

        var result = await service.GoogleSignInAsync(new GoogleSignInRequest { IdToken = "token" });

        Assert.True(result.IsSuccess);
        Assert.Empty(_emailSender.Sent);
        Assert.Equal(0, await _db.EmailVerificationTokens.CountAsync());
    }

    private static string ExtractToken(string htmlBody)
    {
        var match = Regex.Match(htmlBody, @"token=([0-9A-Fa-f]+)");
        Assert.True(match.Success, "Verification email did not contain a token link.");

        return match.Groups[1].Value;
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
        public List<(string ToEmail, string Subject, string HtmlBody)> Sent { get; } = [];

        public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
        {
            Sent.Add((toEmail, subject, htmlBody));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEmailVerificationSettings : IEmailVerificationSettings
    {
        public string FrontendBaseUrl => "http://localhost:3000";

        public TimeSpan TokenLifetime => TimeSpan.FromHours(24);

        public TimeSpan ResendCooldown => TimeSpan.FromSeconds(60);
    }
}
