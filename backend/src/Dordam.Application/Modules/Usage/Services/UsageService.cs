using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Usage.Dtos;
using Dordam.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Usage.Services;

public class UsageService(IDordamDbContext db, ITenantProvider tenant) : IUsageService
{
    public async Task<Result<UsageSummaryResponse>> GetSummaryAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<UsageSummaryResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<UsageSummaryResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var isPro = business.PlanTier == PlanTier.Pro;
        var monthStart = UsageLimits.StartOfCurrentMonthUtc();

        // Pulled once and filtered client-side, same reasoning as the identical query in
        // PostService.GenerateAsync and InboxService.GenerateDraftAsync — SQLite (tests) cannot
        // translate a DateTimeOffset >= comparison; PostgreSQL (production) is unaffected either way.
        var events = await db.AiUsageEvents
            .Where(e => e.BusinessId == businessId)
            .Select(e => new { e.Feature, e.OccurredAtUtc })
            .ToListAsync(ct);

        var marketingUsed = events.Count(
            e => e.Feature == UsageLimits.MarketingGenerate && e.OccurredAtUtc >= monthStart);

        var draftsUsed = events.Count(
            e => e.Feature == UsageLimits.InboxDraft && e.OccurredAtUtc >= monthStart);

        var commentsUsed = events.Count(
            e => e.Feature == UsageLimits.CommentClassify && e.OccurredAtUtc >= monthStart);

        return Result<UsageSummaryResponse>.Success(new UsageSummaryResponse
        {
            PlanTier = business.PlanTier.ToString(),
            MarketingGenerates = new FeatureUsageResponse
            {
                Used = marketingUsed,
                Limit = isPro ? null : UsageLimits.FreeMarketingGeneratesPerMonth,
            },
            InboxDrafts = new FeatureUsageResponse
            {
                Used = draftsUsed,
                Limit = isPro ? null : UsageLimits.FreeInboxDraftsPerMonth,
            },
            CommentClassifications = new FeatureUsageResponse
            {
                Used = commentsUsed,
                Limit = isPro ? null : UsageLimits.FreeCommentClassificationsPerMonth,
            },
        });
    }
}
