using System.Security.Claims;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Identity.Jwt;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Identity;

/// <summary>
/// Pins down that the role claim actually lands in the token — <see cref="AuthenticationExtensions"/>
/// wires the <c>AdminOnly</c> policy to <c>ClaimTypes.Role</c>, so a mismatch here would make every
/// admin request 403 no matter how correctly the business row is seeded.
/// </summary>
public class JwtTokenServiceRoleTests
{
    private readonly JwtTokenService _service = new(Options.Create(new JwtOptions
    {
        Issuer = "dordam-api",
        Audience = "dordam-app",
        SigningKey = "unit-test-signing-key-unit-test-signing-key",
    }));

    [Theory]
    [InlineData(UserRole.Owner)]
    [InlineData(UserRole.Admin)]
    public void Issue_carries_the_businesss_role_as_a_ClaimTypes_Role_claim(UserRole role)
    {
        var business = new Business
        {
            Email = "x@shop.com.bd", PasswordHash = "x",
            OwnerName = "Owner", BusinessName = "Shop", Role = role,
        };

        var token = _service.Issue(business);

        var jwt = new JsonWebToken(token.Token);
        var roleClaim = jwt.Claims.Single(c => c.Type == ClaimTypes.Role);

        Assert.Equal(role.ToString(), roleClaim.Value);
    }
}
