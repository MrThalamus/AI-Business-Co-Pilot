using Dordam.Domain.Modules.Marketing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("posts");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.RawImageUrl).HasMaxLength(1000).IsRequired();
        builder.Property(p => p.RefinedImageUrl).HasMaxLength(1000);
        builder.Property(p => p.GeneratedCaption).HasMaxLength(4000);
        builder.Property(p => p.FinalCaption).HasMaxLength(4000);
        builder.Property(p => p.ImageRefinementProvider).HasMaxLength(64);
        builder.Property(p => p.ExternalPostId).HasMaxLength(128);
        builder.Property(p => p.FailureReason).HasMaxLength(1000);
        builder.Property(p => p.CommentAutoReplyInstructions).HasMaxLength(500);

        builder.HasOne(p => p.Business)
            .WithMany(b => b.Posts)
            .HasForeignKey(p => p.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        // A deleted product should not take its published posts with it.
        builder.HasOne(p => p.Product)
            .WithMany(pr => pr.Posts)
            .HasForeignKey(p => p.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(p => new { p.BusinessId, p.Status });
        builder.HasIndex(p => p.ExternalPostId);
    }
}
