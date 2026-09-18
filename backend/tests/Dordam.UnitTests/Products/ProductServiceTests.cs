using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Products.Dtos;
using Dordam.Application.Modules.Products.Services;
using Dordam.Application.Modules.Restock.Dtos;
using Dordam.Application.Modules.Restock.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Products;

/// <summary>
/// Pins down the plan gate on Products: a Free-tier request that tries to set any negotiation
/// field is refused outright (not silently dropped), and a plain product with none of those
/// fields set still creates and updates normally regardless of plan.
/// </summary>
public class ProductServiceTests : IDisposable
{
    private static readonly Guid ProBusiness = Guid.CreateVersion7();
    private static readonly Guid FreeBusiness = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;

    public ProductServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(FreeBusiness));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = ProBusiness, Email = "pro@shop.com.bd", PasswordHash = "x",
                OwnerName = "Pro Owner", BusinessName = "Pro Shop", PlanTier = PlanTier.Pro,
            },
            new Business
            {
                Id = FreeBusiness, Email = "free@shop.com.bd", PasswordHash = "x",
                OwnerName = "Free Owner", BusinessName = "Free Shop", PlanTier = PlanTier.Free,
            });

        _db.SaveChanges();
    }

    private ProductService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new ProductService(db, new FixedTenant(tenantId), new FakeRestockService());
    }

    private static CreateProductRequest PlainRequest() => new()
    {
        Name = "Cotton Saree",
        Price = 1500m,
        StockQuantity = 5,
        StockStatus = StockStatus.InStock,
    };

    [Fact]
    public async Task A_free_tier_business_creates_a_plain_product_normally()
    {
        var result = await CreateService(FreeBusiness).CreateAsync(PlainRequest());

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.NegotiationEnabled);
    }

    [Theory]
    [InlineData(true, null, null)]
    [InlineData(false, 1000d, null)]
    [InlineData(false, null, 10d)]
    public async Task A_free_tier_business_is_refused_not_silently_ignored_when_setting_any_negotiation_field(
        bool negotiationEnabled, double? priceFloor, double? maxDiscountPercent)
    {
        var request = PlainRequest();
        request.NegotiationEnabled = negotiationEnabled;
        request.PriceFloor = (decimal?)priceFloor;
        request.MaxDiscountPercent = (decimal?)maxDiscountPercent;

        var result = await CreateService(FreeBusiness).CreateAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, result.Error);

        // Refused means refused — no product should have been created with the field dropped.
        Assert.Empty(_db.Products);
    }

    [Fact]
    public async Task A_pro_business_sets_negotiation_fields_normally()
    {
        var request = PlainRequest();
        request.NegotiationEnabled = true;
        request.PriceFloor = 1000m;

        var result = await CreateService(ProBusiness).CreateAsync(request);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.NegotiationEnabled);
        Assert.Equal(1000m, result.Value.PriceFloor);
    }

    [Fact]
    public async Task Updating_to_add_a_negotiation_field_is_refused_on_free_tier()
    {
        var created = await CreateService(FreeBusiness).CreateAsync(PlainRequest());

        var update = new UpdateProductRequest
        {
            Name = "Cotton Saree",
            Price = 1500m,
            NegotiationEnabled = true,
            PriceFloor = 1200m,
        };

        var result = await CreateService(FreeBusiness).UpdateAsync(created.Value!.Id, update);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, result.Error);

        var unchanged = await _db.Products.AsNoTracking().SingleAsync(p => p.Id == created.Value.Id);
        Assert.False(unchanged.NegotiationEnabled);
        Assert.Null(unchanged.PriceFloor);
    }

    [Fact]
    public async Task Updating_without_touching_negotiation_fields_still_works_on_free_tier()
    {
        var created = await CreateService(FreeBusiness).CreateAsync(PlainRequest());

        var update = new UpdateProductRequest { Name = "Cotton Saree (renamed)", Price = 1600m };

        var result = await CreateService(FreeBusiness).UpdateAsync(created.Value!.Id, update);

        Assert.True(result.IsSuccess);
        Assert.Equal("Cotton Saree (renamed)", result.Value!.Name);
        Assert.Equal(1600m, result.Value.Price);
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

    private sealed class FakeRestockService : IRestockService
    {
        public Task PrepareNotificationsAsync(
            Guid businessId, Guid productId, CancellationToken ct = default) => Task.CompletedTask;

        public Task<Result<IReadOnlyList<WaitlistEntryResponse>>> GetWaitlistAsync(
            Guid productId, CancellationToken ct = default) =>
            Task.FromResult(Result<IReadOnlyList<WaitlistEntryResponse>>.Success([]));

        public Task<Result<IReadOnlyList<PendingRestockResponse>>> GetPendingAsync(
            CancellationToken ct = default) =>
            Task.FromResult(Result<IReadOnlyList<PendingRestockResponse>>.Success([]));

        public Task<Result<NotifyResultResponse>> SendPendingNotificationsAsync(
            Guid productId, CancellationToken ct = default) =>
            Task.FromResult(Result<NotifyResultResponse>.Success(new NotifyResultResponse()));
    }
}
