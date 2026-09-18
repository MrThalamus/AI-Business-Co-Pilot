namespace Dordam.Application.Modules.Usage.Dtos;

/// <summary>What this calendar month has cost against a metered AI feature, and the cap.</summary>
public class FeatureUsageResponse
{
    public int Used { get; set; }

    /// <summary>Null means unlimited — Pro tier, or any feature with no cap at all.</summary>
    public int? Limit { get; set; }
}

public class UsageSummaryResponse
{
    public string PlanTier { get; set; } = "Free";

    public FeatureUsageResponse MarketingGenerates { get; set; } = null!;

    public FeatureUsageResponse InboxDrafts { get; set; } = null!;

    public FeatureUsageResponse CommentClassifications { get; set; } = null!;
}
