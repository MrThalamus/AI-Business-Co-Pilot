using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Marketing;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Domain.Modules.Restock;

namespace Dordam.Domain.Modules.Catalog;

/// <summary>
/// Something the seller sells. Carries the negotiation bounds the AI must stay inside and the
/// stock state that drives the restock waitlist.
/// </summary>
public class Product : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Sku { get; set; }

    public string? PrimaryImageUrl { get; set; }

    // --- pricing and negotiation bounds ---

    public decimal Price { get; set; }

    /// <summary>
    /// The lowest price the AI may ever agree to. An offer below this escalates to the owner —
    /// the AI never settles under the floor on its own.
    /// </summary>
    public decimal? PriceFloor { get; set; }

    /// <summary>Alternative way to express the same bound, as a percentage off <see cref="Price"/>.</summary>
    public decimal? MaxDiscountPercent { get; set; }

    /// <summary>Per-product override of the business-wide negotiation switch.</summary>
    public bool NegotiationEnabled { get; set; }

    // --- stock ---

    public int StockQuantity { get; set; }

    public StockStatus StockStatus { get; set; }

    public DateTimeOffset? LastRestockedAtUtc { get; set; }

    /// <summary>
    /// The lowest price the AI may agree to, or null when this product is not negotiable at all.
    ///
    /// The two bounds are alternative ways of saying the same thing, so when an owner sets both,
    /// the tighter one wins — a mistake here costs real money, so it resolves in the seller's
    /// favour. A negotiable product with neither bound set cannot go below list price.
    /// </summary>
    public decimal? GetEffectiveFloor()
    {
        if (!NegotiationEnabled)
        {
            return null;
        }

        var floorFromPercent = MaxDiscountPercent.HasValue
            ? RoundUpToPaisa(Price * (1m - (MaxDiscountPercent.Value / 100m)))
            : (decimal?)null;

        return (PriceFloor, floorFromPercent) switch
        {
            (null, null) => Price,
            (null, { } fromPercent) => fromPercent,
            ({ } floor, null) => floor,
            ({ } floor, { } fromPercent) => Math.Max(floor, fromPercent),
        };
    }

    /// <summary>
    /// Whether the AI may close at this price on its own. False means escalate to the owner —
    /// including when negotiation is switched off, so the answer fails closed either way.
    /// </summary>
    public bool IsOfferWithinBounds(decimal offer) =>
        GetEffectiveFloor() is { } floor && offer >= floor;

    /// <summary>Rounds a derived floor upward, so rounding never quietly gives away margin.</summary>
    private static decimal RoundUpToPaisa(decimal value) => Math.Ceiling(value * 100m) / 100m;

    // --- navigation ---

    public ICollection<Post> Posts { get; set; } = [];

    public ICollection<Negotiation> Negotiations { get; set; } = [];

    public ICollection<InquiryContact> InquiryContacts { get; set; } = [];

    public ProductEngagementStat? EngagementStat { get; set; }
}
