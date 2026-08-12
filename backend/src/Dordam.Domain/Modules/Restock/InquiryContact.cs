using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;

namespace Dordam.Domain.Modules.Restock;

/// <summary>
/// Someone who asked about a specific product — from a comment or a DM. This is the waitlist:
/// when the product comes back in stock only these people are messaged, never the whole audience.
/// </summary>
public class InquiryContact : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Guid ProductId { get; set; }

    public Product Product { get; set; } = null!;

    public SocialPlatform Platform { get; set; }

    /// <summary>Platform-scoped id of the person who asked.</summary>
    public string CustomerExternalId { get; set; } = null!;

    public string? CustomerName { get; set; }

    /// <summary>Whichever of these is set records where the inquiry came from.</summary>
    public Guid? SourceCommentId { get; set; }

    public Guid? SourceConversationId { get; set; }

    public DateTimeOffset InquiredAtUtc { get; set; }

    public bool WantsRestockAlert { get; set; } = true;

    public bool HasBeenNotified { get; set; }

    public ICollection<RestockNotification> Notifications { get; set; } = [];
}
