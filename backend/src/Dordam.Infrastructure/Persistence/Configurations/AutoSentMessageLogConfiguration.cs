using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class AutoSentMessageLogConfiguration : IEntityTypeConfiguration<AutoSentMessageLog>
{
    public void Configure(EntityTypeBuilder<AutoSentMessageLog> builder)
    {
        builder.ToTable("auto_sent_message_logs");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.CustomerExternalId).HasMaxLength(128).IsRequired();
        builder.Property(l => l.InboundText).HasMaxLength(4000).IsRequired();
        builder.Property(l => l.Language).HasMaxLength(16).IsRequired();
        builder.Property(l => l.Category).HasMaxLength(32).IsRequired();
        builder.Property(l => l.SentReply).HasMaxLength(4000).IsRequired();

        builder.HasOne(l => l.Conversation)
            .WithMany()
            .HasForeignKey(l => l.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => new { l.BusinessId, l.SentAtUtc });
    }
}
