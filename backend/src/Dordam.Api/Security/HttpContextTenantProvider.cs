using System.Security.Claims;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Security;

namespace Dordam.Api.Security;

/// <summary>
/// Reads the current business from the validated JWT. Nothing else may set the tenant — it is
/// never taken from a route value, query string or header, which is what stops one seller from
/// asking for another seller's data.
/// </summary>
public class HttpContextTenantProvider(IHttpContextAccessor accessor) : ITenantProvider
{
    public Guid? BusinessId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirstValue(DordamClaims.BusinessId);

            return Guid.TryParse(value, out var businessId) ? businessId : null;
        }
    }
}
