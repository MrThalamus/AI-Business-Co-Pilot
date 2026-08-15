using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ExternalThreadId).HasMaxLength(128).IsRequired();
        builder.Property(c => c.CustomerExternalId).HasMaxLength(128).IsRequired();
        builder.Property(c => c.CustomerName).HasMaxLength(200);
        builder.Property(c => c.EscalationReason).HasMaxLength(500);
        builder.Property(c => c.SuggestedReply).HasMaxLength(4000);
        builder.Property(c => c.DraftPromptVersion).HasMaxLength(32);

        builder.HasOne(c => c.Business)
            .WithMany(b => b.Conversations)
            .HasForeignKey(c => c.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Product)
            .WithMany()
            .HasForeignKey(c => c.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        // One thread per customer per platform, so the unified inbox never forks a conversation.
        builder.HasIndex(c => new { c.BusinessId, c.Platform, c.ExternalThreadId }).IsUnique();
        builder.HasIndex(c => new { c.BusinessId, c.RequiresOwnerAttention });
    }
}
