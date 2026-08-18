namespace Dordam.Application.Modules.Admin.Dtos;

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
}

/// <summary>One business with per-module activity counts broken out, for the admin detail view.</summary>
public class AdminBusinessDetailResponse : AdminBusinessSummaryResponse
{
    public int TotalCommentsCount { get; set; }

    public int NegotiationCount { get; set; }

    public int RestockNotificationsSentCount { get; set; }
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
