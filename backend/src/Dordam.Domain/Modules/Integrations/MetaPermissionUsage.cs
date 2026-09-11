using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Integrations;

/// <summary>
/// One exercise of a granted Meta permission — evidence App Review can be shown that a requested
/// scope is actually used in production, not just requested. Deliberately minimal: which
/// permission, where it was used, when, for which tenant. Nothing about message content, which
/// this is not for and should never accumulate.
/// </summary>
public class MetaPermissionUsage : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    /// <summary>The Meta scope name, e.g. <c>pages_messaging</c>, <c>pages_manage_engagement</c>.</summary>
    public string Permission { get; set; } = null!;

    /// <summary>Which code path exercised it, e.g. <c>InboxService.SendReplyAsync</c>.</summary>
    public string Endpoint { get; set; } = null!;

    public DateTimeOffset OccurredAtUtc { get; set; }
}
