using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class DataDeletionRequestConfiguration : IEntityTypeConfiguration<DataDeletionRequest>
{
    public void Configure(EntityTypeBuilder<DataDeletionRequest> builder)
    {
        builder.ToTable("data_deletion_requests");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.ConfirmationCode).HasMaxLength(64).IsRequired();
        builder.Property(r => r.FacebookUserId).HasMaxLength(64).IsRequired();

        // Unique so the status endpoint's lookup is a point read, and so two rows can never
        // hand out the same status URL.
        builder.HasIndex(r => r.ConfirmationCode).IsUnique();

        // No foreign key to Business: the connection this row documents may already be gone by
        // the time anyone reads it back, and that is the expected end state, not a dangling
        // reference to clean up.
        builder.HasIndex(r => r.BusinessId);
    }
}
