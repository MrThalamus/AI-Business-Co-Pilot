using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Admin.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Marketing;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Domain.Modules.Restock;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Admin;

/// <summary>
/// AdminOverviewService against an in-memory SQLite DbContext. Pins down: the seeded admin row
/// never appears as a business and never inflates a total; counts are correct per business and
/// never leak across businesses; and the platform stats add up across everything seeded.
/// </summary>
public class AdminOverviewServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();
    private static readonly Guid AdminId = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly AdminOverviewService _service;

    public AdminOverviewServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        // The admin's own request carries a business id (its own), but every query in this
        // service must see across every business regardless — that is the whole point of it.
        _db = new DordamDbContext(_options, new FixedTenant(AdminId));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = BusinessA, Email = "a@shop.com.bd", PasswordHash = "x",
                OwnerName = "Owner A", BusinessName = "Shop A", Role = UserRole.Owner,
                FacebookPageId = "page-a", FacebookPageName = "Shop A Page",
                EncryptedPageAccessToken = "enc:token-a", PageTokenIsValid = true,
                // The AuditingInterceptor that normally stamps this only runs through
                // Infrastructure's DI-based AddDbContext, not this test-built DbContextOptions.
                CreatedAtUtc = DateTimeOffset.UtcNow,
            },
            new Business
            {
                Id = BusinessB, Email = "b@shop.com.bd", PasswordHash = "x",
                OwnerName = "Owner B", BusinessName = "Shop B", Role = UserRole.Owner,
                CreatedAtUtc = DateTimeOffset.UtcNow,
            },
            new Business
            {
                Id = AdminId, Email = "admin@dordam.app", PasswordHash = "x",
                OwnerName = "Platform Admin", BusinessName = "Dordam", Role = UserRole.Admin,
            });

        var product = new Product
        {
            BusinessId = BusinessA, Name = "Jamdani Saree", Price = 3000m,
            StockStatus = StockStatus.InStock, StockQuantity = 5,
        };
        _db.Products.Add(product);

        var post = new Post
        {
            BusinessId = BusinessA, RawImageUrl = "http://x/raw.jpg", Status = PostStatus.Published,
        };
        _db.Posts.Add(post);

        _db.Conversations.Add(new Conversation
        {
            BusinessId = BusinessA, Platform = SocialPlatform.Facebook,
            ExternalThreadId = "t-1", CustomerExternalId = "c-1",
            LastMessageAtUtc = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero),
        });

        _db.Comments.AddRange(
            new Comment
            {
                BusinessId = BusinessA, Post = post, ExternalCommentId = "cm-1",
                AuthorExternalId = "auth-1", Text = "Available?", ReceivedAtUtc = DateTimeOffset.UtcNow,
                Status = CommentStatus.AutoReplied,
            },
            new Comment
            {
                BusinessId = BusinessA, Post = post, ExternalCommentId = "cm-2",
                AuthorExternalId = "auth-2", Text = "Price?", ReceivedAtUtc = DateTimeOffset.UtcNow,
                Status = CommentStatus.FlaggedForOwner,
            });

        _db.Negotiations.Add(new Negotiation
        {
            BusinessId = BusinessA, Product = product, CustomerExternalId = "c-1",
            ListedPrice = 3000m, Status = NegotiationStatus.Active,
        });

        var contact = new InquiryContact
        {
            BusinessId = BusinessA, Product = product, Platform = SocialPlatform.Facebook,
            CustomerExternalId = "c-1", InquiredAtUtc = DateTimeOffset.UtcNow,
        };
        _db.InquiryContacts.Add(contact);

        _db.RestockNotifications.Add(new RestockNotification
        {
            BusinessId = BusinessA, Product = product, InquiryContact = contact,
            Platform = SocialPlatform.Facebook, Status = NotificationStatus.Sent,
        });

        _db.SaveChanges();

        _service = new AdminOverviewService(_db);
    }

    [Fact]
    public async Task Listing_businesses_excludes_the_seeded_admin_account()
    {
        var result = await _service.ListBusinessesAsync(page: 1, pageSize: 20);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.TotalCount);
        Assert.DoesNotContain(result.Value.Items, b => b.Id == AdminId);
    }

    [Fact]
    public async Task Business_A_shows_its_own_counts_and_facebook_status()
    {
        var result = await _service.ListBusinessesAsync(page: 1, pageSize: 20);

        var shopA = result.Value!.Items.Single(b => b.Id == BusinessA);

        Assert.Equal(1, shopA.ProductCount);
        Assert.Equal(1, shopA.ConversationCount);
        Assert.Equal(1, shopA.CommentsHandledCount); // only the AutoReplied one, not the flagged one
        Assert.True(shopA.FacebookConnected);
        Assert.Equal("Shop A Page", shopA.FacebookPageName);
    }

    [Fact]
    public async Task Business_B_has_no_activity_and_is_not_facebook_connected()
    {
        var result = await _service.ListBusinessesAsync(page: 1, pageSize: 20);

        var shopB = result.Value!.Items.Single(b => b.Id == BusinessB);

        Assert.Equal(0, shopB.ProductCount);
        Assert.Equal(0, shopB.ConversationCount);
        Assert.Equal(0, shopB.CommentsHandledCount);
        Assert.False(shopB.FacebookConnected);
    }

    [Fact]
    public async Task Getting_one_business_breaks_out_per_module_counts()
    {
        var result = await _service.GetBusinessAsync(BusinessA);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.TotalCommentsCount);
        Assert.Equal(1, result.Value.CommentsHandledCount);
        Assert.Equal(1, result.Value.NegotiationCount);
        Assert.Equal(1, result.Value.RestockNotificationsSentCount);
    }

    [Fact]
    public async Task Getting_an_unknown_business_id_returns_not_found()
    {
        var result = await _service.GetBusinessAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);
    }

    [Fact]
    public async Task Getting_the_admin_accounts_own_id_also_returns_not_found()
    {
        // The admin row exists in the businesses table, but it is not a tenant — asking for it
        // through this API is the same as asking for a business that does not exist.
        var result = await _service.GetBusinessAsync(AdminId);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.NotFound, result.Error);
    }

    [Fact]
    public async Task Platform_stats_total_across_owner_businesses_only()
    {
        var result = await _service.GetStatsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.RegisteredBusinessCount);
        Assert.Equal(1, result.Value.FacebookConnectedCount);
        Assert.Equal(1, result.Value.TotalConversationCount);
        Assert.Equal(1, result.Value.TotalCommentsHandledCount);
        Assert.Equal(2, result.Value.SignupsLast30DaysCount);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
