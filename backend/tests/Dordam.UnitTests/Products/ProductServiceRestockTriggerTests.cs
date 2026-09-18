using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Products.Dtos;
using Dordam.Application.Modules.Products.Services;
using Dordam.Application.Modules.Restock.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Products;

/// <summary>
/// Only the restock trigger — ProductService's own CRUD/validation isn't the point here. This
/// pins down that PrepareNotificationsAsync AND SendPendingNotificationsAsync both fire on the
/// specific OutOfStock → InStock edge (notifications auto-send on restock, by explicit owner
/// choice — see ProductService.UpdateStockAsync), and neither fires on any other stock edit.
/// </summary>
public class ProductServiceRestockTriggerTests : IDisposable
{
    private static readonly Guid BusinessId = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly FakeRestockService _restock = new();
    private readonly ProductService _service;
    private readonly Guid _productId;

    public ProductServiceRestockTriggerTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(options, new FixedTenant(BusinessId));
        _db.Database.EnsureCreated();

        _db.Businesses.Add(new Business
        {
            Id = BusinessId, Email = "a@shop.com.bd", PasswordHash = "x",
            OwnerName = "Owner", BusinessName = "Shop", PlanTier = PlanTier.Pro,
        });

        var product = new Product
        {
            BusinessId = BusinessId, Name = "Saree", Price = 3000m,
            StockStatus = StockStatus.OutOfStock, StockQuantity = 0,
        };

        _db.Products.Add(product);
        _db.SaveChanges();
        _productId = product.Id;

        _service = new ProductService(_db, new FixedTenant(BusinessId), _restock);
    }

    [Fact]
    public async Task OutOfStock_to_InStock_triggers_preparation_and_an_immediate_send()
    {
        await _service.UpdateStockAsync(
            _productId, new UpdateStockRequest { StockQuantity = 5, StockStatus = StockStatus.InStock });

        Assert.Equal(1, _restock.CallCount);
        Assert.Equal(_productId, _restock.LastProductId);
        Assert.Equal(1, _restock.SendCallCount);
        Assert.Equal(_productId, _restock.LastSendProductId);
    }

    [Fact]
    public async Task InStock_to_InStock_quantity_edit_does_not_trigger_preparation()
    {
        await _service.UpdateStockAsync(
            _productId, new UpdateStockRequest { StockQuantity = 5, StockStatus = StockStatus.InStock });
        _restock.CallCount = 0;
        _restock.SendCallCount = 0;

        await _service.UpdateStockAsync(
            _productId, new UpdateStockRequest { StockQuantity = 3, StockStatus = StockStatus.InStock });

        Assert.Equal(0, _restock.CallCount);
        Assert.Equal(0, _restock.SendCallCount);
    }

    [Fact]
    public async Task InStock_to_OutOfStock_does_not_trigger_preparation()
    {
        await _service.UpdateStockAsync(
            _productId, new UpdateStockRequest { StockQuantity = 5, StockStatus = StockStatus.InStock });
        _restock.CallCount = 0;
        _restock.SendCallCount = 0;

        await _service.UpdateStockAsync(
            _productId, new UpdateStockRequest { StockQuantity = 0, StockStatus = StockStatus.OutOfStock });

        Assert.Equal(0, _restock.CallCount);
        Assert.Equal(0, _restock.SendCallCount);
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
        public int CallCount { get; set; }

        public Guid LastProductId { get; private set; }

        public int SendCallCount { get; set; }

        public Guid LastSendProductId { get; private set; }

        public Task PrepareNotificationsAsync(Guid businessId, Guid productId, CancellationToken ct = default)
        {
            CallCount++;
            LastProductId = productId;

            return Task.CompletedTask;
        }

        public Task<Dordam.Application.Common.Models.Result<IReadOnlyList<Application.Modules.Restock.Dtos.WaitlistEntryResponse>>>
            GetWaitlistAsync(Guid productId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Dordam.Application.Common.Models.Result<IReadOnlyList<Application.Modules.Restock.Dtos.PendingRestockResponse>>>
            GetPendingAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Dordam.Application.Common.Models.Result<Application.Modules.Restock.Dtos.NotifyResultResponse>>
            SendPendingNotificationsAsync(Guid productId, CancellationToken ct = default)
        {
            SendCallCount++;
            LastSendProductId = productId;

            return Task.FromResult(Dordam.Application.Common.Models.Result<Application.Modules.Restock.Dtos.NotifyResultResponse>
                .Success(new Application.Modules.Restock.Dtos.NotifyResultResponse { Sent = 0, Failed = 0 }));
        }
    }
}
