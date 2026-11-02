using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class CatalogPackageConfiguration : IEntityTypeConfiguration<CatalogPackage>
{
    public void Configure(EntityTypeBuilder<CatalogPackage> builder)
    {
        builder.ToTable("CatalogPackages");
        builder.HasKey(x => x.PackageId);
        builder.Property(x => x.PackageId).HasMaxLength(128);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.LatestStableVersion).HasMaxLength(64);
        builder.Property(x => x.DocumentationUrl).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.SupportedUmbracoVersions).HasMaxLength(128);
    }
}
