using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Auth.Dtos;
using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Auth.Services;

/// <summary>
/// Registration and sign-in for the business owner. This is the only place a token is minted, and
/// the token's <c>business_id</c> claim is what every later query is scoped by.
/// </summary>
public class AuthService(
    IDordamDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService tokenService,
    ITenantProvider tenant) : IAuthService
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

            // Bargaining is available, but no product bargains until the owner sets a floor on it.
            NegotiationEnabled = true,

            // Auto-send stays off until an owner turns it on: while the co-pilot is being tested
            // against a real page, everything is suggest-only.
            CommentAutoReplyEnabled = false,
            DmAutoReplyEnabled = false,
        };

        db.Businesses.Add(business);
        await db.SaveChangesAsync(ct);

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
        if (business is null || !passwordHasher.Verify(request.Password, business.PasswordHash))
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
        NegotiationEnabled = business.NegotiationEnabled,
        CommentAutoReplyEnabled = business.CommentAutoReplyEnabled,
        DmAutoReplyEnabled = business.DmAutoReplyEnabled,
        DmAutoReplyConfidenceThreshold = business.DmAutoReplyConfidenceThreshold,
        FacebookConnected = business.FacebookPageId is not null && business.PageTokenIsValid,
        FacebookPageName = business.FacebookPageName,
        StyleCalibrated = business.StyleCalibratedAtUtc is not null,
        PreferredLanguage = business.PreferredLanguage,
        Role = business.Role.ToString(),
    };

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
