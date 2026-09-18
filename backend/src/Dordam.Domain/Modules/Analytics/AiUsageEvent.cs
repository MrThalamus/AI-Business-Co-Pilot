using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Analytics;

/// <summary>
/// One metered AI call — a Marketing caption/image generation, or an Inbox draft. Exists purely
/// to enforce Free tier's monthly caps honestly: those calls cost real money on remove.bg and
/// Gemini regardless of how many Posts or Conversations exist afterward, so the cap counts calls
/// actually made (including every regenerate), not rows that happen to carry a caption today.
/// Same append-only, minimal shape as <see cref="Integrations.MetaPermissionUsage"/>.
/// </summary>
public class AiUsageEvent : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    /// <summary><c>marketing_generate</c> or <c>inbox_draft</c> — see UsageLimits for the caps.</summary>
    public string Feature { get; set; } = null!;

    public DateTimeOffset OccurredAtUtc { get; set; }
}
