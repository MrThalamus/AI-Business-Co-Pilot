using Dordam.Domain.Common;
using Dordam.Domain.Modules.Catalog;

namespace Dordam.Domain.Modules.Analytics;

/// <summary>
/// Rolled-up demand signal for one product, recalculated on a schedule rather than on every read.
/// This is what the growth view answers "which products are worth promoting, discounting or
/// dropping" from.
/// </summary>
public class ProductEngagementStat : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    /// <summary>One row per product.</summary>
    public Guid ProductId { get; set; }

    public Product Product { get; set; } = null!;

    // --- volume ---

    public int CommentInquiryCount { get; set; }

    public int DmInquiryCount { get; set; }

    public int NegotiationCount { get; set; }

    public int SaleCount { get; set; }

    // --- derived ---

    /// <summary>Sales divided by total inquiries: high interest with a low ratio means a problem.</summary>
    public decimal? InquiryToSaleRatio { get; set; }

    public decimal? AverageDiscountPercent { get; set; }

    /// <summary>Posted, no engagement, sitting unsold.</summary>
    public bool IsStale { get; set; }

    public DateTimeOffset? LastInquiryAtUtc { get; set; }

    public DateTimeOffset? LastSaleAtUtc { get; set; }

    public DateTimeOffset? LastCalculatedAtUtc { get; set; }
}
