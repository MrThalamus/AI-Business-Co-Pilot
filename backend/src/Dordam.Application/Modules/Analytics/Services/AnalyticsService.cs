using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Analytics.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Analytics.Services;

/// <summary>
/// Business Growth Analytics — module 5 of the concept note. Every number here is computed by
/// plain aggregation over what the other five modules already record; nothing is an AI call and
/// nothing is a forecast, matching the concept note's own instruction to keep v1 rule-based.
///
/// <b>"Sale" is a proxy, not ground truth.</b> There is no Orders module in this codebase (Phase 4
/// deliberately deferred it), so the only concrete "a deal actually closed" signal anywhere in the
/// schema is a <see cref="Negotiation"/> reaching <see cref="NegotiationStatus.AgreedWithinBounds"/>
/// or <see cref="NegotiationStatus.OwnerApproved"/>. <see cref="ProductGrowthResponse.SaleCount"/>
/// counts exactly that. A product that sells at list price with no negotiation at all — the common
/// case for a business with negotiation switched off — will always show 0 sales here. This is an
/// honest limitation of a foundation, stated in the same spirit as the concept note's own "Known
/// Risks" section, not a bug to file: reliable sale tracking needs an Orders module this build
/// does not have.
///
/// <b>Computed live, cached as a side effect.</b> Every public method here recomputes fresh from
/// the raw tables — a small seller's catalog and message volume make that cheap — and upserts the
/// result into <see cref="ProductEngagementStat"/> as it goes, which is what actually gives that
/// long-empty scaffold table its first writer. There is no separate scheduled recalculation job:
/// a GET always returns current numbers, and the persisted row is a readable cache of the last
/// computation rather than a value anything else depends on being fresh.
/// </summary>
public class AnalyticsService(IDordamDbContext db, ITenantProvider tenant) : IAnalyticsService
{
    private const int MaxPageSize = 100;

    /// <summary>Published with zero inquiries and zero sales for this long counts as stale.</summary>
    private const int StaleAfterDays = 14;

    private const int TrendWindowDays = 7;

    private const int SummaryTopListSize = 10;

    private static readonly NegotiationStatus[] AgreedStatuses =
        [NegotiationStatus.AgreedWithinBounds, NegotiationStatus.OwnerApproved];

    public async Task<Result<PagedResult<ProductGrowthResponse>>> ListProductGrowthAsync(
        int page, int pageSize, bool? staleOnly, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<PagedResult<ProductGrowthResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<PagedResult<ProductGrowthResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        // The businesswide summary (GetSummaryAsync) stays free for everyone — this is the
        // per-product deep-dive on top of it, which is the part Free tier doesn't get.
        if (PlanGate.RequirePro<PagedResult<ProductGrowthResponse>>(business, "Per-product analytics")
            is { } gate)
        {
            return gate;
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var (stats, _) = await ComputeAsync(businessId, productIds: null, ct);

        var filtered = staleOnly is true ? stats.Values.Where(s => s.IsStale) : stats.Values;

        var ordered = filtered
            .OrderByDescending(s => s.TotalInquiryCount)
            .ThenByDescending(s => s.ProductId)
            .ToList();

        var pageItems = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return Result<PagedResult<ProductGrowthResponse>>.Success(new PagedResult<ProductGrowthResponse>
        {
            Items = pageItems,
            Page = page,
            PageSize = pageSize,
            TotalCount = ordered.Count,
        });
    }

    public async Task<Result<ProductGrowthResponse>> GetProductGrowthAsync(
        Guid productId, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ProductGrowthResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<ProductGrowthResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (PlanGate.RequirePro<ProductGrowthResponse>(business, "Per-product analytics") is { } gate)
        {
            return gate;
        }

        var exists = await db.Products.AsNoTracking().AnyAsync(p => p.Id == productId, ct);

        if (!exists)
        {
            return Result<ProductGrowthResponse>.Failure(ResultError.NotFound, "Product not found.");
        }

        var (stats, _) = await ComputeAsync(businessId, [productId], ct);

        return Result<ProductGrowthResponse>.Success(stats[productId]);
    }

    public async Task<Result<GrowthSummaryResponse>> GetSummaryAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<GrowthSummaryResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var (stats, firstPublished) = await ComputeAsync(businessId, productIds: null, ct);
        var products = stats.Values.ToList();

        var since = DateTimeOffset.UtcNow.AddDays(-TrendWindowDays);

        // Calendar-day boundary in UTC — see NegotiationsToday's doc comment for why UTC rather
        // than a seller-local day.
        var todayStartUtc = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);

        // Comment/inbox volume trends are businesswide activity, not limited to product-linked
        // rows — a comment or DM can arrive before the AI (or the owner) ever pins it to a
        // product, and the trend is meant to show overall load, not just catalog-attributed load.
        // Filtered/counted client-side, not via a >= predicate in the query: the SQLite provider
        // used in tests cannot translate DateTimeOffset comparisons either, same limitation as the
        // Max() aggregate worked around in ComputeAsync — row counts here stay small in practice.
        var commentDates = await db.Comments.Select(c => c.ReceivedAtUtc).ToListAsync(ct);
        var totalCommentInquiries = commentDates.Count;
        var commentInquiriesLast7Days = commentDates.Count(d => d >= since);

        var dmDates = await db.Conversations.Select(c => c.CreatedAtUtc).ToListAsync(ct);
        var totalDmInquiries = dmDates.Count;
        var dmInquiriesLast7Days = dmDates.Count(d => d >= since);

        var negotiations = await db.Negotiations
            .Select(n => new { n.Status, n.ListedPrice, n.AgreedPrice, n.CreatedAtUtc })
            .ToListAsync(ct);

        var agreed = negotiations.Where(n => AgreedStatuses.Contains(n.Status) && n.AgreedPrice.HasValue).ToList();

        var averageDiscountPercent = agreed.Count == 0
            ? (decimal?)null
            : Math.Round(
                agreed.Average(n => (n.ListedPrice - n.AgreedPrice!.Value) / n.ListedPrice * 100m), 2);

        var staleProducts = products
            .Where(s => s.IsStale)
            .OrderByDescending(s => firstPublished.GetValueOrDefault(s.ProductId))
            .Take(SummaryTopListSize)
            .Select(s => new StaleProductSummary
            {
                ProductId = s.ProductId,
                ProductName = s.ProductName,
                Price = s.Price,
                FirstPublishedAtUtc = firstPublished[s.ProductId],
            })
            .ToList();

        var topNegotiated = products
            .Where(s => s.NegotiationCount > 0)
            .OrderByDescending(s => s.NegotiationCount)
            .Take(SummaryTopListSize)
            .Select(s => new NegotiatedProductSummary
            {
                ProductId = s.ProductId,
                ProductName = s.ProductName,
                NegotiationCount = s.NegotiationCount,
                AverageDiscountPercent = s.AverageDiscountPercent,
            })
            .ToList();

        return Result<GrowthSummaryResponse>.Success(new GrowthSummaryResponse
        {
            TotalProducts = products.Count,
            StaleProductCount = products.Count(s => s.IsStale),
            TotalCommentInquiries = totalCommentInquiries,
            TotalDmInquiries = totalDmInquiries,
            CommentInquiriesLast7Days = commentInquiriesLast7Days,
            DmInquiriesLast7Days = dmInquiriesLast7Days,
            TotalNegotiations = negotiations.Count,
            NegotiationsAgreedCount = agreed.Count,
            NegotiationsEscalatedCount = negotiations.Count(n => n.Status == NegotiationStatus.EscalatedBelowFloor),
            NegotiationsLast7Days = negotiations.Count(n => n.CreatedAtUtc >= since),
            NegotiationsToday = negotiations.Count(n => n.CreatedAtUtc >= todayStartUtc),
            AverageDiscountPercent = averageDiscountPercent,
            StaleProducts = staleProducts,
            TopNegotiatedProducts = topNegotiated,
            GeneratedAtUtc = DateTimeOffset.UtcNow,
        });
    }

    /// <summary>
    /// The shared computation: per-product inquiry, negotiation, and staleness numbers, and the
    /// upsert into ProductEngagementStat as a side effect. <paramref name="productIds"/> null
    /// means "every product this business owns" (List/Summary); a specific list scopes it to just
    /// those products (Get) so a single-product lookup does not pull the whole catalog.
    /// </summary>
    private async Task<(Dictionary<Guid, ProductGrowthResponse> Stats, Dictionary<Guid, DateTimeOffset> FirstPublished)>
        ComputeAsync(Guid businessId, IReadOnlyList<Guid>? productIds, CancellationToken ct)
    {
        var productsQuery = db.Products.AsNoTracking().AsQueryable();

        if (productIds is not null)
        {
            productsQuery = productsQuery.Where(p => productIds.Contains(p.Id));
        }

        var products = await productsQuery
            .Select(p => new { p.Id, p.Name, p.Price, p.StockStatus })
            .ToListAsync(ct);

        if (products.Count == 0)
        {
            return ([], []);
        }

        var ids = products.Select(p => p.Id).ToList();

        // Grouped and aggregated client-side rather than via GroupBy+Max in the query: SQLite (used
        // in tests) cannot translate Max() over DateTimeOffset — the same limitation documented on
        // every other DateTimeOffset ordering in this codebase. Row counts here stay small (a
        // small seller's comment/DM volume), so pulling the raw rows is cheap.
        var commentRows = await db.Comments
            .Where(c => c.ProductId != null && ids.Contains(c.ProductId!.Value))
            .Select(c => new { ProductId = c.ProductId!.Value, c.ReceivedAtUtc })
            .ToListAsync(ct);

        var commentAgg = commentRows
            .GroupBy(c => c.ProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count(), LastAt = g.Max(c => c.ReceivedAtUtc) })
            .ToList();

        var dmRows = await db.Conversations
            .Where(c => c.ProductId != null && ids.Contains(c.ProductId!.Value))
            .Select(c => new { ProductId = c.ProductId!.Value, c.LastMessageAtUtc, c.CreatedAtUtc })
            .ToListAsync(ct);

        var dmAgg = dmRows
            .GroupBy(c => c.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Count = g.Count(),
                LastAt = g.Max(c => c.LastMessageAtUtc ?? c.CreatedAtUtc),
            })
            .ToList();

        var negotiations = await db.Negotiations
            .Where(n => ids.Contains(n.ProductId))
            .Select(n => new { n.ProductId, n.Status, n.ListedPrice, n.AgreedPrice, n.ClosedAtUtc })
            .ToListAsync(ct);

        var publishedPosts = await db.Posts
            .Where(p => p.ProductId != null && ids.Contains(p.ProductId!.Value)
                && p.Status == PostStatus.Published && p.PublishedAtUtc != null)
            .Select(p => new { ProductId = p.ProductId!.Value, p.PublishedAtUtc })
            .ToListAsync(ct);

        var commentByProduct = commentAgg.ToDictionary(a => a.ProductId);
        var dmByProduct = dmAgg.ToDictionary(a => a.ProductId);
        var negotiationsByProduct = negotiations.ToLookup(n => n.ProductId);

        var firstPublishedByProduct = publishedPosts
            .GroupBy(p => p.ProductId)
            .ToDictionary(g => g.Key, g => g.Min(p => p.PublishedAtUtc!.Value));

        var staleCutoff = DateTimeOffset.UtcNow.AddDays(-StaleAfterDays);

        var existingStats = await db.ProductEngagementStats
            .Where(s => ids.Contains(s.ProductId))
            .ToListAsync(ct);

        var existingByProduct = existingStats.ToDictionary(s => s.ProductId);

        var now = DateTimeOffset.UtcNow;
        var results = new Dictionary<Guid, ProductGrowthResponse>();

        foreach (var product in products)
        {
            commentByProduct.TryGetValue(product.Id, out var commentStats);
            dmByProduct.TryGetValue(product.Id, out var dmStats);

            var productNegotiations = negotiationsByProduct[product.Id].ToList();
            var agreed = productNegotiations
                .Where(n => AgreedStatuses.Contains(n.Status) && n.AgreedPrice.HasValue)
                .ToList();

            var commentCount = commentStats?.Count ?? 0;
            var dmCount = dmStats?.Count ?? 0;
            var totalInquiries = commentCount + dmCount;
            var saleCount = agreed.Count;

            var inquiryToSaleRatio = totalInquiries == 0
                ? (decimal?)null
                : Math.Round((decimal)saleCount / totalInquiries, 4);

            var averageDiscountPercent = agreed.Count == 0
                ? (decimal?)null
                : Math.Round(
                    agreed.Average(n => (n.ListedPrice - n.AgreedPrice!.Value) / n.ListedPrice * 100m), 2);

            DateTimeOffset? lastInquiryAtUtc = commentStats?.LastAt;

            if (dmStats is not null && (lastInquiryAtUtc is null || dmStats.LastAt > lastInquiryAtUtc))
            {
                lastInquiryAtUtc = dmStats.LastAt;
            }

            var closedDates = agreed.Where(n => n.ClosedAtUtc.HasValue).Select(n => n.ClosedAtUtc!.Value).ToList();
            DateTimeOffset? lastSaleAtUtc = closedDates.Count == 0 ? null : closedDates.Max();

            var hasFirstPublished = firstPublishedByProduct.TryGetValue(product.Id, out var firstPublishedAtUtc);

            var isStale = hasFirstPublished
                && firstPublishedAtUtc <= staleCutoff
                && totalInquiries == 0
                && saleCount == 0;

            var response = new ProductGrowthResponse
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Price = product.Price,
                StockStatus = product.StockStatus,
                CommentInquiryCount = commentCount,
                DmInquiryCount = dmCount,
                TotalInquiryCount = totalInquiries,
                NegotiationCount = productNegotiations.Count,
                SaleCount = saleCount,
                InquiryToSaleRatio = inquiryToSaleRatio,
                AverageDiscountPercent = averageDiscountPercent,
                IsStale = isStale,
                LastInquiryAtUtc = lastInquiryAtUtc,
                LastSaleAtUtc = lastSaleAtUtc,
                LastCalculatedAtUtc = now,
            };

            results[product.Id] = response;

            if (!existingByProduct.TryGetValue(product.Id, out var stat))
            {
                stat = new ProductEngagementStat { BusinessId = businessId, ProductId = product.Id };
                db.ProductEngagementStats.Add(stat);
            }

            stat.CommentInquiryCount = commentCount;
            stat.DmInquiryCount = dmCount;
            stat.NegotiationCount = productNegotiations.Count;
            stat.SaleCount = saleCount;
            stat.InquiryToSaleRatio = inquiryToSaleRatio;
            stat.AverageDiscountPercent = averageDiscountPercent;
            stat.IsStale = isStale;
            stat.LastInquiryAtUtc = lastInquiryAtUtc;
            stat.LastSaleAtUtc = lastSaleAtUtc;
            stat.LastCalculatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);

        return (results, firstPublishedByProduct);
    }
}
