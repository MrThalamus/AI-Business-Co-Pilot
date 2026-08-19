using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.BackgroundJobs.Jobs;

/// <summary>
/// Keeps the free-tier Supabase project out of its inactivity pause by touching the database on a
/// timer. Supabase pauses a free project after seven days with no connections; a paused project
/// is not lost, but it takes a manual restore and the API is down until someone notices.
///
/// A hosted service rather than a scheduled-job framework: the whole requirement is one statement
/// on a fixed interval inside a process that is already always-on, and Hangfire — the obvious
/// alternative — would add a dependency plus roughly a dozen tables of its own to the very
/// database this is protecting. Revisit if a second recurring job ever needs retries or a history.
/// </summary>
public class DatabaseKeepAliveJob(
    IServiceScopeFactory scopeFactory,
    IOptions<KeepAliveOptions> options,
    ILogger<DatabaseKeepAliveJob> logger) : BackgroundService
{
    private readonly KeepAliveOptions _options = options.Value;

    /// <summary>
    /// The ping itself. A bare SELECT against no table: it proves the connection reached Postgres
    /// and reset the inactivity clock, while reading nothing, writing nothing, and touching none
    /// of the business tables Analytics aggregates.
    /// </summary>
    public static Task PingAsync(DordamDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync("SELECT 1", ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("Database keep-alive is disabled.");

            return;
        }

        var interval = _options.EffectiveInterval;

        logger.LogInformation(
            "Database keep-alive running every {IntervalHours} hours.", interval.TotalHours);

        using var timer = new PeriodicTimer(interval);

        // No ping on startup: booting already opened a connection (admin seeding runs first), so
        // an immediate tick would only add a redundant round trip to every deploy.
        while (await SafeWaitAsync(timer, stoppingToken))
        {
            await PingOnceAsync(stoppingToken);
        }
    }

    private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// A failed ping is logged and swallowed. This job exists to prevent a slow-moving
    /// availability problem; letting a transient network blip take down the host it runs in would
    /// trade that for an immediate one.
    /// </summary>
    private async Task PingOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var db = scope.ServiceProvider.GetRequiredService<DordamDbContext>();

            await PingAsync(db, ct);

            logger.LogDebug("Database keep-alive ping succeeded.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutting down — not a failure.
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database keep-alive ping failed; will retry on the next tick.");
        }
    }
}
