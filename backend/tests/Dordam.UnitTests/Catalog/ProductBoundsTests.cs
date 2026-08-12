using Dordam.Domain.Modules.Catalog;

namespace Dordam.UnitTests.Catalog;

/// <summary>
/// The floor rule is the one place in the system where a mistake costs the seller real money,
/// so it is pinned down here rather than left to the negotiation prompt to get right.
/// </summary>
public class ProductBoundsTests
{
    private static Product Make(
        decimal price,
        decimal? floor = null,
        decimal? maxDiscountPercent = null,
        bool negotiationEnabled = true) => new()
        {
            Name = "Test product",
            Price = price,
            PriceFloor = floor,
            MaxDiscountPercent = maxDiscountPercent,
            NegotiationEnabled = negotiationEnabled,
        };

    [Fact]
    public void Negotiation_off_means_there_is_no_floor_to_negotiate_against()
    {
        var product = Make(price: 1200m, floor: 900m, negotiationEnabled: false);

        Assert.Null(product.GetEffectiveFloor());

        // Fails closed: with bargaining switched off, even a full-price offer is not the AI's
        // to accept on its own.
        Assert.False(product.IsOfferWithinBounds(1200m));
    }

    [Fact]
    public void Negotiable_with_no_bounds_set_cannot_go_below_list_price()
    {
        var product = Make(price: 1200m);

        Assert.Equal(1200m, product.GetEffectiveFloor());
        Assert.False(product.IsOfferWithinBounds(1199m));
        Assert.True(product.IsOfferWithinBounds(1200m));
    }

    [Fact]
    public void An_absolute_floor_is_used_as_given()
    {
        var product = Make(price: 1200m, floor: 950m);

        Assert.Equal(950m, product.GetEffectiveFloor());
    }

    [Fact]
    public void A_discount_percentage_is_converted_into_a_floor()
    {
        var product = Make(price: 1200m, maxDiscountPercent: 20m);

        Assert.Equal(960m, product.GetEffectiveFloor());
    }

    [Fact]
    public void When_both_bounds_are_set_the_tighter_one_wins()
    {
        // 15% off 1200 is 1020, which protects more margin than the 950 floor.
        var product = Make(price: 1200m, floor: 950m, maxDiscountPercent: 15m);

        Assert.Equal(1020m, product.GetEffectiveFloor());

        // And the other way round: the absolute floor is the tighter of the two here.
        var other = Make(price: 1200m, floor: 1100m, maxDiscountPercent: 15m);

        Assert.Equal(1100m, other.GetEffectiveFloor());
    }

    [Fact]
    public void A_derived_floor_rounds_up_so_rounding_never_gives_away_margin()
    {
        // 1/3 off 1000 is 666.66recurring; rounding down would hand over a paisa.
        var product = Make(price: 1000m, maxDiscountPercent: 33.33m);

        var floor = product.GetEffectiveFloor();

        Assert.Equal(666.70m, floor);
        Assert.True(floor > 666.67m);
    }

    [Theory]
    [InlineData(1020, true)]   // exactly at the floor is acceptable
    [InlineData(1500, true)]   // above the floor
    [InlineData(1019.99, false)] // a single paisa under still escalates
    [InlineData(800, false)]
    public void An_offer_is_only_within_bounds_at_or_above_the_effective_floor(
        decimal offer,
        bool expected)
    {
        var product = Make(price: 1200m, floor: 950m, maxDiscountPercent: 15m);

        Assert.Equal(expected, product.IsOfferWithinBounds(offer));
    }
}
