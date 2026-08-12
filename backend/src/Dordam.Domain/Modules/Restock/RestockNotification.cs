using Dordam.Domain.Common;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;

namespace Dordam.Domain.Modules.Restock;

/// <summary>
/// One back-in-stock message aimed at one waitlisted person. Kept as a row rather than fired and
/// forgotten so a failed send can be retried and nobody is notified twice.
/// </summary>
public class RestockNotification : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Guid ProductId { get; set; }

    public Product Product { get; set; } = null!;

    public Guid InquiryContactId { get; set; }

    public InquiryContact InquiryContact { get; set; } = null!;

    public SocialPlatform Platform { get; set; }

    public NotificationStatus Status { get; set; }

    public string? MessageText { get; set; }

    public DateTimeOffset? SentAtUtc { get; set; }

    public string? FailureReason { get; set; }
}
