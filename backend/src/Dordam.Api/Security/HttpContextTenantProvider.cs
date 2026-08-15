using System.Security.Claims;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Security;

namespace Dordam.Api.Security;

/// <summary>
/// Reads the current business from the validated JWT — with one deliberate exception.
///
/// Nothing else may set the tenant from a route value, query string or header, which is what
/// stops one seller from asking for another seller's data. The one exception is the Meta webhook
/// path: it carries no JWT at all, because Facebook calls it directly. There, and only there,
/// <see cref="HttpContextTenantExtensions.SetResolvedTenant"/> lets the webhook controller supply
/// a business id it already looked up from a database query keyed on a Page id — and only after
/// the request has proven it was signed with the app secret. The value never comes from anything
/// an anonymous caller put in that same request; it comes from a lookup the signature check has
/// to pass before it is reachable at all.
/// </summary>
public class HttpContextTenantProvider(IHttpContextAccessor accessor) : ITenantProvider
{
    public Guid? BusinessId
    {
        get
        {
            var context = accessor.HttpContext;

            if (context is not null
                && context.Items.TryGetValue(HttpContextTenantExtensions.ResolvedTenantKey, out var resolved)
                && resolved is Guid resolvedBusinessId)
            {
                return resolvedBusinessId;
            }

            var value = context?.User.FindFirstValue(DordamClaims.BusinessId);

            return Guid.TryParse(value, out var businessId) ? businessId : null;
        }
    }
}
