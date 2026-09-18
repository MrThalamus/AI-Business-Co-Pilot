using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Integrations;
using Dordam.Domain.Modules.Marketing;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Common.Interfaces.Persistence;

/// <summary>
/// The database as the Application layer sees it. Keeps use cases free of a direct EF Core
/// dependency while still allowing LINQ, which is the point of the abstraction.
/// </summary>
public interface IDordamDbContext
{
    DbSet<Business> Businesses { get; }

    DbSet<OwnerStyleSample> OwnerStyleSamples { get; }

    DbSet<Product> Products { get; }

    DbSet<Post> Posts { get; }

    DbSet<Comment> Comments { get; }

    DbSet<Conversation> Conversations { get; }

    DbSet<Message> Messages { get; }

    DbSet<AutoSentMessageLog> AutoSentMessageLogs { get; }

    DbSet<Negotiation> Negotiations { get; }

    DbSet<InquiryContact> InquiryContacts { get; }

    DbSet<RestockNotification> RestockNotifications { get; }

    DbSet<ProductEngagementStat> ProductEngagementStats { get; }

    DbSet<PilotInteractionMetric> PilotInteractionMetrics { get; }

    /// <summary>Metered AI calls — see AiUsageEvent's doc for why this exists separately from PilotInteractionMetric.</summary>
    DbSet<AiUsageEvent> AiUsageEvents { get; }

    /// <summary>
    /// In-progress Page connections. Unfiltered, because the OAuth callback runs with no tenant —
    /// see the note in <c>DordamDbContext.OnModelCreating</c>.
    /// </summary>
    DbSet<FacebookConnectHandshake> FacebookConnectHandshakes { get; }

    /// <summary>Unfiltered for the same reason as <see cref="FacebookConnectHandshakes"/> — see the note in <c>DordamDbContext.OnModelCreating</c>.</summary>
    DbSet<DataDeletionRequest> DataDeletionRequests { get; }

    DbSet<MetaPermissionUsage> MetaPermissionUsages { get; }

    /// <summary>
    /// Unfiltered for the same reason as <see cref="FacebookConnectHandshakes"/> — the confirm and
    /// resend endpoints run with no tenant, before or independent of any signed-in session.
    /// </summary>
    DbSet<EmailVerificationToken> EmailVerificationTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
