using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class MetaPermissionUsageConfiguration : IEntityTypeConfiguration<MetaPermissionUsage>
{
    public void Configure(EntityTypeBuilder<MetaPermissionUsage> builder)
    {
        builder.ToTable("meta_permission_usages");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Permission).HasMaxLength(64).IsRequired();
        builder.Property(u => u.Endpoint).HasMaxLength(128).IsRequired();

        // The admin evidence view queries per permission across every tenant and orders by time.
        builder.HasIndex(u => new { u.Permission, u.OccurredAtUtc });
    }
}
