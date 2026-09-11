using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class InstallationConfiguration : IEntityTypeConfiguration<Installation>
{
    public void Configure(EntityTypeBuilder<Installation> builder)
    {
        builder.ToTable("Installations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InstallationKey).IsRequired();
        builder.HasIndex(x => x.InstallationKey).IsUnique();
        builder.Property(x => x.Environment).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.UmbracoVersion).HasMaxLength(64);
        builder.Property(x => x.HubVersion).HasMaxLength(64);
        builder.Property(x => x.DisplayName).HasMaxLength(200);
        builder.Property(x => x.Domain).HasMaxLength(253);
        builder.Property(x => x.CredentialHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.CredentialSalt).HasMaxLength(128).IsRequired();
        builder.HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Packages)
            .WithOne(x => x.Installation)
            .HasForeignKey(x => x.InstallationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
