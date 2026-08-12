using Dordam.Domain.Modules.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class ProductEngagementStatConfiguration : IEntityTypeConfiguration<ProductEngagementStat>
{
    public void Configure(EntityTypeBuilder<ProductEngagementStat> builder)
    {
        builder.ToTable("product_engagement_stats");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.InquiryToSaleRatio).HasPrecision(6, 4);
        builder.Property(s => s.AverageDiscountPercent).HasPrecision(5, 2);

        // Derived data: it goes when the product goes.
        builder.HasOne(s => s.Product)
            .WithOne(p => p.EngagementStat)
            .HasForeignKey<ProductEngagementStat>(s => s.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => s.ProductId).IsUnique();
        builder.HasIndex(s => new { s.BusinessId, s.IsStale });
    }
}
