using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
using Dordam.Domain.Modules.Marketing;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Infrastructure.Persistence;

/// <summary>
/// The single database context for the co-pilot. Every tenant-owned set carries a global query
/// filter on the current business, so data isolation holds without any query having to remember
/// a Where clause.
/// </summary>
public class DordamDbContext(DbContextOptions<DordamDbContext> options, ITenantProvider tenant)
    : DbContext(options), IDordamDbContext
{
    private readonly ITenantProvider _tenant = tenant;

    public DbSet<Business> Businesses => Set<Business>();

    public DbSet<OwnerStyleSample> OwnerStyleSamples => Set<OwnerStyleSample>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Post> Posts => Set<Post>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<AutoSentMessageLog> AutoSentMessageLogs => Set<AutoSentMessageLog>();

    public DbSet<Negotiation> Negotiations => Set<Negotiation>();

    public DbSet<InquiryContact> InquiryContacts => Set<InquiryContact>();

    public DbSet<RestockNotification> RestockNotifications => Set<RestockNotification>();

    public DbSet<ProductEngagementStat> ProductEngagementStats => Set<ProductEngagementStat>();

    public DbSet<PilotInteractionMetric> PilotInteractionMetrics => Set<PilotInteractionMetric>();

    public DbSet<AiUsageEvent> AiUsageEvents => Set<AiUsageEvent>();

    public DbSet<FacebookConnectHandshake> FacebookConnectHandshakes =>
        Set<FacebookConnectHandshake>();

    public DbSet<DataDeletionRequest> DataDeletionRequests => Set<DataDeletionRequest>();

    public DbSet<MetaPermissionUsage> MetaPermissionUsages => Set<MetaPermissionUsage>();

    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DordamDbContext).Assembly);

        // Tenant isolation. Business itself is deliberately unfiltered — sign-in has to find the
        // account by email before there is a tenant to filter on. Everything owned by a business
        // is filtered, and an unresolved tenant matches no rows.
        modelBuilder.Entity<OwnerStyleSample>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Product>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Post>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Comment>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Conversation>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Message>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<AutoSentMessageLog>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<Negotiation>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<InquiryContact>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<RestockNotification>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<ProductEngagementStat>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<MetaPermissionUsage>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<PilotInteractionMetric>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);
        modelBuilder.Entity<AiUsageEvent>().HasQueryFilter(e => e.BusinessId == _tenant.BusinessId);

        // FacebookConnectHandshake, DataDeletionRequest and EmailVerificationToken are missing from
        // that list deliberately, and are the omissions that look like a mistake. All three are
        // written and read by an anonymous caller — the OAuth callback for the first, Meta's own
        // deletion webhook and whoever it hands the status URL to for the second, and whoever
        // clicks the link in a verification email (which may not be the browser that is signed in,
        // or any signed-in browser at all) for the third — arriving with no token and therefore no
        // tenant. A filter here would make every such call silently match nothing. Every query
        // against any of them carries its own explicit predicate instead.

        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money and percentages: enough headroom for BDT amounts without float drift.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }
}
