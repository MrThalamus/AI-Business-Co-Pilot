using Dordam.Domain.Modules.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class PilotInteractionMetricConfiguration : IEntityTypeConfiguration<PilotInteractionMetric>
{
    public void Configure(EntityTypeBuilder<PilotInteractionMetric> builder)
    {
        builder.ToTable("pilot_interaction_metrics");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Channel).HasMaxLength(16).IsRequired();
        builder.Property(m => m.NegotiationOutcome).HasMaxLength(16);

        // The aggregation endpoint's own access pattern: a date range, optionally narrowed to one
        // tenant or one channel.
        builder.HasIndex(m => m.OccurredAtUtc);
        builder.HasIndex(m => new { m.BusinessId, m.OccurredAtUtc });
    }
}
