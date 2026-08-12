using Dordam.Domain.Modules.Restock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class RestockNotificationConfiguration : IEntityTypeConfiguration<RestockNotification>
{
    public void Configure(EntityTypeBuilder<RestockNotification> builder)
    {
        builder.ToTable("restock_notifications");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.MessageText).HasMaxLength(2000);
        builder.Property(n => n.FailureReason).HasMaxLength(1000);

        builder.HasOne(n => n.Product)
            .WithMany()
            .HasForeignKey(n => n.ProductId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(n => n.InquiryContact)
            .WithMany(i => i.Notifications)
            .HasForeignKey(n => n.InquiryContactId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => new { n.BusinessId, n.Status });
    }
}
