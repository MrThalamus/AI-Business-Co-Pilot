namespace Dordam.Api.Security;

public static class HttpContextTenantExtensions
{
    internal const string ResolvedTenantKey = "Dordam.ResolvedTenant";

    /// <summary>
    /// Sets the ambient tenant for the rest of this request — the one path
    /// <see cref="HttpContextTenantProvider"/> accepts besides a JWT claim. Callers must only ever
    /// pass a value that came from a database lookup on a signature-verified request; see the
    /// warning on <see cref="HttpContextTenantProvider"/> itself.
    /// </summary>
    public static void SetResolvedTenant(this HttpContext context, Guid businessId) =>
        context.Items[ResolvedTenantKey] = businessId;
}
