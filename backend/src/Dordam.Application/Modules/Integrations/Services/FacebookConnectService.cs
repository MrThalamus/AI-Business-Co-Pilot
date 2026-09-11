using System.Security.Cryptography;
using System.Text;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Integrations.Dtos;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Integrations.Services;

/// <summary>
/// Connects a seller's Facebook Page.
///
/// The whole security question here is that the OAuth callback is anonymous. Facebook redirects a
/// browser to it with no Authorization header, so nothing about the request says which business it
/// belongs to except the state parameter — and the state has to survive an attacker who holds a
/// valid Dordam account of their own. Three controls answer three different attacks:
///
///   * The state is authenticated-encrypted and expires, so it cannot be forged.
///   * The nonce inside it is consumed exactly once, atomically, so a captured state cannot be
///     replayed.
///   * The same nonce must arrive back in a cookie, so a flow started in one browser cannot be
///     completed in another — which is the only thing separating a genuine connect from an
///     attacker tricking a seller into finishing the attacker's flow with the seller's Facebook
///     account.
/// </summary>
public class FacebookConnectService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IOAuthStateProtector stateProtector,
    ITokenProtector tokenProtector,
    IFacebookOAuthClient oauth,
    IPageDirectory pageDirectory,
    IPageWebhookSubscriber webhookSubscriber,
    IFacebookConnectSettings settings,
    TimeProvider clock,
    ILogger<FacebookConnectService> logger) : IFacebookConnectService
{
    public async Task<Result<ConnectStart>> StartConnectAsync(
        bool force,
        CancellationToken ct = default)
    {
        if (!oauth.IsConfigured)
        {
            return Result<ConnectStart>.Failure(
                ResultError.Unavailable,
                "Facebook is not configured on this server yet.");
        }

        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ConnectStart>.Failure(ResultError.Unauthorized, "Not signed in.");
        }

        var business = await db.Businesses
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<ConnectStart>.Failure(ResultError.NotFound, "Business not found.");
        }

        // Reconnecting over a working connection should be something the owner meant to do.
        if (business.IsFacebookConnected && !force)
        {
            return Result<ConnectStart>.Failure(
                ResultError.Conflict,
                "A Facebook Page is already connected. Disconnect it first, or confirm you want to replace it.");
        }

        var now = clock.GetUtcNow();
        var nonce = Guid.NewGuid();
        var lifetime = TimeSpan.FromMinutes(settings.StateLifetimeMinutes);

        // Starting a new attempt abandons any earlier one. That caps live states at one per
        // business, which is the behaviour we want — the alternative is a growing set of valid
        // states with no way for the owner to say which one they meant.
        await ClearHandshakesAsync(businessId, ct);

        db.FacebookConnectHandshakes.Add(new FacebookConnectHandshake
        {
            BusinessId = businessId,
            NonceHash = HashNonce(nonce),
            ExpiresAtUtc = now.Add(lifetime),
        });

        await db.SaveChangesAsync(ct);

        var state = stateProtector.Protect(businessId, nonce, lifetime);

        return Result<ConnectStart>.Success(new ConnectStart(
            oauth.BuildAuthorizationUrl(state),
            nonce.ToString("N"),
            now.Add(lifetime)));
    }

    public async Task<CallbackOutcome> HandleCallbackAsync(
        FacebookCallbackInput input,
        CancellationToken ct = default)
    {
        // Control 1 — the state must decrypt, be intact, and be unexpired. Everything that is not
        // a currently-valid state lands here as null: forged, edited, truncated, timed out, or
        // protected for a different purpose.
        var state = stateProtector.TryUnprotect(input.State);

        if (state is null)
        {
            logger.LogWarning("A Facebook callback arrived with an unusable state.");

            return CallbackOutcome.InvalidState;
        }

        // Control 3 — the nonce must come back in a cookie belonging to the browser that started
        // this. Checked before consuming the handshake so a mismatched attempt does not burn the
        // owner's genuine in-flight state.
        if (!NonceMatchesCookie(state.Nonce, input.BindingNonce))
        {
            // The tripwire worth alerting on: someone completed a flow in a browser other than the
            // one that began it.
            logger.LogWarning(
                "A Facebook callback for business {BusinessId} did not carry a matching browser binding.",
                state.BusinessId);

            return CallbackOutcome.InvalidState;
        }

        // Control 2 — consume the nonce exactly once. A single conditional UPDATE, because a
        // read-then-write lets two concurrent replays both pass the read.
        var now = clock.GetUtcNow();

        // Hashed up front: EF has to send this as a parameter, not translate a method call.
        var nonceHash = HashNonce(state.Nonce);

        // No expiry predicate here on purpose. Expiry is already enforced upstream by control 1,
        // where it lives inside the ciphertext and cannot be reached around — an expired state
        // never gets this far. Repeating it here would add nothing except a second source of truth
        // for when an attempt dies.
        var consumed = await db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == state.BusinessId
                && h.NonceHash == nonceHash
                && h.ConsumedAtUtc == null)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(h => h.ConsumedAtUtc, now)
                    .SetProperty(h => h.UpdatedAtUtc, now),
                ct);

        if (consumed != 1)
        {
            logger.LogWarning(
                "A Facebook callback for business {BusinessId} used a state that was already spent or expired.",
                state.BusinessId);

            return CallbackOutcome.InvalidState;
        }

        // The owner said no on the dialog. The handshake is spent either way — declining ends the
        // attempt, and a fresh one costs a click.
        if (!string.IsNullOrEmpty(input.Error) || string.IsNullOrWhiteSpace(input.Code))
        {
            return CallbackOutcome.Denied;
        }

        var exchange = await oauth.ExchangeCodeAsync(input.Code, ct);

        if (!exchange.Success)
        {
            return exchange.Unreachable
                ? CallbackOutcome.Unavailable
                : CallbackOutcome.ExchangeFailed;
        }

        // Facebook's dialog lets someone approve while unticking individual permissions. Without
        // this check they would sail through, pick a Page, and then find every publish failing.
        var permissions = await oauth.CheckGrantedPermissionsAsync(exchange.UserAccessToken!, ct);

        if (!permissions.Success)
        {
            return permissions.Unreachable
                ? CallbackOutcome.Unavailable
                : CallbackOutcome.ExchangeFailed;
        }

        if (permissions.MissingScopes.Count > 0)
        {
            logger.LogInformation(
                "Business {BusinessId} completed Facebook login without granting {Missing}.",
                state.BusinessId,
                string.Join(", ", permissions.MissingScopes));

            return CallbackOutcome.MissingPermission;
        }

        var handshake = await db.FacebookConnectHandshakes
            .FirstOrDefaultAsync(
                h => h.BusinessId == state.BusinessId && h.NonceHash == nonceHash,
                ct);

        if (handshake is null)
        {
            return CallbackOutcome.InvalidState;
        }

        handshake.EncryptedUserAccessToken = tokenProtector.Protect(exchange.UserAccessToken!);
        handshake.FacebookUserId = exchange.FacebookUserId;

        // Our leash, not Meta's. Meta would keep this alive for ~60 days; it only needs to survive
        // the owner picking a Page.
        handshake.UserTokenExpiresAtUtc =
            now.AddMinutes(settings.PendingUserTokenLifetimeMinutes);

        await db.SaveChangesAsync(ct);

        return CallbackOutcome.ReadyToSelectPage;
    }

    public async Task<Result<FacebookPagesResponse>> ListPagesAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<FacebookPagesResponse>.Failure(ResultError.Unauthorized, "Not signed in.");
        }

        var (handshake, token, failure) = await ResolvePendingTokenAsync(businessId, ct);

        if (failure is not null)
        {
            return Result<FacebookPagesResponse>.Failure(failure.Error, failure.Message);
        }

        var listing = await pageDirectory.ListManagedPagesAsync(token!, ct);

        if (!listing.Success)
        {
            if (listing.TokenRejected)
            {
                await ClearHandshakesAsync(businessId, ct);
                await db.SaveChangesAsync(ct);

                return Result<FacebookPagesResponse>.Failure(
                    ResultError.Validation,
                    "The Facebook sign-in expired. Start connecting again.");
            }

            return Result<FacebookPagesResponse>.Failure(
                listing.Unreachable ? ResultError.Unavailable : ResultError.Validation,
                listing.FailureReason ?? "Facebook would not list your Pages.");
        }

        if (listing.Pages.Count == 0)
        {
            return Result<FacebookPagesResponse>.Failure(
                ResultError.Validation,
                "That Facebook account does not administer any Page. A personal profile is not enough — you need a Page.");
        }

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_show_list",
            Endpoint = nameof(FacebookConnectService) + "." + nameof(ListPagesAsync),
            OccurredAtUtc = clock.GetUtcNow(),
        });

        // Nothing else in this read-only method saves — this is the only write it ever makes.
        await db.SaveChangesAsync(ct);

        // Which Page ids are already spoken for. A deliberate cross-business read, safe because
        // Business carries no query filter, and it never reveals which account holds them.
        var pageIds = listing.Pages.Select(p => p.Id).ToList();

        var taken = await db.Businesses
            .Where(b => b.Id != businessId
                && b.PageTokenIsValid
                && b.FacebookPageId != null
                && pageIds.Contains(b.FacebookPageId))
            .Select(b => b.FacebookPageId!)
            .ToListAsync(ct);

        var options = listing.Pages
            .Select(p => new FacebookPageOption(
                p.Id,
                p.Name,
                p.CanCreateContent,
                taken.Contains(p.Id)))
            .ToList();

        return Result<FacebookPagesResponse>.Success(
            new FacebookPagesResponse(options, handshake!.UserTokenExpiresAtUtc!.Value));
    }

    public async Task<Result<FacebookConnectionStatusResponse>> ConnectPageAsync(
        string pageId,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.Unauthorized, "Not signed in.");
        }

        if (!IsPlausiblePageId(pageId))
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.Validation, "That is not a Facebook Page id.");
        }

        var (_, token, failure) = await ResolvePendingTokenAsync(businessId, ct);

        if (failure is not null)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(failure.Error, failure.Message);
        }

        // Re-fetched from Facebook rather than trusted from the request or a cached list. This is
        // the authorization check: without it, this endpoint would connect any Page id on Facebook
        // that the caller cared to name.
        var listing = await pageDirectory.ListManagedPagesAsync(token!, ct);

        if (!listing.Success)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                listing.Unreachable ? ResultError.Unavailable : ResultError.Validation,
                listing.FailureReason ?? "Facebook would not confirm your Pages.");
        }

        if (listing.Pages.FirstOrDefault(p => p.Id == pageId) is not { } chosen)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.NotFound,
                "That Page is not available on the connected Facebook account.");
        }

        if (!chosen.CanCreateContent)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.Validation,
                $"You do not have permission to publish to {chosen.Name}. You need to be an editor or admin of that Page.");
        }

        var alreadyTaken = await db.Businesses.AnyAsync(
            b => b.Id != businessId && b.FacebookPageId == pageId && b.PageTokenIsValid,
            ct);

        if (alreadyTaken)
        {
            // Never say which account — that would confirm another seller uses this Page.
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.Conflict,
                "This Page is already connected to another Dordam account. Disconnect it there first.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.NotFound, "Business not found.");
        }

        var now = clock.GetUtcNow();

        business.FacebookPageId = chosen.Id;
        business.FacebookPageName = chosen.Name;
        business.EncryptedPageAccessToken = tokenProtector.Protect(chosen.AccessToken);
        business.FacebookUserId = await ReadHandshakeUserIdAsync(businessId, ct);
        business.PageConnectedAtUtc = now;

        // Null on purpose: a Page token derived from a long-lived user token does not expire.
        // PageTokenIsValid is the signal that matters, and Graph error 190 is what clears it.
        business.PageTokenExpiresAtUtc = null;
        business.PageTokenIsValid = true;

        // The user token has done its job. It could enumerate every Page this seller administers,
        // so it does not outlive the one moment it was needed.
        await ClearHandshakesAsync(businessId, ct);

        await db.SaveChangesAsync(ct);

        // Best-effort on purpose: the Page is validly connected for publishing either way. Without
        // this call Meta simply never delivers comment/message events for it — a real gap, but not
        // one that should undo a connection that otherwise succeeded.
        if (!await webhookSubscriber.SubscribeAsync(chosen.Id, chosen.AccessToken, ct))
        {
            logger.LogWarning(
                "Business {BusinessId}'s Page {PageId} connected, but webhook subscription failed — "
                    + "comments and messages will not reach the inbox until this is retried.",
                businessId, chosen.Id);
        }
        else
        {
            db.MetaPermissionUsages.Add(new MetaPermissionUsage
            {
                BusinessId = businessId,
                Permission = "pages_manage_metadata",
                Endpoint = nameof(FacebookConnectService) + "." + nameof(ConnectPageAsync),
                OccurredAtUtc = clock.GetUtcNow(),
            });

            await db.SaveChangesAsync(ct);
        }

        logger.LogInformation(
            "Business {BusinessId} connected Facebook Page {PageId}.", businessId, chosen.Id);

        return Result<FacebookConnectionStatusResponse>.Success(ToStatus(business, null, now));
    }

    public async Task<Result<FacebookConnectionStatusResponse>> GetStatusAsync(
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.Unauthorized, "Not signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<FacebookConnectionStatusResponse>.Failure(
                ResultError.NotFound, "Business not found.");
        }

        var now = clock.GetUtcNow();

        var pending = await db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == businessId)
            // Newest first. Ordering on the key rather than a timestamp works because ids are
            // UUID v7, which sort in creation order — that time-ordering is the reason the project
            // uses v7 at all, and it saves reading a second column.
            .OrderByDescending(h => h.Id)
            .FirstOrDefaultAsync(ct);

        return Result<FacebookConnectionStatusResponse>.Success(ToStatus(business, pending, now));
    }

    public async Task<Result<FacebookWebhookStatusResponse>> GetWebhookStatusAsync(
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<FacebookWebhookStatusResponse>.Failure(ResultError.Unauthorized, "Not signed in.");
        }

        var business = await db.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<FacebookWebhookStatusResponse>.Failure(ResultError.NotFound, "Business not found.");
        }

        if (!business.IsFacebookConnected)
        {
            return Result<FacebookWebhookStatusResponse>.Success(
                new FacebookWebhookStatusResponse(
                    Connected: false, Reachable: false, SubscribedFields: [],
                    MessagesSubscribed: false, FeedSubscribed: false));
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken!);

        if (pageToken is null)
        {
            // Same corrupted-token case ResolvePendingTokenAsync guards against elsewhere — nothing
            // to recover here since this is a read-only check, not a flow to restart.
            return Result<FacebookWebhookStatusResponse>.Success(
                new FacebookWebhookStatusResponse(
                    Connected: true, Reachable: false, SubscribedFields: [],
                    MessagesSubscribed: false, FeedSubscribed: false));
        }

        var status = await webhookSubscriber.GetSubscriptionStatusAsync(
            business.FacebookPageId!, pageToken, ct);

        return Result<FacebookWebhookStatusResponse>.Success(
            new FacebookWebhookStatusResponse(
                Connected: true,
                status.Reachable,
                status.SubscribedFields,
                status.MessagesSubscribed,
                status.FeedSubscribed));
    }

    public async Task<Result<bool>> CancelAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<bool>.Failure(ResultError.Unauthorized, "Not signed in.");
        }

        await ClearHandshakesAsync(businessId, ct);
        await db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> DisconnectAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<bool>.Failure(ResultError.Unauthorized, "Not signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<bool>.Failure(ResultError.NotFound, "Business not found.");
        }

        business.ClearFacebookConnection();

        await ClearHandshakesAsync(businessId, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Business {BusinessId} disconnected its Facebook Page.", businessId);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Loads the pending handshake and decrypts its user token, or explains why it cannot. Every
    /// failure clears the handshake, so a stuck flow always resolves to "start again" rather than
    /// leaving a credential lying about.
    /// </summary>
    private async Task<(FacebookConnectHandshake? Handshake, string? Token, ResultFailure? Failure)>
        ResolvePendingTokenAsync(Guid businessId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        var handshake = await db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == businessId && h.EncryptedUserAccessToken != null)
            // Newest first. Ordering on the key rather than a timestamp works because ids are
            // UUID v7, which sort in creation order — that time-ordering is the reason the project
            // uses v7 at all, and it saves reading a second column.
            .OrderByDescending(h => h.Id)
            .FirstOrDefaultAsync(ct);

        if (handshake is null)
        {
            return (null, null, new ResultFailure(
                ResultError.Validation,
                "There is no Facebook sign-in in progress. Start connecting first."));
        }

        if (!handshake.CanListPages(now))
        {
            await ClearHandshakesAsync(businessId, ct);
            await db.SaveChangesAsync(ct);

            return (null, null, new ResultFailure(
                ResultError.Validation,
                "The Facebook sign-in expired. Start connecting again."));
        }

        var token = tokenProtector.Unprotect(handshake.EncryptedUserAccessToken!);

        if (token is null)
        {
            // A rotated key ring or a corrupted row. Nothing to recover; ask for a fresh sign-in.
            await ClearHandshakesAsync(businessId, ct);
            await db.SaveChangesAsync(ct);

            return (null, null, new ResultFailure(
                ResultError.Validation,
                "The Facebook sign-in could not be read. Start connecting again."));
        }

        return (handshake, token, null);
    }

    private async Task<string?> ReadHandshakeUserIdAsync(Guid businessId, CancellationToken ct) =>
        await db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == businessId && h.FacebookUserId != null)
            // Newest first. Ordering on the key rather than a timestamp works because ids are
            // UUID v7, which sort in creation order — that time-ordering is the reason the project
            // uses v7 at all, and it saves reading a second column.
            .OrderByDescending(h => h.Id)
            .Select(h => h.FacebookUserId)
            .FirstOrDefaultAsync(ct);

    private async Task ClearHandshakesAsync(Guid businessId, CancellationToken ct)
    {
        var existing = await db.FacebookConnectHandshakes
            .Where(h => h.BusinessId == businessId)
            .ToListAsync(ct);

        db.FacebookConnectHandshakes.RemoveRange(existing);
    }

    private FacebookConnectionStatusResponse ToStatus(
        Business business,
        FacebookConnectHandshake? pending,
        DateTimeOffset now) =>
        new(
            business.IsFacebookConnected,
            business.FacebookPageId,
            business.FacebookPageName,
            business.PageTokenIsValid,
            business.PageConnectedAtUtc,
            pending is not null && pending.CanListPages(now),
            pending?.UserTokenExpiresAtUtc);

    /// <summary>
    /// Compares the nonce from the state against the one the browser sent back, in constant time.
    /// </summary>
    private static bool NonceMatchesCookie(Guid nonce, string? cookieValue)
    {
        if (string.IsNullOrWhiteSpace(cookieValue)
            || !Guid.TryParseExact(cookieValue, "N", out var fromCookie))
        {
            return false;
        }

        Span<byte> expected = stackalloc byte[16];
        Span<byte> actual = stackalloc byte[16];

        nonce.TryWriteBytes(expected);
        fromCookie.TryWriteBytes(actual);

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static string HashNonce(Guid nonce) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(nonce.ToString("N"))));

    /// <summary>Facebook Page ids are numeric strings. Rejects anything that plainly is not one.</summary>
    private static bool IsPlausiblePageId(string pageId) =>
        pageId.Length is > 0 and <= 64 && pageId.All(char.IsAsciiDigit);

    private record ResultFailure(ResultError Error, string Message);
}
