using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class InstallationPackageConfiguration : IEntityTypeConfiguration<InstallationPackage>
{
    public void Configure(EntityTypeBuilder<InstallationPackage> builder)
    {
        builder.ToTable("InstallationPackages");
        builder.HasKey(x => new { x.InstallationId, x.PackageId });
        builder.Property(x => x.PackageId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Version).HasMaxLength(64).IsRequired();
        builder.Property(x => x.LastReportedHubVersion).HasMaxLength(64);
        builder.Property(x => x.LastReportedUmbracoVersion).HasMaxLength(64);
    }
}
