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

    public bool NegotiationEnabled { get; set; }

    public bool CommentAutoReplyEnabled { get; set; }

    public bool DmAutoReplyEnabled { get; set; }

    /// <summary>True once a Facebook Page is connected and its token still works.</summary>
    public bool FacebookConnected { get; set; }

    public string? FacebookPageName { get; set; }

    public bool StyleCalibrated { get; set; }

    /// <summary>bangla, banglish, or english. The default register for every AI generation point.</summary>
    public string PreferredLanguage { get; set; } = "banglish";

    /// <summary>"Owner" or "Admin" — lets the frontend route a platform admin to its own area.</summary>
    public string Role { get; set; } = "Owner";
}

/// <summary>Updates the owner's default language for AI generation.</summary>
public class UpdatePreferredLanguageRequest
{
    [Required]
    [RegularExpression("^(bangla|banglish|english)$")]
    public string PreferredLanguage { get; set; } = null!;
}
