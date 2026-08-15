using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class FacebookConnectHandshakeConfiguration
    : IEntityTypeConfiguration<FacebookConnectHandshake>
{
    public void Configure(EntityTypeBuilder<FacebookConnectHandshake> builder)
    {
        builder.ToTable("facebook_connect_handshakes");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.NonceHash).HasMaxLength(64).IsRequired();
        builder.Property(h => h.EncryptedUserAccessToken).HasMaxLength(2000);
        builder.Property(h => h.FacebookUserId).HasMaxLength(64);

        builder.HasOne(h => h.Business)
            .WithMany()
            .HasForeignKey(h => h.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        // The callback looks a handshake up by business and nonce together, in one atomic update.
        builder.HasIndex(h => new { h.BusinessId, h.NonceHash });

        // For sweeping expired rows.
        builder.HasIndex(h => h.ExpiresAtUtc);
    }
}
