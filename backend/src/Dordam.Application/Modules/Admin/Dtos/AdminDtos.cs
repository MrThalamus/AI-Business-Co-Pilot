namespace Dordam.Application.Modules.Admin.Dtos;

/// <summary>
/// One recorded exercise of a Meta permission — the App Review evidence trail. See
/// <see cref="Dordam.Domain.Modules.Integrations.MetaPermissionUsage"/> for what this is and is
/// deliberately not (never message content).
/// </summary>
public class MetaPermissionUsageResponse
{
    public Guid BusinessId { get; set; }

    public string Permission { get; set; } = null!;

    public string Endpoint { get; set; } = null!;

    public DateTimeOffset OccurredAtUtc { get; set; }
}

/// <summary>
/// Pilot performance for reporting purposes — never shown in the product, unlike Growth
/// Analytics. See <see cref="Dordam.Domain.Modules.Analytics.PilotInteractionMetric"/> for what
/// feeds this.
/// </summary>
public class PilotMetricsSummaryResponse
{
    public DateTimeOffset RangeStartUtc { get; set; }

    public DateTimeOffset RangeEndUtc { get; set; }

    public int TotalInteractions { get; set; }

    /// <summary>Null when nothing in range carried a confidence score.</summary>
    public double? AverageConfidence { get; set; }

    /// <summary>Null when nothing in range carried a latency — the owner-decision rows do not.</summary>
    public double? AverageResponseLatencyMs { get; set; }

    public int AcceptedNegotiationCount { get; set; }

    public int EscalatedNegotiationCount { get; set; }

    public int RejectedNegotiationCount { get; set; }
}

/// <summary>
/// One row in the platform admin's business list. Counts and status only — never an access
/// token, a password hash, or message content.
/// </summary>
public class AdminBusinessSummaryResponse
{
    public Guid Id { get; set; }

    public string BusinessName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public DateTimeOffset SignupAtUtc { get; set; }

    public bool FacebookConnected { get; set; }

    public string? FacebookPageName { get; set; }

    public int ProductCount { get; set; }

    public int ConversationCount { get; set; }

    /// <summary>Comments the co-pilot or the owner has actually answered — not merely received.</summary>
    public int CommentsHandledCount { get; set; }

    public DateTimeOffset LastActivityAtUtc { get; set; }

    /// <summary>"Free" or "Pro". See AdminOverviewService.SetPlanTierAsync for how this changes.</summary>
    public string PlanTier { get; set; } = "Free";

    public DateTimeOffset? PlanUpdatedAtUtc { get; set; }
}

/// <summary>One business with per-module activity counts broken out, for the admin detail view.</summary>
public class AdminBusinessDetailResponse : AdminBusinessSummaryResponse
{
    public int TotalCommentsCount { get; set; }

    public int NegotiationCount { get; set; }

    public int RestockNotificationsSentCount { get; set; }
}

/// <summary>
/// The manual grant, until a real payment gateway makes this automatic. Deliberately no
/// "reason" or "paymentReference" field yet — this is Stage 0, see AdminOverviewService's doc.
/// </summary>
public class SetPlanTierRequest
{
    /// <summary>"Free" or "Pro".</summary>
    public string PlanTier { get; set; } = "Free";
}

/// <summary>Platform-wide totals for the admin dashboard.</summary>
public class AdminPlatformStatsResponse
{
    public int RegisteredBusinessCount { get; set; }

    public int FacebookConnectedCount { get; set; }

    public int TotalConversationCount { get; set; }

    public int TotalCommentsHandledCount { get; set; }

    public int SignupsLast30DaysCount { get; set; }
}
