using System.Linq.Expressions;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Admin.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Admin.Services;

/// <summary>
/// Cross-tenant reads for the platform admin. Every query here deliberately ignores the tenant
/// query filter: the admin's own token carries a business id like anyone else's, but these
/// endpoints exist to see every business, not just the admin's own (data-less) row.
/// </summary>
public class AdminOverviewService(IDordamDbContext db) : IAdminOverviewService
{
    public async Task<Result<PagedResult<AdminBusinessSummaryResponse>>> ListBusinessesAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var filtered = OwnerBusinesses();

        var totalCount = await filtered.CountAsync(ct);

        // Ordered and paged client-side, not via OrderBy/Skip/Take in the query: SQLite (used in
        // tests) cannot translate ORDER BY over DateTimeOffset — the same limitation
        // AnalyticsService works around. Business rows stay small in number for this platform, so
        // pulling counts for all of them and sorting here is cheap, and it keeps this query
        // portable instead of Postgres-only.
        var rows = await filtered.Select(CountsProjection()).ToListAsync(ct);

        var page1 = rows
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var lastActivityByBusiness = await LastActivityByBusinessAsync(page1.Select(r => r.Id), ct);

        var items = page1
            .Select(r => ToSummary(r, lastActivityByBusiness.GetValueOrDefault(r.Id, r.UpdatedAtUtc)))
            .ToList();

        return Result<PagedResult<AdminBusinessSummaryResponse>>.Success(new PagedResult<AdminBusinessSummaryResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<AdminBusinessDetailResponse>> GetBusinessAsync(Guid id, CancellationToken ct = default)
    {
        var row = await OwnerBusinesses()
            .Where(b => b.Id == id)
            .Select(CountsProjection())
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return Result<AdminBusinessDetailResponse>.Failure(
                ResultError.NotFound, "Business not found.");
        }

        var lastActivityByBusiness = await LastActivityByBusinessAsync([row.Id], ct);

        return Result<AdminBusinessDetailResponse>.Success(
            ToDetail(row, lastActivityByBusiness.GetValueOrDefault(row.Id, row.UpdatedAtUtc)));
    }

    public async Task<Result<AdminPlatformStatsResponse>> GetStatsAsync(CancellationToken ct = default)
    {
        var since = DateTimeOffset.UtcNow.AddDays(-30);

        // Signup dates pulled and filtered client-side for the same reason as everywhere else in
        // this file: SQLite cannot translate a DateTimeOffset comparison composed this way, and
        // this is one DateTimeOffset column across a small table.
        var ownerSignupDates = await OwnerBusinesses().Select(b => b.CreatedAtUtc).ToListAsync(ct);

        var stats = new AdminPlatformStatsResponse
        {
            RegisteredBusinessCount = ownerSignupDates.Count,
            FacebookConnectedCount = await OwnerBusinesses()
                .CountAsync(b => b.FacebookPageId != null && b.PageTokenIsValid, ct),
            TotalConversationCount = await db.Conversations.IgnoreQueryFilters().CountAsync(ct),
            TotalCommentsHandledCount = await db.Comments.IgnoreQueryFilters()
                .CountAsync(c => c.Status == CommentStatus.AutoReplied || c.Status == CommentStatus.OwnerReplied, ct),
            SignupsLast30DaysCount = ownerSignupDates.Count(d => d >= since),
        };

        return Result<AdminPlatformStatsResponse>.Success(stats);
    }

    // --- shared query building ------------------------------------------------------------

    /// <summary>
    /// Real seller accounts only. The seeded admin row is not a tenant — including it would show
    /// up as a business with no data of its own and inflate every platform total by one.
    /// </summary>
    private IQueryable<Business> OwnerBusinesses() =>
        db.Businesses.IgnoreQueryFilters().Where(b => b.Role == UserRole.Owner);

    /// <summary>
    /// One projection shared by the list and detail reads: every count and status here is
    /// computed by the database as a correlated subquery within a single SQL statement — no full
    /// entity graphs loaded, and no per-row round trip regardless of how many businesses are
    /// returned. Last-activity timestamps are deliberately not part of this — see
    /// <see cref="LastActivityByBusinessAsync"/>.
    /// </summary>
    private Expression<Func<Business, BusinessCountsRow>> CountsProjection() => b => new BusinessCountsRow(
        b.Id,
        b.BusinessName,
        b.Email,
        b.CreatedAtUtc,
        b.UpdatedAtUtc,
        b.FacebookPageId != null && b.PageTokenIsValid,
        b.FacebookPageName,
        db.Products.IgnoreQueryFilters().Count(p => p.BusinessId == b.Id),
        db.Conversations.IgnoreQueryFilters().Count(c => c.BusinessId == b.Id),
        db.Comments.IgnoreQueryFilters().Count(c => c.BusinessId == b.Id),
        db.Comments.IgnoreQueryFilters().Count(c => c.BusinessId == b.Id
            && (c.Status == CommentStatus.AutoReplied || c.Status == CommentStatus.OwnerReplied)),
        db.Negotiations.IgnoreQueryFilters().Count(n => n.BusinessId == b.Id),
        db.RestockNotifications.IgnoreQueryFilters().Count(r => r.BusinessId == b.Id
            && r.Status == NotificationStatus.Sent));

    /// <summary>
    /// The most recent activity per business, from the handful of tables that carry a timestamp
    /// worth surfacing. Computed client-side, same as every other DateTimeOffset aggregate in this
    /// file — but scoped to only the business ids being returned, so it stays a couple of small
    /// queries rather than a full-table pull.
    /// </summary>
    private async Task<Dictionary<Guid, DateTimeOffset>> LastActivityByBusinessAsync(
        IEnumerable<Guid> businessIds, CancellationToken ct)
    {
        var ids = businessIds.ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        var conversationTimestamps = await db.Conversations.IgnoreQueryFilters()
            .Where(c => ids.Contains(c.BusinessId))
            .Select(c => new { c.BusinessId, c.LastMessageAtUtc })
            .ToListAsync(ct);

        var commentTimestamps = await db.Comments.IgnoreQueryFilters()
            .Where(c => ids.Contains(c.BusinessId))
            .Select(c => new { c.BusinessId, c.ReceivedAtUtc })
            .ToListAsync(ct);

        return conversationTimestamps
            .Select(c => (c.BusinessId, At: c.LastMessageAtUtc))
            .Concat(commentTimestamps.Select(c => (c.BusinessId, At: (DateTimeOffset?)c.ReceivedAtUtc)))
            .Where(x => x.At.HasValue)
            .GroupBy(x => x.BusinessId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.At!.Value));
    }

    private sealed record BusinessCountsRow(
        Guid Id,
        string BusinessName,
        string Email,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        bool FacebookConnected,
        string? FacebookPageName,
        int ProductCount,
        int ConversationCount,
        int TotalCommentsCount,
        int CommentsHandledCount,
        int NegotiationCount,
        int RestockNotificationsSentCount);

    private static AdminBusinessSummaryResponse ToSummary(BusinessCountsRow row, DateTimeOffset lastActivityAtUtc) => new()
    {
        Id = row.Id,
        BusinessName = row.BusinessName,
        Email = row.Email,
        SignupAtUtc = row.CreatedAtUtc,
        FacebookConnected = row.FacebookConnected,
        FacebookPageName = row.FacebookPageName,
        ProductCount = row.ProductCount,
        ConversationCount = row.ConversationCount,
        CommentsHandledCount = row.CommentsHandledCount,
        LastActivityAtUtc = lastActivityAtUtc,
    };

    private static AdminBusinessDetailResponse ToDetail(BusinessCountsRow row, DateTimeOffset lastActivityAtUtc) => new()
    {
        Id = row.Id,
        BusinessName = row.BusinessName,
        Email = row.Email,
        SignupAtUtc = row.CreatedAtUtc,
        FacebookConnected = row.FacebookConnected,
        FacebookPageName = row.FacebookPageName,
        ProductCount = row.ProductCount,
        ConversationCount = row.ConversationCount,
        CommentsHandledCount = row.CommentsHandledCount,
        LastActivityAtUtc = lastActivityAtUtc,
        TotalCommentsCount = row.TotalCommentsCount,
        NegotiationCount = row.NegotiationCount,
        RestockNotificationsSentCount = row.RestockNotificationsSentCount,
    };
}
