namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Settings for the recurring database ping that stops the free-tier Postgres instance being
/// paused for inactivity.
/// </summary>
public class KeepAliveOptions
{
    public const string SectionName = "KeepAlive";

    /// <summary>
    /// Off by default so a local `dotnet run` does not open a connection on a timer nobody asked
    /// for; the deployed environment turns it on with KeepAlive__Enabled=true.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Comfortably inside Supabase's seven-day inactivity window, with enough margin that a
    /// couple of missed ticks — a redeploy, a short outage — still cannot reach it.
    /// </summary>
    public double IntervalHours { get; set; } = 48;

    /// <summary>
    /// Guards against a mistyped interval quietly disabling the protection this exists to provide.
    /// Zero or negative would make PeriodicTimer throw; anything past the pause window is a
    /// keep-alive in name only.
    /// </summary>
    public TimeSpan EffectiveInterval =>
        IntervalHours is > 0 and <= 144 ? TimeSpan.FromHours(IntervalHours) : TimeSpan.FromHours(48);
}
