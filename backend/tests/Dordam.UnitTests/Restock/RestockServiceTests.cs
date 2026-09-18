using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Restock.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Restock;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Restock;

/// <summary>
/// RestockService against an in-memory SQLite DbContext. Pins down: only waitlisted, not-yet
/// notified contacts get staged; sending is a separate step from staging; and a rejected token
/// flips PageTokenIsValid the same way every other Graph send path in this codebase does.
/// </summary>
public class RestockServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly FakeMessenger _messenger = new();
    private Guid _productId;

    public RestockServiceTests()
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
                OwnerName = "Owner A", BusinessName = "Shop A",
                FacebookPageId = "page-a", EncryptedPageAccessToken = "enc:page-token-a",
                PageTokenIsValid = true, PlanTier = PlanTier.Pro,
            },
            new Business
            {
                Id = BusinessB, Email = "b@shop.com.bd", PasswordHash = "x",
                OwnerName = "Owner B", BusinessName = "Shop B", PlanTier = PlanTier.Pro,
            });

        var product = new Product
        {
            BusinessId = BusinessA, Name = "Jamdani Saree", Price = 3000m,
            StockStatus = StockStatus.InStock, StockQuantity = 5,
        };

        _db.Products.Add(product);
        _db.SaveChanges();
        _productId = product.Id;
    }

    private RestockService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new RestockService(db, new FixedTenant(tenantId), _messenger, new FakeTokenProtector());
    }

    private async Task<Guid> AddWaitlistEntryAsync(
        bool wantsAlert = true, bool hasBeenNotified = false, string customerId = "customer-1")
    {
        var entry = new InquiryContact
        {
            BusinessId = BusinessA,
            ProductId = _productId,
            Platform = SocialPlatform.Facebook,
            CustomerExternalId = customerId,
            CustomerName = "Karim",
            InquiredAtUtc = DateTimeOffset.UtcNow,
            WantsRestockAlert = wantsAlert,
            HasBeenNotified = hasBeenNotified,
        };

        _db.InquiryContacts.Add(entry);
        await _db.SaveChangesAsync();

        return entry.Id;
    }

    // --- staging -------------------------------------------------------------------------

    [Fact]
    public async Task Preparing_stages_a_pending_row_for_each_waiting_contact()
    {
        await AddWaitlistEntryAsync();
        await AddWaitlistEntryAsync(customerId: "customer-2");

        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);

        var pending = await _db.RestockNotifications
            .Where(n => n.ProductId == _productId && n.Status == NotificationStatus.Pending)
            .ToListAsync();

        Assert.Equal(2, pending.Count);
    }

    [Fact]
    public async Task A_contact_who_already_opted_out_is_not_staged()
    {
        await AddWaitlistEntryAsync(wantsAlert: false);

        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);

        Assert.False(await _db.RestockNotifications.AnyAsync(n => n.ProductId == _productId));
    }

    [Fact]
    public async Task A_contact_already_notified_is_not_staged_again()
    {
        await AddWaitlistEntryAsync(hasBeenNotified: true);

        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);

        Assert.False(await _db.RestockNotifications.AnyAsync(n => n.ProductId == _productId));
    }

    // --- sending -------------------------------------------------------------------------

    [Fact]
    public async Task Sending_marks_success_as_sent_and_the_contact_as_notified()
    {
        var contactId = await AddWaitlistEntryAsync();
        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);
        _messenger.NextResult = new SendMessageResult(true, "mid.1", null, false);

        var result = await CreateService(BusinessA).SendPendingNotificationsAsync(_productId);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.Sent);
        Assert.Equal(0, result.Value.Failed);

        var contact = await _db.InquiryContacts.AsNoTracking().FirstAsync(i => i.Id == contactId);
        Assert.True(contact.HasBeenNotified);

        var notification = await _db.RestockNotifications.AsNoTracking()
            .FirstAsync(n => n.ProductId == _productId);
        Assert.Equal(NotificationStatus.Sent, notification.Status);
        Assert.NotNull(notification.SentAtUtc);
    }

    [Fact]
    public async Task A_failed_send_marks_failed_without_marking_the_contact_notified()
    {
        var contactId = await AddWaitlistEntryAsync();
        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);
        _messenger.NextResult = new SendMessageResult(false, null, "Recipient not reachable", false);

        var result = await CreateService(BusinessA).SendPendingNotificationsAsync(_productId);

        Assert.Equal(0, result.Value!.Sent);
        Assert.Equal(1, result.Value.Failed);

        var contact = await _db.InquiryContacts.AsNoTracking().FirstAsync(i => i.Id == contactId);
        Assert.False(contact.HasBeenNotified);
    }

    [Fact]
    public async Task A_rejected_token_flips_page_token_is_valid()
    {
        await AddWaitlistEntryAsync();
        await CreateService(BusinessA).PrepareNotificationsAsync(BusinessA, _productId);
        _messenger.NextResult = new SendMessageResult(false, null, "Token expired", true);

        await CreateService(BusinessA).SendPendingNotificationsAsync(_productId);

        var business = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);
        Assert.False(business.PageTokenIsValid);
    }

    [Fact]
    public async Task Sending_without_a_connected_page_is_refused()
    {
        var productB = new Product
        {
            BusinessId = BusinessB, Name = "Other Product", Price = 1000m,
            StockStatus = StockStatus.InStock, StockQuantity = 1,
        };
        _db.Products.Add(productB);
        await _db.SaveChangesAsync();

        var result = await CreateService(BusinessB).SendPendingNotificationsAsync(productB.Id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Validation, result.Error);
    }

    // --- tenant isolation --------------------------------------------------------------------

    [Fact]
    public async Task A_business_cannot_read_or_notify_another_businesss_product_waitlist()
    {
        var waitlistResult = await CreateService(BusinessB).GetWaitlistAsync(_productId);
        Assert.Equal(ResultError.NotFound, waitlistResult.Error);

        var pendingResult = await CreateService(BusinessB).GetPendingAsync();
        Assert.True(pendingResult.IsSuccess);
        Assert.Empty(pendingResult.Value!);
    }

    [Fact]
    public async Task A_free_tier_business_is_blocked_from_restock_entirely()
    {
        var freeBusinessId = Guid.CreateVersion7();

        _db.Businesses.Add(new Business
        {
            Id = freeBusinessId, Email = "free@shop.com.bd", PasswordHash = "x",
            OwnerName = "Free Owner", BusinessName = "Free Shop", PlanTier = PlanTier.Free,
        });

        var freeProduct = new Product
        {
            BusinessId = freeBusinessId, Name = "Free Tier Saree", Price = 2000m,
            StockStatus = StockStatus.OutOfStock, StockQuantity = 0,
        };

        _db.Products.Add(freeProduct);
        await _db.SaveChangesAsync();

        var service = CreateService(freeBusinessId);

        var waitlist = await service.GetWaitlistAsync(freeProduct.Id);
        Assert.Equal(ResultError.PlanRequired, waitlist.Error);

        var pending = await service.GetPendingAsync();
        Assert.Equal(ResultError.PlanRequired, pending.Error);

        var notify = await service.SendPendingNotificationsAsync(freeProduct.Id);
        Assert.Equal(ResultError.PlanRequired, notify.Error);

        // The stock-change trigger stays silent for a Free-tier product too — nothing gets
        // staged for a plan that can never see or send it.
        await service.PrepareNotificationsAsync(freeBusinessId, freeProduct.Id);
        Assert.False(await _db.RestockNotifications.AnyAsync(n => n.ProductId == freeProduct.Id));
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

    private sealed class FakeTokenProtector : ITokenProtector
    {
        public string Protect(string plaintext) => $"enc:{plaintext}";

        public string? Unprotect(string ciphertext) =>
            ciphertext.StartsWith("enc:", StringComparison.Ordinal) ? ciphertext[4..] : null;
    }

    private sealed class FakeMessenger : IMessengerClient
    {
        public SendMessageResult NextResult { get; set; } = new(true, "mid.default", null, false);

        public Task<SendMessageResult> SendTextMessageAsync(
            SendMessageRequest request, CancellationToken ct = default) =>
            Task.FromResult(NextResult);
    }
}
