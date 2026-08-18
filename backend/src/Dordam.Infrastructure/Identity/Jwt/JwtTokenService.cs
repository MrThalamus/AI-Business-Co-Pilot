using System.Security.Claims;
using System.Text;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Security;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dordam.Infrastructure.Identity.Jwt;

public class JwtTokenService(IOptions<JwtOptions> options) : IJwtTokenService
{
    private readonly JwtOptions _options = options.Value;

    public AccessToken Issue(Business business)
    {
        var issuedAt = DateTimeOffset.UtcNow;
        var expiresAt = issuedAt.AddMinutes(_options.AccessTokenLifetimeMinutes);

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        // Deliberately thin: an id, who it is, and nothing about the Facebook connection or any
        // other state that changes without the token changing with it.
        var claims = new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, business.Id.ToString()),
            new Claim(DordamClaims.BusinessId, business.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, business.Email),
            new Claim(ClaimTypes.Role, business.Role.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
        ]);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = claims,
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = credentials,
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);

        return new AccessToken(token, expiresAt);
    }
}
