using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class InstallationActivationRequestConfiguration
    : IEntityTypeConfiguration<InstallationActivationRequest>
{
    public void Configure(EntityTypeBuilder<InstallationActivationRequest> builder)
    {
        builder.ToTable("InstallationActivationRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.CodeHash).IsUnique();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.DisplayName).HasMaxLength(200);
        builder.Property(x => x.Domain).HasMaxLength(253);
        builder.Property(x => x.Environment).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.UmbracoVersion).HasMaxLength(64);
        builder.Property(x => x.HubVersion).HasMaxLength(64);
        builder.Property(x => x.Nonce).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.InstallationId, x.Status });
        builder.HasOne(x => x.Installation)
            .WithMany()
            .HasForeignKey(x => x.InstallationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
