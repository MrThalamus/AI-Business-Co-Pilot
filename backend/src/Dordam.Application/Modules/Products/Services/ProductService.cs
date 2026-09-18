using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Products.Dtos;
using Dordam.Application.Modules.Restock.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Products.Services;

/// <summary>
/// Product management, including the negotiation bounds. Reads never filter by business
/// explicitly — the DbContext's global query filter does it, so a product belonging to another
/// seller is simply not there to be found.
/// </summary>
public class ProductService(
    IDordamDbContext db, ITenantProvider tenant, IRestockService restock) : IProductService
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<ProductResponse>>> ListAsync(
        int page,
        int pageSize,
        StockStatus? stockStatus,
        string? search,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PagedResult<ProductResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.Products.AsNoTracking();

        if (stockStatus is { } status)
        {
            query = query.Where(p => p.StockStatus == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result<PagedResult<ProductResponse>>.Success(new PagedResult<ProductResponse>
        {
            Items = [.. items.Select(ToResponse)],
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<ProductResponse>> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);

        return product is null
            ? Result<ProductResponse>.Failure(ResultError.NotFound, "Product not found.")
            : Result<ProductResponse>.Success(ToResponse(product));
    }

    public async Task<Result<ProductResponse>> CreateAsync(
        CreateProductRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (Validate(request.Price, request.PriceFloor, request.StockQuantity, request.StockStatus)
            is { } error)
        {
            return Result<ProductResponse>.Failure(ResultError.Validation, error);
        }

        if (RequestsNegotiation(request.NegotiationEnabled, request.PriceFloor, request.MaxDiscountPercent))
        {
            var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

            if (business is null)
            {
                return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
            }

            if (PlanGate.RequirePro<ProductResponse>(business, "Price negotiation") is { } gate)
            {
                return gate;
            }
        }

        var product = new Product
        {
            BusinessId = businessId,
            Name = request.Name.Trim(),
            Description = Clean(request.Description),
            Sku = Clean(request.Sku),
            PrimaryImageUrl = Clean(request.PrimaryImageUrl),
            Price = request.Price,
            PriceFloor = request.PriceFloor,
            MaxDiscountPercent = request.MaxDiscountPercent,
            NegotiationEnabled = request.NegotiationEnabled,
            StockQuantity = request.StockQuantity,
            StockStatus = request.StockStatus,
        };

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        return Result<ProductResponse>.Success(ToResponse(product));
    }

    public async Task<Result<ProductResponse>> UpdateAsync(
        Guid id,
        UpdateProductRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
        {
            return Result<ProductResponse>.Failure(ResultError.NotFound, "Product not found.");
        }

        if (Validate(request.Price, request.PriceFloor, product.StockQuantity, product.StockStatus)
            is { } error)
        {
            return Result<ProductResponse>.Failure(ResultError.Validation, error);
        }

        // Same gate as CreateAsync — checked against what the request is asking for, not what the
        // product already has, so a Free-tier business editing an already-negotiable product (e.g.
        // after downgrading) is told plainly rather than having the fields quietly wiped or kept.
        if (RequestsNegotiation(request.NegotiationEnabled, request.PriceFloor, request.MaxDiscountPercent))
        {
            var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

            if (business is null)
            {
                return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
            }

            if (PlanGate.RequirePro<ProductResponse>(business, "Price negotiation") is { } gate)
            {
                return gate;
            }
        }

        product.Name = request.Name.Trim();
        product.Description = Clean(request.Description);
        product.Sku = Clean(request.Sku);
        product.PrimaryImageUrl = Clean(request.PrimaryImageUrl);
        product.Price = request.Price;
        product.PriceFloor = request.PriceFloor;
        product.MaxDiscountPercent = request.MaxDiscountPercent;
        product.NegotiationEnabled = request.NegotiationEnabled;

        await db.SaveChangesAsync(ct);

        return Result<ProductResponse>.Success(ToResponse(product));
    }

    public async Task<Result<ProductResponse>> UpdateStockAsync(
        Guid id,
        UpdateStockRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<ProductResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
        {
            return Result<ProductResponse>.Failure(ResultError.NotFound, "Product not found.");
        }

        if (request.StockStatus is StockStatus.InStock && request.StockQuantity <= 0)
        {
            return Result<ProductResponse>.Failure(
                ResultError.Validation,
                "A product cannot be in stock with a quantity of zero.");
        }

        var wasUnavailable = product.StockStatus is not StockStatus.InStock;

        product.StockQuantity = request.StockQuantity;
        product.StockStatus = request.StockStatus;

        // Coming back into stock is the trigger the restock waitlist hangs off.
        var justRestocked = wasUnavailable && request.StockStatus is StockStatus.InStock;

        if (justRestocked)
        {
            product.LastRestockedAtUtc = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        if (justRestocked)
        {
            await restock.PrepareNotificationsAsync(businessId, product.Id, ct);

            // Auto-send immediately on restock, by explicit owner choice — the one deliberate
            // exception to this codebase's usual "nothing sends without a separate click" pattern.
            // Best-effort: a disconnected Page or a per-recipient send failure must not block the
            // stock update itself. RestockController's manual /notify endpoint still exists for
            // anyone who joins the waitlist after this point, or if this pass could not reach them.
            await restock.SendPendingNotificationsAsync(product.Id, ct);
        }

        return Result<ProductResponse>.Success(ToResponse(product));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<bool>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
        {
            return Result<bool>.Failure(ResultError.NotFound, "Product not found.");
        }

        // Negotiation history and waitlist entries outlive the listing on purpose — they are what
        // analytics is built from. Rather than let the database reject the delete, say so plainly
        // and point at the alternative.
        var hasHistory = await db.Negotiations.AnyAsync(n => n.ProductId == id, ct)
            || await db.InquiryContacts.AnyAsync(i => i.ProductId == id, ct);

        if (hasHistory)
        {
            return Result<bool>.Failure(
                ResultError.Conflict,
                "This product has negotiation or inquiry history and cannot be deleted. "
                + "Mark it Discontinued instead.");
        }

        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    /// <summary>Cross-field rules that data annotations on a single property cannot express.</summary>
    private static string? Validate(
        decimal price,
        decimal? priceFloor,
        int stockQuantity,
        StockStatus stockStatus)
    {
        if (priceFloor.HasValue && priceFloor.Value > price)
        {
            return "Price floor cannot be higher than the price.";
        }

        if (stockStatus is StockStatus.InStock && stockQuantity <= 0)
        {
            return "A product cannot be in stock with a quantity of zero.";
        }

        return null;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// True if the request is asking for any amount of negotiation capability — the plan gate
    /// checks this rather than the toggle alone, so a Free-tier caller cannot back into a floor
    /// by setting PriceFloor/MaxDiscountPercent with NegotiationEnabled left false.
    /// </summary>
    private static bool RequestsNegotiation(
        bool negotiationEnabled, decimal? priceFloor, decimal? maxDiscountPercent) =>
        negotiationEnabled || priceFloor.HasValue || maxDiscountPercent.HasValue;

    private static ProductResponse ToResponse(Product product) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Description = product.Description,
        Sku = product.Sku,
        PrimaryImageUrl = product.PrimaryImageUrl,
        Price = product.Price,
        PriceFloor = product.PriceFloor,
        MaxDiscountPercent = product.MaxDiscountPercent,
        NegotiationEnabled = product.NegotiationEnabled,
        EffectiveFloor = product.GetEffectiveFloor(),
        StockQuantity = product.StockQuantity,
        StockStatus = product.StockStatus,
        LastRestockedAtUtc = product.LastRestockedAtUtc,
        CreatedAtUtc = product.CreatedAtUtc,
        UpdatedAtUtc = product.UpdatedAtUtc,
    };
}
