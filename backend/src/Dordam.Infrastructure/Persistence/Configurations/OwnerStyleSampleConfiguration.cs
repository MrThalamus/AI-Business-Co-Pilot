using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dordam.Infrastructure.Persistence.Configurations;

public class OwnerStyleSampleConfiguration : IEntityTypeConfiguration<OwnerStyleSample>
{
    public void Configure(EntityTypeBuilder<OwnerStyleSample> builder)
    {
        builder.ToTable("owner_style_samples");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Prompt).HasMaxLength(1000);
        builder.Property(s => s.SampleText).HasMaxLength(4000).IsRequired();
        builder.Property(s => s.Language).HasMaxLength(16);

        builder.HasOne(s => s.Business)
            .WithMany(b => b.StyleSamples)
            .HasForeignKey(s => s.BusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => s.BusinessId);
    }
}
