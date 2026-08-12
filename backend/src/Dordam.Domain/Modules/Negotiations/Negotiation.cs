using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;

namespace Dordam.Domain.Modules.Negotiations;

/// <summary>
/// One bargaining session between a customer and the co-pilot over one product. The floor and
/// discount bounds are snapshotted when the session opens so later edits to the product cannot
/// retroactively change what the AI was allowed to agree to.
/// </summary>
public class Negotiation : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Guid ProductId { get; set; }

    public Product Product { get; set; } = null!;

    /// <summary>The DM thread this played out in, when it came through the inbox.</summary>
    public Guid? ConversationId { get; set; }

    public Conversation? Conversation { get; set; }

    public string CustomerExternalId { get; set; } = null!;

    // --- the numbers ---

    public decimal ListedPrice { get; set; }

    /// <summary>Bounds as they stood when the session opened.</summary>
    public decimal? FloorPriceSnapshot { get; set; }

    public decimal? MaxDiscountPercentSnapshot { get; set; }

    public decimal? CustomerOfferPrice { get; set; }

    public decimal? AiCounterOfferPrice { get; set; }

    /// <summary>Set only once the deal closes, either inside bounds or by owner approval.</summary>
    public decimal? AgreedPrice { get; set; }

    /// <summary>How many back-and-forth rounds — feeds the analytics view.</summary>
    public int RoundCount { get; set; }

    // --- state ---

    public NegotiationStatus Status { get; set; }

    /// <summary>Stamped when the customer asked below the floor and the owner was pulled in.</summary>
    public DateTimeOffset? EscalatedAtUtc { get; set; }

    public DateTimeOffset? OwnerDecidedAtUtc { get; set; }

    public DateTimeOffset? ClosedAtUtc { get; set; }
}
