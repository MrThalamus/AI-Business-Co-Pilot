namespace Dordam.Domain.Common;

/// <summary>
/// Marks a row as belonging to exactly one business. Every entity carrying this interface is
/// filtered by <c>BusinessId</c> through a global query filter, so one seller's data can never
/// be returned to another.
/// </summary>
public interface ITenantOwned
{
    Guid BusinessId { get; set; }
}
