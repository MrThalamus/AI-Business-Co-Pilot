using Dordam.Domain.Modules.Businesses;

namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>Issues the access token that carries the tenant claim.</summary>
public interface IJwtTokenService
{
    /// <summary>
    /// Mints a token for the signed-in business. The <c>business_id</c> claim it carries is the
    /// only thing that scopes queries, so nothing else may be treated as the tenant.
    /// </summary>
    AccessToken Issue(Business business);
}

/// <param name="Token">The signed JWT.</param>
/// <param name="ExpiresAtUtc">When it stops being accepted.</param>
public record AccessToken(string Token, DateTimeOffset ExpiresAtUtc);
