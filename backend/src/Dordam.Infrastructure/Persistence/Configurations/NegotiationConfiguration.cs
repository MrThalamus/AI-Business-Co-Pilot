using Dordam.Domain.Modules.Negotiations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class NegotiationConfiguration : IEntityTypeConfiguration<Negotiation>
{
    public void Configure(EntityTypeBuilder<Negotiation> builder)
    {
        builder.ToTable("negotiations");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.CustomerExternalId).HasMaxLength(128).IsRequired();
        builder.Property(n => n.MaxDiscountPercentSnapshot).HasPrecision(5, 2);

        // Negotiation history outlives the product listing — it is what analytics is built on.
        builder.HasOne(n => n.Product)
            .WithMany(p => p.Negotiations)
            .HasForeignKey(n => n.ProductId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(n => n.Conversation)
            .WithMany(c => c.Negotiations)
            .HasForeignKey(n => n.ConversationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(n => new { n.BusinessId, n.Status });
        builder.HasIndex(n => new { n.BusinessId, n.ProductId });
    }
}
