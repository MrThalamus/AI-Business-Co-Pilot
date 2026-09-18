using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Usage.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Usage;

public class UsageServiceTests : IDisposable
{
    private static readonly Guid FreeBusiness = Guid.CreateVersion7();
    private static readonly Guid ProBusiness = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;

    public UsageServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(FreeBusiness));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = FreeBusiness, Email = "free@shop.com.bd", PasswordHash = "x",
                OwnerName = "Free Owner", BusinessName = "Free Shop", PlanTier = PlanTier.Free,
            },
            new Business
            {
                Id = ProBusiness, Email = "pro@shop.com.bd", PasswordHash = "x",
                OwnerName = "Pro Owner", BusinessName = "Pro Shop", PlanTier = PlanTier.Pro,
            });

        _db.SaveChanges();
    }

    private UsageService CreateService(Guid tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new UsageService(db, new FixedTenant(tenantId));
    }

    [Fact]
    public async Task A_free_tier_business_with_no_usage_shows_zero_of_the_cap()
    {
        var result = await CreateService(FreeBusiness).GetSummaryAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("Free", result.Value!.PlanTier);
        Assert.Equal(0, result.Value.MarketingGenerates.Used);
        Assert.Equal(UsageLimits.FreeMarketingGeneratesPerMonth, result.Value.MarketingGenerates.Limit);
        Assert.Equal(0, result.Value.InboxDrafts.Used);
        Assert.Equal(UsageLimits.FreeInboxDraftsPerMonth, result.Value.InboxDrafts.Limit);
        Assert.Equal(0, result.Value.CommentClassifications.Used);
        Assert.Equal(UsageLimits.FreeCommentClassificationsPerMonth, result.Value.CommentClassifications.Limit);
    }

    [Fact]
    public async Task Usage_this_month_is_counted_per_feature_and_last_months_events_are_excluded()
    {
        var now = DateTimeOffset.UtcNow;
        var lastMonth = UsageLimits.StartOfCurrentMonthUtc().AddDays(-1);

        _db.AiUsageEvents.AddRange(
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.MarketingGenerate, OccurredAtUtc = now },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.MarketingGenerate, OccurredAtUtc = now },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.MarketingGenerate, OccurredAtUtc = lastMonth },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.InboxDraft, OccurredAtUtc = now },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.CommentClassify, OccurredAtUtc = now },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.CommentClassify, OccurredAtUtc = now },
            new AiUsageEvent { BusinessId = FreeBusiness, Feature = UsageLimits.CommentClassify, OccurredAtUtc = now });

        await _db.SaveChangesAsync();

        var result = await CreateService(FreeBusiness).GetSummaryAsync();

        Assert.Equal(2, result.Value!.MarketingGenerates.Used);
        Assert.Equal(1, result.Value.InboxDrafts.Used);
        Assert.Equal(3, result.Value.CommentClassifications.Used);
    }

    [Fact]
    public async Task A_pro_business_has_no_limit_regardless_of_usage()
    {
        _db.AiUsageEvents.Add(new AiUsageEvent
        {
            BusinessId = ProBusiness, Feature = UsageLimits.MarketingGenerate, OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        await _db.SaveChangesAsync();

        var result = await CreateService(ProBusiness).GetSummaryAsync();

        Assert.Equal("Pro", result.Value!.PlanTier);
        Assert.Equal(1, result.Value.MarketingGenerates.Used);
        Assert.Null(result.Value.MarketingGenerates.Limit);
        Assert.Null(result.Value.InboxDrafts.Limit);
        Assert.Null(result.Value.CommentClassifications.Limit);
    }

    [Fact]
    public async Task A_business_never_sees_another_businesss_usage()
    {
        _db.AiUsageEvents.Add(new AiUsageEvent
        {
            BusinessId = ProBusiness, Feature = UsageLimits.MarketingGenerate, OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        await _db.SaveChangesAsync();

        var result = await CreateService(FreeBusiness).GetSummaryAsync();

        Assert.Equal(0, result.Value!.MarketingGenerates.Used);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }
}
