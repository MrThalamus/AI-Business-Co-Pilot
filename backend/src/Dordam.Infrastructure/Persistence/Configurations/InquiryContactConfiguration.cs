using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class InquiryContactConfiguration : IEntityTypeConfiguration<InquiryContact>
{
    public void Configure(EntityTypeBuilder<InquiryContact> builder)
    {
        builder.ToTable("inquiry_contacts");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.CustomerExternalId).HasMaxLength(128).IsRequired();
        builder.Property(i => i.CustomerName).HasMaxLength(200);

        builder.HasOne(i => i.Product)
            .WithMany(p => p.InquiryContacts)
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.NoAction);

        // One waitlist row per person per product, so a repeat asker is not messaged twice.
        builder.HasIndex(i => new { i.BusinessId, i.ProductId, i.Platform, i.CustomerExternalId })
            .IsUnique();
        builder.HasIndex(i => new { i.BusinessId, i.HasBeenNotified });
    }
}
