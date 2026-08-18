namespace Dordam.Application.Common.Security;

/// <summary>
/// Authorization policy names. Defined once so the policy registration and the controller
/// attribute that requires it cannot drift apart.
/// </summary>
public static class DordamPolicies
{
    /// <summary>Platform staff only — see <see cref="Dordam.Domain.Enums.UserRole.Admin"/>.</summary>
    public const string AdminOnly = "AdminOnly";
}
