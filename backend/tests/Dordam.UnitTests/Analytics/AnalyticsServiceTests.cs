using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Analytics.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Marketing;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Analytics;

/// <summary>
/// AnalyticsService against an in-memory SQLite DbContext. Pins down the rule-based math this
/// module exists for: staleness only fires once a published post has sat with zero inquiries and
/// zero sales past the window; "sale" is strictly an agreed negotiation, never an escalated or
/// still-open one; and the businesswide trend window correctly separates recent from old activity.
///
/// AuditingInterceptor (which normally stamps BaseEntity.CreatedAtUtc) is wired up only through
/// Infrastructure's DI-based AddDbContext, so it never runs against a test-built DbContextOptions
/// — seed helpers that need a specific CreatedAtUtc for trend-window tests set it explicitly.
/// </summary>
public class AnalyticsServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;

    public AnalyticsServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(BusinessA));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = BusinessA, Email = "a@shop.com.bd", PasswordHash = "x",
                OwnerName = "Owner A", BusinessName = "Shop A", PlanTier = PlanTier.Pro,
            },
            new Business
            {
                Id = BusinessB, Email = "b@shop.com.bd", PasswordHash = "x",
                OwnerName = "Owner B", BusinessName = "Shop B", PlanTier = PlanTier.Pro,
            });

        _db.SaveChanges();
    }

    private AnalyticsService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new AnalyticsService(db, new FixedTenant(tenantId));
    }

    private async Task<Product> SeedProductAsync(Guid businessId, decimal price = 1000m)
    {
        var product = new Product { BusinessId = businessId, Name = "Jamdani Saree", Price = price };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        return product;
    }

    private async Task SeedPublishedPostAsync(Guid businessId, Guid productId, DateTimeOffset publishedAtUtc)
    {
        _db.Posts.Add(new Post
        {
            BusinessId = businessId,
            ProductId = productId,
            RawImageUrl = "/uploads/x/raw.png",
            Status = PostStatus.Published,
            Platform = SocialPlatform.Facebook,
            PublishedAtUtc = publishedAtUtc,
        });

        await _db.SaveChangesAsync();
    }

    private async Task SeedCommentAsync(
        Guid businessId, Guid productId, DateTimeOffset receivedAtUtc, string commentId = "c-1")
    {
        var post = new Post
        {
            BusinessId = businessId,
            ProductId = productId,
            RawImageUrl = "/uploads/x/raw.png",
            Status = PostStatus.Published,
            Platform = SocialPlatform.Facebook,
        };

        _db.Posts.Add(post);

        _db.Comments.Add(new Comment
        {
            BusinessId = businessId,
            Post = post,
            ProductId = productId,
            ExternalCommentId = commentId,
            AuthorExternalId = "commenter-1",
            Text = "Is this available?",
            ReceivedAtUtc = receivedAtUtc,
        });

        await _db.SaveChangesAsync();
    }

    private async Task<Conversation> SeedConversationAsync(
        Guid businessId,
        Guid productId,
        DateTimeOffset? lastMessageAtUtc = null,
        string customerId = "psid-1",
        DateTimeOffset? createdAtUtc = null)
    {
        var conversation = new Conversation
        {
            BusinessId = businessId,
            ProductId = productId,
            Platform = SocialPlatform.Facebook,
            ExternalThreadId = customerId,
            CustomerExternalId = customerId,
            Status = ConversationStatus.Open,
            LastMessageAtUtc = lastMessageAtUtc,

            // AuditingInterceptor (which normally stamps this) is wired up only through the
            // Infrastructure DI's AddDbContext — a test-built DbContextOptions never goes through
            // that, so CreatedAtUtc stays the C# default (0001-01-01) unless set explicitly here.
            CreatedAtUtc = createdAtUtc ?? default,
        };

        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync();

        return conversation;
    }

    private async Task<Negotiation> SeedNegotiationAsync(
        Guid businessId,
        Guid productId,
        NegotiationStatus status,
        decimal listedPrice,
        decimal? agreedPrice = null,
        DateTimeOffset? closedAtUtc = null,
        string customerId = "psid-neg-1",
        DateTimeOffset? createdAtUtc = null)
    {
        var negotiation = new Negotiation
        {
            BusinessId = businessId,
            ProductId = productId,
            CustomerExternalId = customerId,
            ListedPrice = listedPrice,
            AgreedPrice = agreedPrice,
            Status = status,
            ClosedAtUtc = closedAtUtc,

            // AuditingInterceptor doesn't run in this test setup (see class doc) — set explicitly
            // for the tests that care what "today" means.
            CreatedAtUtc = createdAtUtc ?? default,
        };

        _db.Negotiations.Add(negotiation);
        await _db.SaveChangesAsync();

        return negotiation;
    }

    // --- staleness -----------------------------------------------------------------------

    [Fact]
    public async Task A_product_never_published_is_not_stale()
    {
        var product = await SeedProductAsync(BusinessA);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsStale);
        Assert.Equal(0, result.Value.TotalInquiryCount);
        Assert.Null(result.Value.InquiryToSaleRatio);
    }

    [Fact]
    public async Task A_post_published_past_the_staleness_window_with_no_engagement_is_flagged_stale()
    {
        var product = await SeedProductAsync(BusinessA);
        await SeedPublishedPostAsync(BusinessA, product.Id, DateTimeOffset.UtcNow.AddDays(-20));

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.True(result.Value!.IsStale);
    }

    [Fact]
    public async Task A_recently_published_post_with_no_engagement_is_not_yet_stale()
    {
        var product = await SeedProductAsync(BusinessA);
        await SeedPublishedPostAsync(BusinessA, product.Id, DateTimeOffset.UtcNow.AddDays(-3));

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.False(result.Value!.IsStale);
    }

    [Fact]
    public async Task A_stale_looking_product_with_any_inquiry_is_not_flagged_stale()
    {
        var product = await SeedProductAsync(BusinessA);
        await SeedPublishedPostAsync(BusinessA, product.Id, DateTimeOffset.UtcNow.AddDays(-20));
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.False(result.Value!.IsStale);
        Assert.Equal(1, result.Value.CommentInquiryCount);
    }

    // --- inquiry counting ------------------------------------------------------------------

    [Fact]
    public async Task Comment_and_dm_inquiries_are_counted_separately_and_summed()
    {
        var product = await SeedProductAsync(BusinessA);
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "c-1");
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "c-2");
        await SeedConversationAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "psid-1");

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(2, result.Value!.CommentInquiryCount);
        Assert.Equal(1, result.Value.DmInquiryCount);
        Assert.Equal(3, result.Value.TotalInquiryCount);
    }

    [Fact]
    public async Task LastInquiryAtUtc_is_the_later_of_the_last_comment_and_the_last_dm()
    {
        var product = await SeedProductAsync(BusinessA);
        var earlier = DateTimeOffset.UtcNow.AddDays(-2);
        var later = DateTimeOffset.UtcNow.AddDays(-1);

        await SeedCommentAsync(BusinessA, product.Id, earlier);
        await SeedConversationAsync(BusinessA, product.Id, later);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(later, result.Value!.LastInquiryAtUtc);
    }

    // --- negotiation / sale proxy ------------------------------------------------------------

    [Fact]
    public async Task An_agreed_negotiation_counts_as_a_sale_and_computes_the_discount_percent()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.AgreedWithinBounds,
            listedPrice: 1000m, agreedPrice: 850m, closedAtUtc: DateTimeOffset.UtcNow);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(1, result.Value!.NegotiationCount);
        Assert.Equal(1, result.Value.SaleCount);
        Assert.Equal(15.00m, result.Value.AverageDiscountPercent);
        Assert.NotNull(result.Value.LastSaleAtUtc);
    }

    [Fact]
    public async Task An_owner_approved_negotiation_also_counts_as_a_sale()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.OwnerApproved, listedPrice: 1000m, agreedPrice: 700m);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(1, result.Value!.SaleCount);
    }

    [Fact]
    public async Task An_escalated_negotiation_does_not_count_as_a_sale()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.EscalatedBelowFloor, listedPrice: 1000m);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(1, result.Value!.NegotiationCount);
        Assert.Equal(0, result.Value.SaleCount);
        Assert.Null(result.Value.AverageDiscountPercent);
    }

    [Fact]
    public async Task An_active_still_open_negotiation_does_not_count_as_a_sale()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedNegotiationAsync(BusinessA, product.Id, NegotiationStatus.Active, listedPrice: 1000m);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        Assert.Equal(0, result.Value!.SaleCount);
    }

    [Fact]
    public async Task InquiryToSaleRatio_reflects_sales_over_total_inquiries()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "c-1");
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "c-2");
        await SeedConversationAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "psid-1");
        await SeedConversationAsync(BusinessA, product.Id, DateTimeOffset.UtcNow, "psid-2");
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.AgreedWithinBounds, listedPrice: 1000m, agreedPrice: 900m);

        var result = await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        // 1 sale / 4 inquiries
        Assert.Equal(0.25m, result.Value!.InquiryToSaleRatio);
    }

    // --- read/write plumbing ----------------------------------------------------------------

    [Fact]
    public async Task GetProductGrowthAsync_returns_not_found_for_a_nonexistent_product()
    {
        var result = await CreateService(BusinessA).GetProductGrowthAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);
    }

    [Fact]
    public async Task Computing_growth_upserts_the_persisted_stat_row()
    {
        var product = await SeedProductAsync(BusinessA);
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow);

        await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        var stat = await _db.ProductEngagementStats.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ProductId == product.Id);

        Assert.NotNull(stat);
        Assert.Equal(1, stat!.CommentInquiryCount);
        Assert.NotNull(stat.LastCalculatedAtUtc);
    }

    [Fact]
    public async Task Computing_growth_twice_updates_the_same_stat_row_rather_than_duplicating_it()
    {
        var product = await SeedProductAsync(BusinessA);

        await CreateService(BusinessA).GetProductGrowthAsync(product.Id);
        await SeedCommentAsync(BusinessA, product.Id, DateTimeOffset.UtcNow);
        await CreateService(BusinessA).GetProductGrowthAsync(product.Id);

        var count = await _db.ProductEngagementStats.CountAsync(s => s.ProductId == product.Id);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task ListProductGrowthAsync_can_filter_to_stale_products_only()
    {
        var staleProduct = await SeedProductAsync(BusinessA);
        await SeedPublishedPostAsync(BusinessA, staleProduct.Id, DateTimeOffset.UtcNow.AddDays(-30));

        var freshProduct = await SeedProductAsync(BusinessA);
        await SeedCommentAsync(BusinessA, freshProduct.Id, DateTimeOffset.UtcNow);

        var result = await CreateService(BusinessA).ListProductGrowthAsync(1, 20, staleOnly: true);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!.Items);
        Assert.Equal(staleProduct.Id, result.Value.Items[0].ProductId);
    }

    [Fact]
    public async Task A_business_cannot_see_another_businesss_product_growth()
    {
        var product = await SeedProductAsync(BusinessA);

        var result = await CreateService(BusinessB).GetProductGrowthAsync(product.Id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);

        var listResult = await CreateService(BusinessB).ListProductGrowthAsync(1, 20, null);
        Assert.True(listResult.IsSuccess);
        Assert.Empty(listResult.Value!.Items);
    }

    // --- businesswide summary ----------------------------------------------------------------

    [Fact]
    public async Task GetSummaryAsync_aggregates_negotiation_counts_and_average_discount_businesswide()
    {
        var productA = await SeedProductAsync(BusinessA, price: 1000m);
        var productB = await SeedProductAsync(BusinessA, price: 2000m);

        await SeedNegotiationAsync(
            BusinessA, productA.Id, NegotiationStatus.AgreedWithinBounds, listedPrice: 1000m, agreedPrice: 900m);
        await SeedNegotiationAsync(
            BusinessA, productB.Id, NegotiationStatus.OwnerApproved, listedPrice: 2000m, agreedPrice: 1600m);
        await SeedNegotiationAsync(BusinessA, productA.Id, NegotiationStatus.EscalatedBelowFloor, listedPrice: 1000m);

        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value!.TotalNegotiations);
        Assert.Equal(2, result.Value.NegotiationsAgreedCount);
        Assert.Equal(1, result.Value.NegotiationsEscalatedCount);

        // (10% + 20%) / 2 = 15%
        Assert.Equal(15.00m, result.Value.AverageDiscountPercent);
    }

    [Fact]
    public async Task GetSummaryAsync_counts_recent_activity_within_the_trend_window_and_excludes_older_activity()
    {
        var product = await SeedProductAsync(BusinessA);

        await SeedConversationAsync(
            BusinessA, product.Id, customerId: "psid-old",
            createdAtUtc: DateTimeOffset.UtcNow.AddDays(-10));

        await SeedConversationAsync(
            BusinessA, product.Id, customerId: "psid-recent",
            createdAtUtc: DateTimeOffset.UtcNow);

        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.Equal(2, result.Value!.TotalDmInquiries);
        Assert.Equal(1, result.Value.DmInquiriesLast7Days);
    }

    [Fact]
    public async Task GetSummaryAsync_lists_stale_products_and_top_negotiated_products()
    {
        var staleProduct = await SeedProductAsync(BusinessA);
        await SeedPublishedPostAsync(BusinessA, staleProduct.Id, DateTimeOffset.UtcNow.AddDays(-30));

        var negotiatedProduct = await SeedProductAsync(BusinessA, price: 1000m);
        await SeedNegotiationAsync(
            BusinessA, negotiatedProduct.Id, NegotiationStatus.AgreedWithinBounds,
            listedPrice: 1000m, agreedPrice: 900m);

        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.Contains(result.Value!.StaleProducts, p => p.ProductId == staleProduct.Id);
        Assert.Contains(result.Value.TopNegotiatedProducts, p => p.ProductId == negotiatedProduct.Id);
        Assert.Equal(1, result.Value.StaleProductCount);
    }

    [Fact]
    public async Task GetSummaryAsync_counts_only_negotiations_opened_since_utc_midnight_as_today()
    {
        var product = await SeedProductAsync(BusinessA, price: 1000m);
        var todayStartUtc = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);

        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.Active, listedPrice: 1000m,
            customerId: "psid-today-1", createdAtUtc: DateTimeOffset.UtcNow);
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.Active, listedPrice: 1000m,
            customerId: "psid-today-2", createdAtUtc: todayStartUtc);
        await SeedNegotiationAsync(
            BusinessA, product.Id, NegotiationStatus.Active, listedPrice: 1000m,
            customerId: "psid-yesterday", createdAtUtc: todayStartUtc.AddSeconds(-1));

        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.Equal(2, result.Value!.NegotiationsToday);
        Assert.Equal(3, result.Value.TotalNegotiations);
    }

    [Fact]
    public async Task GetSummaryAsync_NegotiationsToday_does_not_leak_across_tenants()
    {
        var productA = await SeedProductAsync(BusinessA);
        var productB = await SeedProductAsync(BusinessB);

        await SeedNegotiationAsync(
            BusinessA, productA.Id, NegotiationStatus.Active, listedPrice: 1000m,
            customerId: "psid-a", createdAtUtc: DateTimeOffset.UtcNow);
        await SeedNegotiationAsync(
            BusinessB, productB.Id, NegotiationStatus.Active, listedPrice: 1000m,
            customerId: "psid-b", createdAtUtc: DateTimeOffset.UtcNow);

        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.Equal(1, result.Value!.NegotiationsToday);
    }

    [Fact]
    public async Task A_business_with_no_data_gets_an_empty_but_valid_summary()
    {
        var result = await CreateService(BusinessA).GetSummaryAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value!.TotalProducts);
        Assert.Null(result.Value.AverageDiscountPercent);
        Assert.Empty(result.Value.StaleProducts);
    }

    [Fact]
    public async Task A_free_tier_business_gets_the_summary_but_not_per_product_growth()
    {
        var freeBusinessId = Guid.CreateVersion7();

        _db.Businesses.Add(new Business
        {
            Id = freeBusinessId, Email = "free@shop.com.bd", PasswordHash = "x",
            OwnerName = "Free Owner", BusinessName = "Free Shop", PlanTier = PlanTier.Free,
        });

        var product = new Product
        {
            BusinessId = freeBusinessId, Name = "Free Tier Item", Price = 500m,
            StockStatus = StockStatus.InStock, StockQuantity = 3,
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var service = CreateService(freeBusinessId);

        var summary = await service.GetSummaryAsync();
        Assert.True(summary.IsSuccess);

        var list = await service.ListProductGrowthAsync(1, 20, staleOnly: null);
        Assert.False(list.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, list.Error);

        var single = await service.GetProductGrowthAsync(product.Id);
        Assert.False(single.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, single.Error);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
