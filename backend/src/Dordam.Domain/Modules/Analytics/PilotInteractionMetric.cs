using Dordam.Domain.Common;

namespace Dordam.Domain.Modules.Analytics;

/// <summary>
/// One AI-handled interaction, recorded for pilot performance reporting — distinct from
/// <see cref="ProductEngagementStat"/> and the rest of Growth Analytics, which is customer-facing
/// and product-scoped. This is internal-only evidence of how the AI itself is performing:
/// how confident its classifications are, how fast it responds, and how negotiations resolve.
///
/// Append-only, same as <see cref="Conversations.AutoSentMessageLog"/> and
/// <see cref="Integrations.MetaPermissionUsage"/> — a row is written once, at the moment an
/// interaction happens, and never edited afterward.
/// </summary>
public class PilotInteractionMetric : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    /// <summary><c>comment</c> or <c>dm</c>.</summary>
    public string Channel { get; set; } = null!;

    /// <summary>
    /// The classifier/drafter's own 0-1 confidence for this turn. Null for a row that only
    /// records an owner's later negotiation decision (<see cref="NegotiationOutcome"/>), which
    /// has no AI confidence of its own.
    /// </summary>
    public double? ConfidenceScore { get; set; }

    /// <summary>
    /// Wall-clock time from the customer's message/comment (Meta's own timestamp, not our
    /// ingestion time) to the AI producing its response. Null for the same reason as
    /// <see cref="ConfidenceScore"/> — an owner's approve/reject decision is not an AI response.
    /// </summary>
    public int? ResponseLatencyMs { get; set; }

    /// <summary>
    /// <c>accepted</c>, <c>escalated</c>, or <c>rejected</c> — null for every non-negotiation
    /// interaction, which is most of them.
    /// </summary>
    public string? NegotiationOutcome { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }
}
