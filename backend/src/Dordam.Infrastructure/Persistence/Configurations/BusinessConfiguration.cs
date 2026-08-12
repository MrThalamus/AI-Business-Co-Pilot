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
        builder.Property(b => b.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(b => b.BusinessName).HasMaxLength(200).IsRequired();
        builder.Property(b => b.PhoneNumber).HasMaxLength(32);

        builder.Property(b => b.FacebookPageId).HasMaxLength(128);
        builder.Property(b => b.FacebookPageName).HasMaxLength(200);
        builder.Property(b => b.EncryptedPageAccessToken).HasMaxLength(2000);
        builder.Property(b => b.InstagramAccountId).HasMaxLength(128);
        builder.Property(b => b.WhatsAppPhoneNumberId).HasMaxLength(128);

        builder.HasIndex(b => b.Email).IsUnique();
        builder.HasIndex(b => b.FacebookPageId);
    }
}
