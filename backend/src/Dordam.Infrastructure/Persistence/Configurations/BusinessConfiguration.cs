using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class BusinessConfiguration : IEntityTypeConfiguration<Business>
{
    public void Configure(EntityTypeBuilder<Business> builder)
    {
        builder.ToTable("businesses");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.OwnerName).HasMaxLength(200).IsRequired();
        builder.Property(b => b.Email).HasMaxLength(320).IsRequired();

        // Not required: null for a Google-only account — see the property's own doc.
        builder.Property(b => b.PasswordHash).HasMaxLength(500);

        builder.Property(b => b.GoogleId).HasMaxLength(64);
        builder.Property(b => b.BusinessName).HasMaxLength(200).IsRequired();
        builder.Property(b => b.PhoneNumber).HasMaxLength(32);

        builder.Property(b => b.FacebookPageId).HasMaxLength(128);
        builder.Property(b => b.FacebookPageName).HasMaxLength(200);
        builder.Property(b => b.EncryptedPageAccessToken).HasMaxLength(2000);
        builder.Property(b => b.InstagramAccountId).HasMaxLength(128);
        builder.Property(b => b.WhatsAppPhoneNumberId).HasMaxLength(128);
        builder.Property(b => b.FacebookUserId).HasMaxLength(64);
        builder.Property(b => b.PreferredLanguage).HasMaxLength(16).IsRequired();

        // Fluent default, not just the C# property initializer — EF only reads the initializer for
        // rows created through this DbContext. A raw INSERT (or a migration backfilling existing
        // rows) needs the column default too, so a pre-existing business's threshold is never
        // silently 0 the moment an owner flips DmAutoReplyEnabled on.
        builder.Property(b => b.DmAutoReplyConfidenceThreshold).HasDefaultValue(0.95);

        // Stored as text, not the enum's underlying int, so the column stays readable in the
        // database and adding a future role can never silently shift what an existing row means.
        builder.Property(b => b.Role).HasConversion<string>().HasMaxLength(16).IsRequired();

        builder.Ignore(b => b.IsFacebookConnected);

        builder.HasIndex(b => b.Email).IsUnique();

        // Unique among linked accounts only — most rows have no Google account at all, and a
        // filtered index (rather than a plain unique one) is what lets every one of those nulls
        // coexist instead of all colliding on the first.
        builder.HasIndex(b => b.GoogleId)
            .IsUnique()
            .HasFilter("\"GoogleId\" IS NOT NULL");

        // Unique among live connections only. This makes "one Page belongs to one business" a
        // database invariant rather than a check the connect path has to remember to run, and the
        // filter keeps disconnected rows (which all hold a null page id anyway) out of the way.
        builder.HasIndex(b => b.FacebookPageId)
            .IsUnique()
            .HasFilter("\"PageTokenIsValid\" = true");
    }
}
