using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class EmailVerificationTokenConfiguration : IEntityTypeConfiguration<EmailVerificationToken>
{
    public void Configure(EntityTypeBuilder<EmailVerificationToken> builder)
    {
        builder.ToTable("email_verification_tokens");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();

        builder.HasOne(t => t.Business)
            .WithMany()
            .HasForeignKey(t => t.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        // The confirm step looks a token up by its hash alone — the business it belongs to is
        // resolved from the row, not supplied by the (anonymous) caller.
        builder.HasIndex(t => t.TokenHash);

        // The resend cooldown reads every token for a business to find the most recent send.
        builder.HasIndex(t => t.BusinessId);
    }
}
