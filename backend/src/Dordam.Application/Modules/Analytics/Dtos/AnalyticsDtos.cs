using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Analytics.Dtos;

/// <summary>
/// One product's growth snapshot — the "inquiry-to-sale ratio per product" and "stale inventory"
/// bullets from the concept note. <see cref="SaleCount"/> is a proxy, not a real order count — see
/// AnalyticsService's class doc for why, and treat it as a foundation rather than ground truth.
/// </summary>
public class ProductGrowthResponse
{
    public Guid ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public decimal Price { get; set; }

    public StockStatus StockStatus { get; set; }

    public int CommentInquiryCount { get; set; }

    public int DmInquiryCount { get; set; }

    public int TotalInquiryCount { get; set; }

    public int NegotiationCount { get; set; }

    /// <summary>Negotiations that closed agreed (within bounds or owner-approved) — the sale proxy.</summary>
    public int SaleCount { get; set; }

    /// <summary>Null when there have been no inquiries yet — nothing to divide by.</summary>
    public decimal? InquiryToSaleRatio { get; set; }

    /// <summary>Average percent off list price across agreed negotiations. Null with no agreed deals.</summary>
    public decimal? AverageDiscountPercent { get; set; }

    /// <summary>Published, past the staleness window, with zero inquiries and zero sales.</summary>
    public bool IsStale { get; set; }

    public DateTimeOffset? LastInquiryAtUtc { get; set; }

    public DateTimeOffset? LastSaleAtUtc { get; set; }

    public DateTimeOffset? LastCalculatedAtUtc { get; set; }
}

/// <summary>Businesswide rollup for the growth-analytics screen — one place for patterns and trends.</summary>
public class GrowthSummaryResponse
{
    public int TotalProducts { get; set; }

    public int StaleProductCount { get; set; }

    public int TotalCommentInquiries { get; set; }

    public int TotalDmInquiries { get; set; }

    public int CommentInquiriesLast7Days { get; set; }

    public int DmInquiriesLast7Days { get; set; }

    public int TotalNegotiations { get; set; }

    public int NegotiationsAgreedCount { get; set; }

    public int NegotiationsEscalatedCount { get; set; }

    public int NegotiationsLast7Days { get; set; }

    /// <summary>
    /// Negotiations opened since UTC midnight — a calendar-day count, not a rolling 24 hours, and
    /// in UTC specifically since <see cref="Dordam.Domain.Modules.Businesses.Business"/> carries no
    /// per-seller timezone yet. Computed from the same tenant-filtered query as every other count
    /// on this response, so it can never drift out of sync with them by construction.
    /// </summary>
    public int NegotiationsToday { get; set; }

    /// <summary>Average discount percent across every agreed negotiation, businesswide. Null with none.</summary>
    public decimal? AverageDiscountPercent { get; set; }

    public IReadOnlyList<StaleProductSummary> StaleProducts { get; set; } = [];

    public IReadOnlyList<NegotiatedProductSummary> TopNegotiatedProducts { get; set; } = [];

    public DateTimeOffset GeneratedAtUtc { get; set; }
}

public class StaleProductSummary
{
    public Guid ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public decimal Price { get; set; }

    public DateTimeOffset FirstPublishedAtUtc { get; set; }
}

public class NegotiatedProductSummary
{
    public Guid ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public int NegotiationCount { get; set; }

    public decimal? AverageDiscountPercent { get; set; }
}
