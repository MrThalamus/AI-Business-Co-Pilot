using System.ComponentModel.DataAnnotations;

namespace Dordam.Application.Modules.Auth.Dtos;

/// <summary>Creates the business and its owner account in one step.</summary>
public class RegisterRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string Email { get; set; } = null!;

    [Required]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [MaxLength(128)]
    public string Password { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string OwnerName { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string BusinessName { get; set; } = null!;

    [Phone]
    [MaxLength(32)]
    public string? PhoneNumber { get; set; }
}

public class LoginRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string Email { get; set; } = null!;

    [Required]
    [MaxLength(128)]
    public string Password { get; set; } = null!;
}

/// <summary>
/// The one thing the frontend sends after Google Identity Services signs the owner in client-side
/// — this app never sees a Google password or session, only the ID token it verifies itself.
/// </summary>
public class GoogleSignInRequest
{
    [Required]
    public string IdToken { get; set; } = null!;
}

/// <summary>The token from the link in a verification email.</summary>
public class VerifyEmailRequest
{
    [Required]
    public string Token { get; set; } = null!;
}

/// <summary>Confirms which address just got verified, so the frontend can say so by name.</summary>
public record VerifyEmailResponse(string Email);

/// <summary>Asks for a fresh verification link — the register form's email, not a signed-in call.</summary>
public class ResendVerificationEmailRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string Email { get; set; } = null!;
}

/// <summary>
/// The same message whether the email exists, is already verified, or genuinely just got a new
/// link — see AuthService.ResendVerificationEmailAsync's own doc for why.
/// </summary>
public record ResendVerificationEmailResponse(string Message);

/// <summary>What the frontend stores after a successful register or login.</summary>
public class AuthResponse
{
    public string AccessToken { get; set; } = null!;

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public BusinessProfileResponse Business { get; set; } = null!;
}

/// <summary>
/// The signed-in business as the frontend may see it. Note what is absent: the password hash and
/// the Page access token never leave the backend.
/// </summary>
public class BusinessProfileResponse
{
    public Guid Id { get; set; }

    public string Email { get; set; } = null!;

    public string OwnerName { get; set; } = null!;

    public string BusinessName { get; set; } = null!;

    public string? PhoneNumber { get; set; }

    /// <summary>
    /// True once Google has vouched for this email, or the account has completed its own
    /// email/password verification. Google-linked accounts are always true from the moment they
    /// first sign in — see Business.GoogleId's doc.
    /// </summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>True once a password has been set on this account — false for a Google-only sign-up.</summary>
    public bool HasPassword { get; set; }

    public bool NegotiationEnabled { get; set; }

    public bool CommentAutoReplyEnabled { get; set; }

    public bool DmAutoReplyEnabled { get; set; }

    /// <summary>0-1 — the confidence a DM draft must clear to auto-send when the switch above is on.</summary>
    public double DmAutoReplyConfidenceThreshold { get; set; }

    /// <summary>True once a Facebook Page is connected and its token still works.</summary>
    public bool FacebookConnected { get; set; }

    public string? FacebookPageName { get; set; }

    public bool StyleCalibrated { get; set; }

    /// <summary>bangla, banglish, or english. The default register for every AI generation point.</summary>
    public string PreferredLanguage { get; set; } = "banglish";

    /// <summary>"Owner" or "Admin" — lets the frontend route a platform admin to its own area.</summary>
    public string Role { get; set; } = "Owner";

    /// <summary>"Free" or "Pro" — lets the frontend show upgrade prompts without a round trip.</summary>
    public string PlanTier { get; set; } = "Free";
}

/// <summary>Updates the owner's default language for AI generation.</summary>
public class UpdatePreferredLanguageRequest
{
    [Required]
    [RegularExpression("^(bangla|banglish|english)$")]
    public string PreferredLanguage { get; set; } = null!;
}

/// <summary>
/// Turns DM auto-send on/off and sets the confidence bar it has to clear. Both fields together,
/// not two separate endpoints — a bar with no switch or a switch with a stale bar are both states
/// nobody should be able to save.
/// </summary>
public class UpdateDmAutoReplySettingsRequest
{
    [Required]
    public bool Enabled { get; set; }

    [Range(0.0, 1.0, ErrorMessage = "Confidence threshold must be between 0 and 1.")]
    public double ConfidenceThreshold { get; set; } = 0.95;
}
