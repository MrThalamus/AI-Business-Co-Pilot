namespace Dordam.Application.Common.Security;

/// <summary>
/// Claim names the API issues and reads. Defined once: the token writer and the tenant resolver
/// disagreeing about this string would silently break tenant scoping.
/// </summary>
public static class DordamClaims
{
    /// <summary>Id of the signed-in business. The only accepted source of the tenant.</summary>
    public const string BusinessId = "business_id";
}
