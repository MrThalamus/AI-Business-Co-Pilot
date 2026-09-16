using Dordam.Api.Security;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Application.Modules.Webhooks.Handlers;
using Dordam.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dordam.Api.BackgroundJobs;

/// <summary>
/// A pull-based fallback for a Page whose app cannot yet receive Meta's webhook push (unpublished,
/// or pending Business Verification — see <see cref="IPostCommentsReader"/>). On a timer, reads
/// every connected Page's own posts' comments directly via Graph and runs them through the exact
/// same <see cref="ICommentWebhookIngestService"/> the real webhook uses, by building the same
/// <see cref="MetaWebhookEntry"/> shape Meta would have delivered — so there is one ingestion code
/// path, not two slightly different copies of the dedup/classification logic.
///
/// Lives in the API project rather than Infrastructure, alongside
/// <c>Dordam.Infrastructure.BackgroundJobs.Jobs.DatabaseKeepAliveJob</c>'s pattern (a
/// <see cref="BackgroundService"/> inside the always-on API process, not a separate job host),
/// because it needs <see cref="HttpContextTenantExtensions.SetResolvedTenant"/> — the one
/// Api-layer-only mechanism for giving a request with no JWT (here, no HTTP request at all) a
/// resolved tenant, the same trick <c>MetaWebhookController</c> uses for genuine webhook
/// deliveries.
/// </summary>
public class CommentPollingJob(
    IServiceScopeFactory scopeFactory,
    IOptions<CommentPollingOptions> options,
    ILogger<CommentPollingJob> logger) : BackgroundService
{
    private readonly CommentPollingOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("Comment polling is disabled.");

            return;
        }

        var interval = _options.EffectiveInterval;

        logger.LogInformation("Comment polling running every {IntervalMinutes} minutes.", interval.TotalMinutes);

        using var timer = new PeriodicTimer(interval);

        while (await SafeWaitAsync(timer, stoppingToken))
        {
            await PollOnceAsync(stoppingToken);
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

    private async Task PollOnceAsync(CancellationToken ct)
    {
        List<Guid> connectedBusinessIds;

        try
        {
            await using var discoveryScope = scopeFactory.CreateAsyncScope();
            var db = discoveryScope.ServiceProvider.GetRequiredService<IDordamDbContext>();

            // Business carries no tenant query filter (see DordamDbContext), so this is a genuine
            // cross-tenant read — the one place this job is allowed to see every business at once,
            // purely to find which ones to poll individually below.
            connectedBusinessIds = await db.Businesses
                .Where(b => b.FacebookPageId != null && b.EncryptedPageAccessToken != null && b.PageTokenIsValid)
                .Select(b => b.Id)
                .ToListAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Comment polling could not list connected businesses this cycle.");

            return;
        }

        foreach (var businessId in connectedBusinessIds)
        {
            try
            {
                await PollBusinessAsync(businessId, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Comment polling failed for business {BusinessId}.", businessId);
            }
        }
    }

    private async Task PollBusinessAsync(Guid businessId, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        // Fabricates the same ambient-tenant mechanism a real webhook request gets from
        // MetaWebhookController — no HTTP request exists here, so a bare DefaultHttpContext is the
        // carrier for HttpContextTenantProvider to read from, scoped to this iteration only.
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        accessor.HttpContext.SetResolvedTenant(businessId);

        var db = scope.ServiceProvider.GetRequiredService<IDordamDbContext>();

        var business = await db.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business?.EncryptedPageAccessToken is null || business.FacebookPageId is null)
        {
            return;
        }

        var tokenProtector = scope.ServiceProvider.GetRequiredService<ITokenProtector>();
        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            return;
        }

        // Already tenant-filtered to businessId via the query filter set above.
        var externalPostIds = await db.Posts
            .Where(p => p.ExternalPostId != null)
            .Select(p => p.ExternalPostId!)
            .ToListAsync(ct);

        if (externalPostIds.Count == 0)
        {
            return;
        }

        var reader = scope.ServiceProvider.GetRequiredService<IPostCommentsReader>();
        var commentIngest = scope.ServiceProvider.GetRequiredService<ICommentWebhookIngestService>();

        foreach (var postExternalId in externalPostIds)
        {
            var comments = await reader.GetCommentsAsync(postExternalId, pageToken, ct);

            if (comments.Count == 0)
            {
                continue;
            }

            var entry = new MetaWebhookEntry
            {
                PageId = business.FacebookPageId,
                Changes = comments.Select(c => new MetaChangeEvent
                {
                    Field = "feed",
                    Value = new MetaChangeValue
                    {
                        Item = "comment",
                        Verb = "add",
                        CommentId = c.CommentId,
                        PostId = postExternalId,
                        SenderId = c.SenderId,
                        SenderName = c.SenderName,
                        Message = c.Message,
                        CreatedTime = c.CreatedTimeUnixSeconds,
                    },
                }).ToList(),
            };

            // Dedup against already-stored comments, the "self-comment echo" check, and
            // classification are all handled here exactly as a real webhook delivery would be.
            await commentIngest.IngestAsync(entry, ct);
        }
    }
}
