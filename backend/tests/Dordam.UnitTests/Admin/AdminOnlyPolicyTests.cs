using System.Security.Claims;
using Dordam.Domain.Enums;

namespace Dordam.UnitTests.Admin;

/// <summary>
/// The <c>AdminOnly</c> policy is <c>RequireRole(UserRole.Admin.ToString())</c>, which ASP.NET
/// Core's <c>RolesAuthorizationRequirement</c> satisfies by calling
/// <see cref="ClaimsPrincipal.IsInRole"/> — this pins down that exact check without pulling in
/// the ASP.NET Core hosting stack, which this test project does not otherwise depend on. What
/// turns a failed check into 403 (authenticated) versus 401 (anonymous) is ASP.NET Core's own
/// authorization middleware, not app logic, so it is not re-verified here.
/// </summary>
public class AdminOnlyPolicyTests
{
    private const string AdminRole = "Admin"; // must match UserRole.Admin.ToString() exactly

    [Fact]
    public void UserRole_Admin_ToString_is_the_exact_role_string_the_policy_requires()
    {
        Assert.Equal(AdminRole, UserRole.Admin.ToString());
    }

    [Fact]
    public void A_principal_with_the_admin_role_claim_passes_the_role_check()
    {
        var principal = PrincipalWithRole(UserRole.Admin.ToString());

        Assert.True(principal.IsInRole(AdminRole));
    }

    [Fact]
    public void A_principal_with_the_owner_role_claim_fails_the_role_check()
    {
        var principal = PrincipalWithRole(UserRole.Owner.ToString());

        Assert.False(principal.IsInRole(AdminRole));
    }

    [Fact]
    public void An_anonymous_principal_with_no_claims_fails_the_role_check()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.False(principal.IsInRole(AdminRole));
    }

    private static ClaimsPrincipal PrincipalWithRole(string role) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, role)],
            authenticationType: "TestAuth"));
}
