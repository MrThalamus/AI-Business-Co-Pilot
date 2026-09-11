using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Integrations;

/// <summary>
/// One Meta-initiated data deletion request, per <c>https://developers.facebook.com/docs/development/create-an-app/app-dashboard/data-deletion-callback</c>.
/// Unfiltered like <see cref="FacebookConnectHandshake"/> — this is written and later re-read by
/// an anonymous caller (Meta itself, or whoever it hands the status URL to), so there is no
/// resolved tenant to filter on for either half of the flow.
/// </summary>
public class DataDeletionRequest : BaseEntity
{
    /// <summary>
    /// Not the row's own <see cref="BaseEntity.Id"/> — a separate, unguessable token handed back
    /// to Meta and embedded in the status URL, so the status endpoint never has to accept a raw
    /// database id from an anonymous caller.
    /// </summary>
    public string ConfirmationCode { get; set; } = null!;

    /// <summary>The Facebook user id named in the signed request — never a Dordam identity.</summary>
    public string FacebookUserId { get; set; } = null!;

    /// <summary>Null when no business was ever connected under this Facebook user id.</summary>
    public Guid? BusinessId { get; set; }

    public DateTimeOffset RequestedAtUtc { get; set; }

    /// <summary>
    /// Set the moment the connection is cleared — this app has nothing queued or asynchronous
    /// about deletion, so a request is complete before this row is even first saved.
    /// </summary>
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
