using Dordam.Domain.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(4000);
        builder.Property(p => p.Sku).HasMaxLength(64);
        builder.Property(p => p.PrimaryImageUrl).HasMaxLength(1000);

        builder.Property(p => p.MaxDiscountPercent).HasPrecision(5, 2);

        builder.HasOne(p => p.Business)
            .WithMany(b => b.Products)
            .HasForeignKey(p => p.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => new { p.BusinessId, p.StockStatus });
        builder.HasIndex(p => new { p.BusinessId, p.Sku });
    }
}
