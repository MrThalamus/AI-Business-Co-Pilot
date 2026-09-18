using System.Security.Cryptography;
using System.Text;
using Dordam.Application.Common.Interfaces.Notifications;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Auth.Services;

/// <summary>
/// Registration and sign-in for the business owner. This is the only place a token is minted, and
/// the token's <c>business_id</c> claim is what every later query is scoped by.
/// </summary>
public class AuthService(
    IDordamDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService tokenService,
    IGoogleTokenVerifier googleTokenVerifier,
    ITenantProvider tenant,
    IEmailSender emailSender,
    IEmailVerificationSettings verificationSettings,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<Result<AuthResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken ct = default)
    {
        var email = Normalize(request.Email);

        var alreadyTaken = await db.Businesses.AnyAsync(b => b.Email == email, ct);

        if (alreadyTaken)
        {
            return Result<AuthResponse>.Failure(
                ResultError.Conflict,
                "An account with this email already exists.");
        }

        var business = new Business
        {
            Email = email,
            PasswordHash = passwordHasher.Hash(request.Password),
            OwnerName = request.OwnerName.Trim(),
            BusinessName = request.BusinessName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
                ? null
                : request.PhoneNumber.Trim(),

            // Unverified until this address proves itself — unlike a Google sign-up, nobody else
            // has already done that checking on this app's behalf.
            IsEmailVerified = false,

            // Bargaining is available, but no product bargains until the owner sets a floor on it.
            NegotiationEnabled = true,

            // Auto-send stays off until an owner turns it on: while the co-pilot is being tested
            // against a real page, everything is suggest-only.
            CommentAutoReplyEnabled = false,
            DmAutoReplyEnabled = false,
        };

        db.Businesses.Add(business);
        await db.SaveChangesAsync(ct);

        // Best-effort: a Resend hiccup is not a reason to fail a signup that has already happened.
        // The owner keeps full access either way — see ResendVerificationEmailAsync's doc for how
        // they get another chance to receive this if it never arrives.
        await SendVerificationEmailAsync(business, clock.GetUtcNow(), ct);

        return Result<AuthResponse>.Success(BuildAuthResponse(business));
    }

    public async Task<Result<AuthResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default)
    {
        var email = Normalize(request.Email);

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Email == email, ct);

        // Same message either way: whether an email is registered is not something an anonymous
        // caller gets to probe for.
        if (business is null)
        {
            return Result<AuthResponse>.Failure(
                ResultError.Unauthorized,
                "Invalid email or password.");
        }

        // A Google-only account has no password to check against — worth naming explicitly rather
        // than folding into "invalid email or password", since there is nothing wrong with the
        // password the owner is about to keep guessing at.
        if (business.PasswordHash is null)
        {
            return Result<AuthResponse>.Failure(
                ResultError.Unauthorized,
                "This account signs in with Google. Use \"Continue with Google\" instead.");
        }

        if (!passwordHasher.Verify(request.Password, business.PasswordHash))
        {
            return Result<AuthResponse>.Failure(
                ResultError.Unauthorized,
                "Invalid email or password.");
        }

        if (!business.IsActive)
        {
            return Result<AuthResponse>.Failure(
                ResultError.Unauthorized,
                "This account is disabled.");
        }

        return Result<AuthResponse>.Success(BuildAuthResponse(business));
    }

    public async Task<Result<AuthResponse>> GoogleSignInAsync(
        GoogleSignInRequest request, CancellationToken ct = default)
    {
        var verification = await googleTokenVerifier.VerifyAsync(request.IdToken, ct);

        if (verification is null)
        {
            return Result<AuthResponse>.Failure(
                ResultError.Unauthorized, "That Google sign-in could not be verified.");
        }

        var email = Normalize(verification.Email);
        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Email == email, ct);

        if (business is null)
        {
            business = new Business
            {
                Email = email,
                PasswordHash = null,
                GoogleId = verification.GoogleId,

                // Google has already done this verification — there is nothing left for this app
                // to check, regardless of the email/password flow's own EmailConfirmedAtUtc gate.
                IsEmailVerified = verification.EmailVerified,

                OwnerName = string.IsNullOrWhiteSpace(verification.Name) ? email : verification.Name,

                // Google gives us a person, not a business — this is a starting placeholder the
                // owner can rename once account-profile editing exists, not a guess this app tries
                // hard to get right on the first sign-in.
                BusinessName = string.IsNullOrWhiteSpace(verification.Name)
                    ? email
                    : $"{verification.Name}'s Business",

                // Same defaults RegisterAsync uses — a Google sign-up is not a different product.
                NegotiationEnabled = true,
                CommentAutoReplyEnabled = false,
                DmAutoReplyEnabled = false,
            };

            db.Businesses.Add(business);
        }
        else
        {
            if (business.GoogleId is null)
            {
                // First time this existing email/password account has signed in with Google —
                // link it, rather than the alternative of refusing or creating a second business
                // with the same email, which HasIndex(Email).IsUnique() would reject anyway.
                business.GoogleId = verification.GoogleId;
            }
            else if (!string.Equals(business.GoogleId, verification.GoogleId, StringComparison.Ordinal))
            {
                // Should not happen — this business's email is already tied to a different Google
                // subject id than the one that just verified. Refusing rather than overwriting the
                // link is the only safe direction when identities disagree.
                return Result<AuthResponse>.Failure(
                    ResultError.Conflict, "This email is linked to a different Google account.");
            }

            // Confirmed a second time, by Google, is still confirmed — this only ever moves an
            // unverified email/password account to verified, never the reverse.
            if (verification.EmailVerified)
            {
                business.IsEmailVerified = true;
            }

            if (!business.IsActive)
            {
                return Result<AuthResponse>.Failure(
                    ResultError.Unauthorized, "This account is disabled.");
            }
        }

        await db.SaveChangesAsync(ct);

        return Result<AuthResponse>.Success(BuildAuthResponse(business));
    }

    public async Task<Result<VerifyEmailResponse>> VerifyEmailAsync(
        VerifyEmailRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var tokenHash = HashToken(request.Token);

        var token = await db.EmailVerificationTokens
            .Include(t => t.Business)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (token is null || !token.IsPending(now))
        {
            // NotFound, not Unauthorized: the frontend's API client treats any 401 as "this
            // session is invalid" and force-logs the caller out (see client.ts's handleErrorResponse).
            // A stale or already-used verification link is not a statement about whoever happens to
            // be signed in on this device right now, and must not sign them out.
            return Result<VerifyEmailResponse>.Failure(
                ResultError.NotFound, "This verification link is invalid or has expired.");
        }

        token.ConsumedAtUtc = now;
        token.Business.IsEmailVerified = true;

        await db.SaveChangesAsync(ct);

        return Result<VerifyEmailResponse>.Success(new VerifyEmailResponse(token.Business.Email));
    }

    /// <summary>
    /// Reports the same generic success regardless of whether the email exists, is already
    /// verified, or a Google-only account — the same "don't confirm or deny" instinct LoginAsync
    /// documents on its own invalid-credentials message. The one case that gets a different, honest
    /// answer is a cooldown still running: that is this app's own state, not information about the
    /// account, so there is nothing to protect by hiding it.
    /// </summary>
    public async Task<Result<ResendVerificationEmailResponse>> ResendVerificationEmailAsync(
        ResendVerificationEmailRequest request, CancellationToken ct = default)
    {
        var generic = Result<ResendVerificationEmailResponse>.Success(
            new ResendVerificationEmailResponse("If that email needs verifying, a new link is on its way."));

        var email = Normalize(request.Email);
        var now = clock.GetUtcNow();

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Email == email, ct);

        // Nothing to (re)send for an address with no account, an already-verified one, or a
        // Google-only one — the last two amount to the same thing, since Google-linked accounts are
        // always already verified (see Business.GoogleId's doc).
        if (business is null || business.IsEmailVerified)
        {
            return generic;
        }

        // Read back via ExpiresAtUtc rather than the inherited CreatedAtUtc: the latter is only
        // ever stamped by AuditingInterceptor, which — being wired up through AddDbContext — is not
        // present on the plain DbContextOptions this test suite builds its SQLite connections from.
        // ExpiresAtUtc is set directly by this class either way, in both places, so it is the one
        // timestamp on this entity that is reliably present regardless of how the DbContext was
        // constructed. Pulled into memory before comparing against `now` for the same reason as
        // AdminOverviewService.GetPilotMetricsSummaryAsync: SQLite cannot translate a DateTimeOffset
        // comparison in LINQ. The equality-only Where clause above and this one both still run in
        // SQL; only the "how long ago" arithmetic happens client-side.
        var expiries = await db.EmailVerificationTokens
            .Where(t => t.BusinessId == business.Id)
            .Select(t => t.ExpiresAtUtc)
            .ToListAsync(ct);

        if (expiries.Count > 0)
        {
            var lastSentAt = expiries.Max() - verificationSettings.TokenLifetime;
            var elapsedSinceLastSend = now - lastSentAt;

            if (elapsedSinceLastSend < verificationSettings.ResendCooldown)
            {
                var waitSeconds = (int)Math.Ceiling(
                    (verificationSettings.ResendCooldown - elapsedSinceLastSend).TotalSeconds);

                return Result<ResendVerificationEmailResponse>.Failure(
                    ResultError.TooManyRequests,
                    $"Please wait {waitSeconds}s before requesting another verification email.");
            }
        }

        await SendVerificationEmailAsync(business, now, ct);

        return generic;
    }

    /// <summary>
    /// Issues a fresh, single-use token and emails its link. Older tokens for this business are
    /// left in place rather than invalidated — a still-valid earlier link continuing to work is
    /// harmless (both verify the same one account), and keeping the rows is this app's usual
    /// append-only audit trail rather than something worth a cleanup pass.
    /// </summary>
    private async Task SendVerificationEmailAsync(Business business, DateTimeOffset now, CancellationToken ct)
    {
        var rawToken = RandomNumberGenerator.GetHexString(64);

        db.EmailVerificationTokens.Add(new EmailVerificationToken
        {
            BusinessId = business.Id,
            TokenHash = HashToken(rawToken),
            ExpiresAtUtc = now.Add(verificationSettings.TokenLifetime),
        });

        await db.SaveChangesAsync(ct);

        var link = $"{verificationSettings.FrontendBaseUrl}/verify-email?token={rawToken}";

        var html = $"""
            <p>Hi {System.Net.WebUtility.HtmlEncode(business.OwnerName)},</p>
            <p>Confirm this is your email address to finish setting up SalesPilot:</p>
            <p><a href="{link}">Verify your email</a></p>
            <p>This link expires in {verificationSettings.TokenLifetime.TotalHours:0} hours. If you
            did not create a SalesPilot account, you can ignore this email.</p>
            """;

        try
        {
            await emailSender.SendAsync(business.Email, "Verify your SalesPilot email", html, ct);
        }
        catch (Exception ex)
        {
            // IEmailSender implementations are documented not to throw, but this call sits on the
            // registration path — an unexpected exception here must not turn into a failed signup.
            logger.LogWarning(ex, "Sending a verification email to business {BusinessId} failed.", business.Id);
        }
    }

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<Result<BusinessProfileResponse>> GetCurrentAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        // A valid token for a business that no longer exists: treat as signed out, not as an error.
        if (business is null)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        return Result<BusinessProfileResponse>.Success(ToProfile(business));
    }

    public async Task<Result<BusinessProfileResponse>> UpdatePreferredLanguageAsync(
        UpdatePreferredLanguageRequest request, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        business.PreferredLanguage = request.PreferredLanguage;
        await db.SaveChangesAsync(ct);

        return Result<BusinessProfileResponse>.Success(ToProfile(business));
    }

    public async Task<Result<BusinessProfileResponse>> UpdateDmAutoReplySettingsAsync(
        UpdateDmAutoReplySettingsRequest request, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<BusinessProfileResponse>.Failure(
                ResultError.Unauthorized,
                "No business is signed in.");
        }

        business.DmAutoReplyEnabled = request.Enabled;
        business.DmAutoReplyConfidenceThreshold = request.ConfidenceThreshold;
        await db.SaveChangesAsync(ct);

        return Result<BusinessProfileResponse>.Success(ToProfile(business));
    }

    private AuthResponse BuildAuthResponse(Business business)
    {
        var token = tokenService.Issue(business);

        return new AuthResponse
        {
            AccessToken = token.Token,
            ExpiresAtUtc = token.ExpiresAtUtc,
            Business = ToProfile(business),
        };
    }

    private static BusinessProfileResponse ToProfile(Business business) => new()
    {
        Id = business.Id,
        Email = business.Email,
        OwnerName = business.OwnerName,
        BusinessName = business.BusinessName,
        PhoneNumber = business.PhoneNumber,
        IsEmailVerified = business.IsEmailVerified,
        HasPassword = business.PasswordHash is not null,
        NegotiationEnabled = business.NegotiationEnabled,
        CommentAutoReplyEnabled = business.CommentAutoReplyEnabled,
        DmAutoReplyEnabled = business.DmAutoReplyEnabled,
        DmAutoReplyConfidenceThreshold = business.DmAutoReplyConfidenceThreshold,
        FacebookConnected = business.FacebookPageId is not null && business.PageTokenIsValid,
        FacebookPageName = business.FacebookPageName,
        StyleCalibrated = business.StyleCalibratedAtUtc is not null,
        PreferredLanguage = business.PreferredLanguage,
        Role = business.Role.ToString(),
        PlanTier = business.PlanTier.ToString(),
    };

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
