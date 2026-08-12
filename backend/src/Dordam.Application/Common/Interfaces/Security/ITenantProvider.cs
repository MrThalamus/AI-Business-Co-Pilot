namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>
/// Resolves which business the current request belongs to. The DbContext filters every
/// tenant-owned entity on this, so an unresolved tenant returns nothing rather than everything.
/// </summary>
public interface ITenantProvider
{
    /// <summary>The signed-in business, or null outside an authenticated request.</summary>
    Guid? BusinessId { get; }
}
