using Dordam.Domain.Modules.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class AiUsageEventConfiguration : IEntityTypeConfiguration<AiUsageEvent>
{
    public void Configure(EntityTypeBuilder<AiUsageEvent> builder)
    {
        builder.ToTable("ai_usage_events");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Feature).HasMaxLength(32).IsRequired();

        // The cap check counts rows for one business+feature+month — this is exactly that shape.
        builder.HasIndex(u => new { u.BusinessId, u.Feature, u.OccurredAtUtc });
    }
}
