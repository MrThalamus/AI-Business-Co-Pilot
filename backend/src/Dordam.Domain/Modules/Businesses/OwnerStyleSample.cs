using Dordam.Domain.Common;
using Dordam.Domain.Enums;

namespace Dordam.Domain.Modules.Businesses;

/// <summary>
/// A sample of the owner's actual writing voice, gathered either from the one-time calibration
/// questions or from messages they have already sent. These are what make AI replies sound like
/// the owner rather than like a bot.
/// </summary>
public class OwnerStyleSample : BaseEntity, ITenantOwned
{
    public Guid BusinessId { get; set; }

    public Business Business { get; set; } = null!;

    public StyleSampleSource Source { get; set; }

    /// <summary>The calibration question that prompted this answer; null for harvested messages.</summary>
    public string? Prompt { get; set; }

    /// <summary>The owner's own words.</summary>
    public string SampleText { get; set; } = null!;

    /// <summary>Rough language tag — "bn", "en", or "banglish".</summary>
    public string? Language { get; set; }

    public DateTimeOffset CapturedAtUtc { get; set; }
}
