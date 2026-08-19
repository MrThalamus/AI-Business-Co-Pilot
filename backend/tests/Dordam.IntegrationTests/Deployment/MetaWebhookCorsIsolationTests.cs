using System.Reflection;
using Dordam.Api.Webhooks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;

namespace Dordam.IntegrationTests.Deployment;

/// <summary>
/// Narrowing CORS to the deployed frontend must not be able to break webhook delivery.
///
/// It cannot, because CORS is a browser protocol: the middleware only engages for a request that
/// carries an Origin header, and Facebook's server-to-server delivery carries none. That is a
/// framework guarantee rather than something this repo can assert directly — what this repo can
/// assert is that nobody has since attached a CORS policy to these endpoints, which is the one
/// local change that would make the guarantee stop holding.
///
/// The webhook's actual protection is the X-Hub-Signature-256 check, covered by
/// MetaWebhookSignatureVerifierTests.
/// </summary>
public class MetaWebhookCorsIsolationTests
{
    private static readonly Type Controller = typeof(MetaWebhookController);

    private static IEnumerable<MethodInfo> Endpoints => Controller
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void WebhookController_CarriesNoCorsPolicy()
    {
        Assert.Null(Controller.GetCustomAttribute<EnableCorsAttribute>());
    }

    [Fact]
    public void WebhookEndpoints_CarryNoCorsPolicy()
    {
        Assert.DoesNotContain(Endpoints, m => m.GetCustomAttribute<EnableCorsAttribute>() is not null);
    }

    [Fact]
    public void WebhookController_StaysAnonymous()
    {
        // Meta calls this with no bearer token; requiring one would silently drop every event.
        Assert.NotNull(Controller.GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
