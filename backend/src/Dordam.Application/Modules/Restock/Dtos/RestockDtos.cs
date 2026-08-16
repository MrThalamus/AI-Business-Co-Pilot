using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Restock.Dtos;

public class WaitlistEntryResponse
{
    public Guid Id { get; set; }

    public SocialPlatform Platform { get; set; }

    public string? CustomerName { get; set; }

    public DateTimeOffset InquiredAtUtc { get; set; }

    public bool HasBeenNotified { get; set; }
}

public class PendingRestockResponse
{
    public Guid ProductId { get; set; }

    public string ProductName { get; set; } = null!;

    public int PendingCount { get; set; }
}

public class NotifyResultResponse
{
    public int Sent { get; set; }

    public int Failed { get; set; }
}
