using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Integrations.Dtos;
using Dordam.Application.Modules.Integrations.Services;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Persistence;
using Dordam.Infrastructure.Security.TokenProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// The three attacks the connect flow has to survive, and the ordinary paths around them.
///
/// The callback is anonymous — Facebook redirects a browser to it with no token — so these tests
/// exist to prove that the state alone cannot be forged, cannot be reused, and cannot be completed
/// from a browser other than the one that started the flow.
/// </summary>
public class FacebookConnectTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly IOAuthStateProtector _stateProtector;
    private readonly FakeOAuthClient _oauth = new();
    private readonly FakePageDirectory _pages = new();
    private readonly FakeWebhookSubscriber _webhookSubscriber = new();
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.Parse("2026-08-14T10:00:00Z"));

    public FacebookConnectTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new DordamDbContext(options, new FixedTenant(BusinessA));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            NewBusiness(BusinessA, "a@shop.com.bd"),
            NewBusiness(BusinessB, "b@shop.com.bd"));

        _db.SaveChanges();

        _stateProtector = new DataProtectionOAuthStateProtector(
            DataProtectionProvider.Create(nameof(FacebookConnectTests)),
            NullLogger<DataProtectionOAuthStateProtector>.Instance);
    }

    private static Business NewBusiness(Guid id, string email) => new()
    {
        Id = id,
        Email = email,
        PasswordHash = "x",
        OwnerName = "Owner",
        BusinessName = "Shop",
    };

    private FacebookConnectService CreateService(Guid? tenantId) =>
        new(
            _db,
            new FixedTenant(tenantId),
            _stateProtector,
            new FakeTokenProtector(),
            _oauth,
            _pages,
            _webhookSubscriber,
            new FixedSettings(),
            _clock,
            NullLogger<FacebookConnectService>.Instance);

    /// <summary>Runs the start step and returns everything the callback will need.</summary>
    private async Task<(string State, string Nonce)> StartAsync(Guid businessId)
    {
        var result = await CreateService(businessId).StartConnectAsync(force: false);

        Assert.True(result.IsSuccess);

        var url = result.Value!.AuthorizationUrl;
        var state = Uri.UnescapeDataString(url.Split("state=")[1].Split('&')[0]);

        return (state, result.Value.BindingNonce);
    }

    // --- the ordinary path -------------------------------------------------------------------

    [Fact]
    public async Task A_complete_flow_connects_the_chosen_page()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        Assert.Equal(CallbackOutcome.ReadyToSelectPage, outcome);

        var pages = await CreateService(BusinessA).ListPagesAsync();

        Assert.True(pages.IsSuccess);
        Assert.Equal(2, pages.Value!.Pages.Count);

        var connected = await CreateService(BusinessA).ConnectPageAsync("1001");

        Assert.True(connected.IsSuccess);
        Assert.True(connected.Value!.Connected);
        Assert.Equal("1001", connected.Value.PageId);

        var business = await _db.Businesses.FirstAsync(b => b.Id == BusinessA);

        Assert.True(business.PageTokenIsValid);
        Assert.NotNull(business.EncryptedPageAccessToken);

        // No known expiry: a Page token derived from a long-lived user token does not expire.
        Assert.Null(business.PageTokenExpiresAtUtc);
    }

    [Fact]
    public async Task The_pending_user_token_is_destroyed_once_a_page_is_chosen()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        await CreateService(BusinessA).ConnectPageAsync("1001");

        // The user token could enumerate every Page this seller administers. It must not outlive
        // the moment it was needed.
        Assert.Empty(await _db.FacebookConnectHandshakes.ToListAsync());
    }

    [Fact]
    public async Task A_page_token_never_appears_in_the_page_list_response()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        var pages = await CreateService(BusinessA).ListPagesAsync();

        var serialized = System.Text.Json.JsonSerializer.Serialize(pages.Value);

        Assert.DoesNotContain("page-token", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("accessToken", serialized, StringComparison.OrdinalIgnoreCase);
    }

    // --- T1: forgery -------------------------------------------------------------------------

    [Fact]
    public async Task A_forged_state_is_refused()
    {
        await StartAsync(BusinessA);

        var outcome = await CreateService(null).HandleCallbackAsync(
            new FacebookCallbackInput("code-1", "clearly-not-a-real-state", null, "whatever"));

        Assert.Equal(CallbackOutcome.InvalidState, outcome);
        Assert.Null((await _db.Businesses.FirstAsync(b => b.Id == BusinessA)).FacebookPageId);
    }

    [Fact]
    public async Task An_expired_state_is_refused()
    {
        // Minted already-expired rather than by winding a fake clock forward: the expiry lives
        // inside the Data Protection payload, which reads the real system clock and so is not
        // affected by the injected TimeProvider. A negative lifetime tests the actual mechanism.
        var (_, nonce) = await StartAsync(BusinessA);

        var expiredState = _stateProtector.Protect(
            BusinessA, Guid.ParseExact(nonce, "N"), TimeSpan.FromMilliseconds(-1));

        var outcome = await CreateService(null)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", expiredState, null, nonce));

        Assert.Equal(CallbackOutcome.InvalidState, outcome);

        // And the handshake it would have claimed is still untouched.
        Assert.True(await _db.FacebookConnectHandshakes.AllAsync(h => h.ConsumedAtUtc == null));
    }

    // --- T2: replay --------------------------------------------------------------------------

    [Fact]
    public async Task A_state_cannot_be_used_twice()
    {
        var (state, nonce) = await StartAsync(BusinessA);
        var input = new FacebookCallbackInput("code-1", state, null, nonce);

        var first = await CreateService(BusinessA).HandleCallbackAsync(input);
        var second = await CreateService(BusinessA).HandleCallbackAsync(input);

        Assert.Equal(CallbackOutcome.ReadyToSelectPage, first);

        // A leaked state paired with a fresh code is the replay. Signature and expiry both pass
        // here; only single-use consumption stops it.
        Assert.Equal(CallbackOutcome.InvalidState, second);
    }

    [Fact]
    public async Task Starting_a_second_attempt_invalidates_the_first()
    {
        var (firstState, firstNonce) = await StartAsync(BusinessA);

        await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA).HandleCallbackAsync(
            new FacebookCallbackInput("code-1", firstState, null, firstNonce));

        Assert.Equal(CallbackOutcome.InvalidState, outcome);
    }

    // --- T3: cross-browser injection ---------------------------------------------------------

    [Fact]
    public async Task A_callback_without_the_binding_cookie_is_refused()
    {
        var (state, _) = await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, null));

        Assert.Equal(CallbackOutcome.InvalidState, outcome);
    }

    [Fact]
    public async Task A_callback_with_someone_elses_binding_cookie_is_refused()
    {
        // The attack this stops: an attacker holds a genuinely signed state for their own
        // business and gets a victim to complete it, capturing the victim's Facebook account onto
        // the attacker's row. Every other control passes cleanly here — the state is valid, unspent
        // and unexpired. Only the browser binding catches it.
        var (attackerState, _) = await StartAsync(BusinessB);
        var (_, victimNonce) = await StartAsync(BusinessA);

        var outcome = await CreateService(null).HandleCallbackAsync(
            new FacebookCallbackInput("victim-code", attackerState, null, victimNonce));

        Assert.Equal(CallbackOutcome.InvalidState, outcome);

        // Nothing was written to the attacker's business.
        Assert.Empty(await _db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == BusinessB && h.EncryptedUserAccessToken != null)
            .ToListAsync());
    }

    [Fact]
    public async Task A_failed_binding_does_not_spend_the_owners_real_attempt()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        var spoiled = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, "bad-cookie"));

        Assert.Equal(CallbackOutcome.InvalidState, spoiled);

        // The owner's own attempt still works — a rejected attempt must not become a way to
        // cancel someone's in-flight connection.
        var genuine = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        Assert.Equal(CallbackOutcome.ReadyToSelectPage, genuine);
    }

    // --- tenant isolation --------------------------------------------------------------------

    [Fact]
    public async Task A_state_for_one_business_never_touches_another()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        await CreateService(BusinessA).ConnectPageAsync("1001");

        var other = await _db.Businesses.FirstAsync(b => b.Id == BusinessB);

        Assert.Null(other.FacebookPageId);
        Assert.Null(other.EncryptedPageAccessToken);
        Assert.False(other.PageTokenIsValid);
    }

    [Fact]
    public async Task A_page_already_connected_to_another_business_is_refused()
    {
        var other = await _db.Businesses.FirstAsync(b => b.Id == BusinessB);
        other.FacebookPageId = "1001";
        other.EncryptedPageAccessToken = "cipher";
        other.PageTokenIsValid = true;
        await _db.SaveChangesAsync();

        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        var result = await CreateService(BusinessA).ConnectPageAsync("1001");

        Assert.False(result.IsSuccess);
        Assert.Equal(Application.Common.Models.ResultError.Conflict, result.Error);

        // The message must not reveal which account holds it.
        Assert.DoesNotContain("b@shop.com.bd", result.Message!, StringComparison.OrdinalIgnoreCase);
    }

    // --- authorization on the page choice ----------------------------------------------------

    [Fact]
    public async Task A_page_the_owner_does_not_administer_is_refused()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        // Without re-checking against Facebook, this endpoint would connect any Page id on earth.
        var result = await CreateService(BusinessA).ConnectPageAsync("999999");

        Assert.False(result.IsSuccess);
        Assert.Equal(Application.Common.Models.ResultError.NotFound, result.Error);
    }

    [Fact]
    public async Task A_page_the_owner_cannot_publish_to_is_refused()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        // 1002 is the Analyst-role Page in the fake directory. It shows up in the list but cannot
        // post, and connecting it would produce a permissions failure at publish time that looks
        // like a bug in the co-pilot.
        var result = await CreateService(BusinessA).ConnectPageAsync("1002");

        Assert.False(result.IsSuccess);
        Assert.Equal(Application.Common.Models.ResultError.Validation, result.Error);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("1001; drop table businesses")]
    [InlineData("not-numeric")]
    [InlineData("")]
    public async Task An_implausible_page_id_is_refused_before_any_graph_call(string pageId)
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        _pages.CallCount = 0;

        var result = await CreateService(BusinessA).ConnectPageAsync(pageId);

        Assert.False(result.IsSuccess);
        Assert.Equal(0, _pages.CallCount);
    }

    // --- ordinary failure paths --------------------------------------------------------------

    [Fact]
    public async Task Declining_on_the_dialog_is_reported_as_denied()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA).HandleCallbackAsync(
            new FacebookCallbackInput(null, state, "access_denied", nonce));

        Assert.Equal(CallbackOutcome.Denied, outcome);
    }

    [Fact]
    public async Task Approving_without_granting_the_publish_permission_is_caught_at_the_callback()
    {
        // Facebook's dialog lets someone approve while unticking individual permissions. Catching
        // it here is the difference between a clear message now and every publish failing later.
        _oauth.MissingScopes = ["pages_manage_posts"];

        var (state, nonce) = await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        Assert.Equal(CallbackOutcome.MissingPermission, outcome);
    }

    [Fact]
    public async Task An_unreachable_facebook_is_distinguished_from_a_refusal()
    {
        _oauth.Unreachable = true;

        var (state, nonce) = await StartAsync(BusinessA);

        var outcome = await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        Assert.Equal(CallbackOutcome.Unavailable, outcome);
    }

    [Fact]
    public async Task Listing_pages_without_a_sign_in_in_progress_is_refused()
    {
        var result = await CreateService(BusinessA).ListPagesAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(Application.Common.Models.ResultError.Validation, result.Error);
    }

    [Fact]
    public async Task The_pending_token_expires_on_our_schedule_not_metas()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        // Meta would keep this token alive for ~60 days. We do not.
        _clock.Advance(TimeSpan.FromMinutes(31));

        var result = await CreateService(BusinessA).ListPagesAsync();

        Assert.False(result.IsSuccess);
        Assert.Empty(await _db.FacebookConnectHandshakes.ToListAsync());
    }

    [Fact]
    public async Task Cancelling_destroys_the_pending_credential()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        Assert.NotEmpty(await _db.FacebookConnectHandshakes.ToListAsync());

        await CreateService(BusinessA).CancelAsync();

        Assert.Empty(await _db.FacebookConnectHandshakes.ToListAsync());
    }

    [Fact]
    public async Task Disconnecting_clears_every_trace_of_the_connection()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        await CreateService(BusinessA).ConnectPageAsync("1001");
        await CreateService(BusinessA).DisconnectAsync();

        var business = await _db.Businesses.FirstAsync(b => b.Id == BusinessA);

        Assert.Null(business.FacebookPageId);
        Assert.Null(business.EncryptedPageAccessToken);
        Assert.Null(business.FacebookUserId);
        Assert.False(business.PageTokenIsValid);
        Assert.False(business.IsFacebookConnected);
    }

    [Fact]
    public async Task Reconnecting_over_a_live_connection_needs_an_explicit_confirmation()
    {
        var (state, nonce) = await StartAsync(BusinessA);

        await CreateService(BusinessA)
            .HandleCallbackAsync(new FacebookCallbackInput("code-1", state, null, nonce));

        await CreateService(BusinessA).ConnectPageAsync("1001");

        var blocked = await CreateService(BusinessA).StartConnectAsync(force: false);

        Assert.False(blocked.IsSuccess);
        Assert.Equal(Application.Common.Models.ResultError.Conflict, blocked.Error);

        var forced = await CreateService(BusinessA).StartConnectAsync(force: true);

        Assert.True(forced.IsSuccess);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    // --- test doubles ------------------------------------------------------------------------

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }

    private sealed class FixedSettings : IFacebookConnectSettings
    {
        public int StateLifetimeMinutes => 10;

        public int PendingUserTokenLifetimeMinutes => 30;
    }

    /// <summary>Reversible stand-in for the real protector — the tests are not about encryption.</summary>
    private sealed class FakeTokenProtector : ITokenProtector
    {
        public string Protect(string plaintext) => $"enc:{plaintext}";

        public string? Unprotect(string ciphertext) =>
            ciphertext.StartsWith("enc:", StringComparison.Ordinal) ? ciphertext[4..] : null;
    }

    private sealed class FakeOAuthClient : IFacebookOAuthClient
    {
        public bool Unreachable { get; set; }

        public IReadOnlyList<string> MissingScopes { get; set; } = [];

        public bool IsConfigured => true;

        public string BuildAuthorizationUrl(string state) =>
            $"https://www.facebook.com/v21.0/dialog/oauth?state={Uri.EscapeDataString(state)}";

        public Task<TokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult(Unreachable
                ? new TokenExchangeResult(false, null, null, null, "unreachable", true)
                : new TokenExchangeResult(
                    true, "user-token", DateTimeOffset.UtcNow.AddDays(60), "fb-user-1", null, false));

        public Task<PermissionCheckResult> CheckGrantedPermissionsAsync(
            string userAccessToken, CancellationToken ct = default) =>
            Task.FromResult(new PermissionCheckResult(true, MissingScopes, null, false));
    }

    /// <summary>
    /// Always succeeds — the webhook subscription is best-effort by design (see
    /// IPageWebhookSubscriber's class doc), so no connect test needs it to do anything but exist.
    /// </summary>
    private sealed class FakeWebhookSubscriber : IPageWebhookSubscriber
    {
        public Task<bool> SubscribeAsync(
            string pageId, string pageAccessToken, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<PageWebhookSubscriptionStatus> GetSubscriptionStatusAsync(
            string pageId, string pageAccessToken, CancellationToken ct = default) =>
            Task.FromResult(new PageWebhookSubscriptionStatus(
                Reachable: true, SubscribedFields: ["feed", "messages"]));
    }

    private sealed class FakePageDirectory : IPageDirectory
    {
        public int CallCount { get; set; }

        public Task<PageListResult> ListManagedPagesAsync(
            string userAccessToken, CancellationToken ct = default)
        {
            CallCount++;

            return Task.FromResult(new PageListResult(
                true,
                [
                    new ManagedPage("1001", "Ruma's Sarees", "page-token-1001", true),

                    // Analyst role: visible, but cannot publish.
                    new ManagedPage("1002", "Old Shop Page", "page-token-1002", false),
                ],
                null,
                false,
                false));
        }
    }
}
