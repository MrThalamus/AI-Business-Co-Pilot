using System.ComponentModel.DataAnnotations;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Products.Dtos;

public class CreateProductRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [MaxLength(4000)]
    public string? Description { get; set; }

    [MaxLength(64)]
    public string? Sku { get; set; }

    [MaxLength(1000)]
    [Url]
    public string? PrimaryImageUrl { get; set; }

    /// <summary>List price in BDT.</summary>
    [Range(0.01, 99_999_999.99)]
    public decimal Price { get; set; }

    /// <summary>Absolute lowest acceptable price. Must not exceed <see cref="Price"/>.</summary>
    [Range(0.01, 99_999_999.99)]
    public decimal? PriceFloor { get; set; }

    /// <summary>Alternative way to express the floor, as a percentage off list price.</summary>
    [Range(0, 100)]
    public decimal? MaxDiscountPercent { get; set; }

    /// <summary>Off by default: a product only bargains once the owner sets a bound on it.</summary>
    public bool NegotiationEnabled { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    public StockStatus StockStatus { get; set; } = StockStatus.InStock;
}

/// <summary>Full replacement of the editable fields. Stock is moved separately.</summary>
public class UpdateProductRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [MaxLength(4000)]
    public string? Description { get; set; }

    [MaxLength(64)]
    public string? Sku { get; set; }

    [MaxLength(1000)]
    [Url]
    public string? PrimaryImageUrl { get; set; }

    [Range(0.01, 99_999_999.99)]
    public decimal Price { get; set; }

    [Range(0.01, 99_999_999.99)]
    public decimal? PriceFloor { get; set; }

    [Range(0, 100)]
    public decimal? MaxDiscountPercent { get; set; }

    public bool NegotiationEnabled { get; set; }
}

/// <summary>
/// Stock changes are their own endpoint because going out of stock and coming back are what the
/// restock waitlist keys off — not an incidental side effect of editing a name.
/// </summary>
public class UpdateStockRequest
{
    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    public StockStatus StockStatus { get; set; }
}

public class ProductResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Sku { get; set; }

    public string? PrimaryImageUrl { get; set; }

    public decimal Price { get; set; }

    public decimal? PriceFloor { get; set; }

    public decimal? MaxDiscountPercent { get; set; }

    public bool NegotiationEnabled { get; set; }

    /// <summary>
    /// What the bounds actually resolve to — the number the AI will be held against. Surfaced so
    /// the owner can see the consequence of setting both a floor and a discount percentage.
    /// </summary>
    public decimal? EffectiveFloor { get; set; }

    public int StockQuantity { get; set; }

    public StockStatus StockStatus { get; set; }

    public DateTimeOffset? LastRestockedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
