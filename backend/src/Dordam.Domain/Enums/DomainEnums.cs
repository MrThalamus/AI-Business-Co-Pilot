namespace Dordam.Domain.Enums;

/// <summary>
/// A business's subscription level. Free is the default for every new sign-up; nothing upgrades
/// a business to Pro except billing actually confirming payment — see the plan-gating helper in
/// Dordam.Application/Common/Models/PlanGate.cs for where this is enforced.
/// </summary>
public enum PlanTier
{
    Free = 0,
    Pro = 1,
}

/// <summary>Channel a post, comment, conversation or notification belongs to.</summary>
public enum SocialPlatform
{
    Facebook = 0,
    Instagram = 1,
    WhatsApp = 2,
}

/// <summary>Lifecycle of a marketing post. Nothing reaches Published without an owner decision.</summary>
public enum PostStatus
{
    Draft = 0,
    AwaitingApproval = 1,
    Approved = 2,
    Published = 3,
    Rejected = 4,
    PublishFailed = 5,
}

/// <summary>What an incoming comment is asking for, as classified by the AI.</summary>
public enum CommentIntent
{
    Unclassified = 0,
    Price = 1,
    Availability = 2,
    Delivery = 3,
    OrderRequest = 4,
    Complaint = 5,
    Ambiguous = 6,
    Other = 7,
}

/// <summary>How a comment was or will be handled.</summary>
public enum CommentStatus
{
    Received = 0,
    AutoReplied = 1,
    FlaggedForOwner = 2,
    OwnerReplied = 3,
    Ignored = 4,
}

/// <summary>State of a DM thread in the unified inbox.</summary>
public enum ConversationStatus
{
    Open = 0,
    AwaitingOwner = 1,
    Escalated = 2,
    Closed = 3,
}

/// <summary>Direction of a message relative to the business.</summary>
public enum MessageDirection
{
    Inbound = 0,
    Outbound = 1,
}

/// <summary>Who produced a message. Outbound messages are either AI-drafted or owner-written.</summary>
public enum MessageAuthor
{
    Customer = 0,
    Ai = 1,
    Owner = 2,
    System = 3,
}

/// <summary>
/// State of a bargaining session. <see cref="EscalatedBelowFloor"/> is the one state the AI can
/// never resolve on its own — it always waits for the owner.
/// </summary>
public enum NegotiationStatus
{
    Active = 0,
    AgreedWithinBounds = 1,
    EscalatedBelowFloor = 2,
    OwnerApproved = 3,
    OwnerRejected = 4,
    Abandoned = 5,

    /// <summary>
    /// The offer clears the floor and a confirmation has been drafted, but nobody has sent it to
    /// the customer yet — a real decision on paper, not yet a real deal. Distinct from Active (no
    /// decision made at all) and from AgreedWithinBounds (the confirmation actually went out);
    /// see NegotiationService.ProcessOfferAsync and InboxService.SendReplyAsync.
    /// </summary>
    PendingAcceptance = 6,
}

/// <summary>Whether a product can currently be sold.</summary>
public enum StockStatus
{
    InStock = 0,
    OutOfStock = 1,
    Discontinued = 2,
}

/// <summary>Delivery state of a targeted back-in-stock notification.</summary>
public enum NotificationStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
    Cancelled = 3,
}

/// <summary>Where a tone sample came from during owner style calibration.</summary>
public enum StyleSampleSource
{
    CalibrationAnswer = 0,
    PastSentMessage = 1,
}

/// <summary>
/// What a signed-in account may do. <see cref="Owner"/> is a seller running their own business;
/// <see cref="Admin"/> is platform staff with read-only visibility across every business. Nothing
/// about a business's own data or permissions changes based on this — it only gates the
/// <c>/api/admin</c> surface.
/// </summary>
public enum UserRole
{
    Owner = 0,
    Admin = 1,
}
