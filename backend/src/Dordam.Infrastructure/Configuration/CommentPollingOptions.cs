namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Settings for the recurring comment poll — a fallback for a Page whose app cannot yet receive
/// Meta's webhook push (unpublished, or pending Business Verification). See
/// <see cref="Dordam.Api.BackgroundJobs.CommentPollingJob"/>.
/// </summary>
public class CommentPollingOptions
{
    public const string SectionName = "CommentPolling";

    /// <summary>
    /// Off by default, same reasoning as <see cref="KeepAliveOptions"/>: a local `dotnet run`
    /// should not start hitting the Graph API on a timer nobody asked for. Turn on with
    /// CommentPolling__Enabled=true once webhooks are confirmed not delivering.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Frequent enough that a comment shows up within a few minutes; infrequent enough not to
    /// burn through Graph API rate limits across every connected Page's every post.
    /// </summary>
    public double IntervalMinutes { get; set; } = 3;

    /// <summary>Guards against a mistyped interval producing a near-instant polling loop.</summary>
    public TimeSpan EffectiveInterval =>
        IntervalMinutes is >= 1 and <= 60 ? TimeSpan.FromMinutes(IntervalMinutes) : TimeSpan.FromMinutes(3);
}
