using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("messages");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.ExternalMessageId).HasMaxLength(128);
        builder.Property(m => m.Text).HasMaxLength(4000).IsRequired();

        builder.HasOne(m => m.Conversation)
            .WithMany(c => c.Messages)
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => new { m.ConversationId, m.SentAtUtc });

        // Unique rather than just indexed: Meta redelivers webhook events at least once, and this
        // is the backstop that makes an upsert safe against a concurrent duplicate delivery. The
        // filter excludes owner/AI-authored rows, which have no external id to be unique on.
        builder.HasIndex(m => m.ExternalMessageId)
            .IsUnique()
            .HasFilter("\"ExternalMessageId\" IS NOT NULL");
    }
}
