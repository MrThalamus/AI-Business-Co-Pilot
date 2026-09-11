using System.ComponentModel.DataAnnotations;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Negotiations.Dtos;

public class NegotiationResponse
{
    public Guid Id { get; set; }

    public Guid ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public Guid? ConversationId { get; set; }

    public string CustomerExternalId { get; set; } = null!;

    public decimal ListedPrice { get; set; }

    /// <summary>
    /// The floor actually enforced for this negotiation — the snapshot taken when the session
    /// opened, not the product's current live floor, which can have moved since. This is the exact
    /// number <see cref="CustomerOfferPrice"/> was compared against, so the UI never has to
    /// recompute or re-fetch it from elsewhere and risk showing a different value than what was
    /// enforced.
    /// </summary>
    public decimal Floor { get; set; }

    public decimal? CustomerOfferPrice { get; set; }

    public decimal? AiCounterOfferPrice { get; set; }

    public decimal? AgreedPrice { get; set; }

    public int RoundCount { get; set; }

    public NegotiationStatus Status { get; set; }

    public DateTimeOffset? EscalatedAtUtc { get; set; }

    public DateTimeOffset? OwnerDecidedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Leave finalPrice null to approve at exactly what the customer asked for.</summary>
public class ApproveNegotiationRequest
{
    [Range(0.01, 99_999_999.99)]
    public decimal? FinalPrice { get; set; }

    /// <summary>
    /// bangla, banglish, or english. Null uses the business's default language for the confirmation
    /// message drafted here.
    /// </summary>
    [RegularExpression("^(bangla|banglish|english)$")]
    public string? Language { get; set; }
}

public class RejectNegotiationRequest
{
    [MaxLength(1000)]
    public string? Reason { get; set; }
}
