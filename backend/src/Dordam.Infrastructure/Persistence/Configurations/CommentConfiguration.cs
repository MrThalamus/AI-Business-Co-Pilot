using Dordam.Domain.Modules.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ExternalCommentId).HasMaxLength(128).IsRequired();
        builder.Property(c => c.AuthorExternalId).HasMaxLength(128).IsRequired();
        builder.Property(c => c.AuthorName).HasMaxLength(200);
        builder.Property(c => c.Text).HasMaxLength(4000).IsRequired();
        builder.Property(c => c.SuggestedReply).HasMaxLength(4000);
        builder.Property(c => c.SentReply).HasMaxLength(4000);

        builder.HasOne(c => c.Business)
            .WithMany()
            .HasForeignKey(c => c.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Post)
            .WithMany(p => p.Comments)
            .HasForeignKey(c => c.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Product)
            .WithMany()
            .HasForeignKey(c => c.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        // Webhooks redeliver: the same comment must never be stored, or replied to, twice.
        builder.HasIndex(c => new { c.BusinessId, c.ExternalCommentId }).IsUnique();
        builder.HasIndex(c => new { c.BusinessId, c.Status });
    }
}
