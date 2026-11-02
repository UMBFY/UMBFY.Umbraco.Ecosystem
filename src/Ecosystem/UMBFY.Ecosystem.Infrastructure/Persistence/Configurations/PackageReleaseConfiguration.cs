using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class PackageReleaseConfiguration : IEntityTypeConfiguration<PackageRelease>
{
    public void Configure(EntityTypeBuilder<PackageRelease> builder)
    {
        builder.ToTable("PackageReleases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PackageId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Version).HasMaxLength(64).IsRequired();
        builder.Property(x => x.SupportedUmbracoRange).HasMaxLength(128).IsRequired();
        builder.Property(x => x.MinimumHubVersion).HasMaxLength(64);
        builder.Property(x => x.Summary).HasMaxLength(2000);
        builder.Property(x => x.ChangelogUrl).HasMaxLength(2048);
        builder.Property(x => x.PackageDownloadUrl).HasMaxLength(2048);
        builder.Property(x => x.NugetPackageId).HasMaxLength(128);
        builder.HasIndex(x => new { x.PackageId, x.Version }).IsUnique();
        builder.HasIndex(x => new { x.PackageId, x.Status, x.Channel });
    }
}

public sealed class PackageChannelPreferenceConfiguration : IEntityTypeConfiguration<PackageChannelPreference>
{
    public void Configure(EntityTypeBuilder<PackageChannelPreference> builder)
    {
        builder.ToTable("PackageChannelPreferences");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OrganizationId, x.InstallationId }).IsUnique();
    }
}

public sealed class PackageUpdateNotificationStateConfiguration
    : IEntityTypeConfiguration<PackageUpdateNotificationState>
{
    public void Configure(EntityTypeBuilder<PackageUpdateNotificationState> builder)
    {
        builder.ToTable("PackageUpdateNotificationStates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PackageId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TargetVersion).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.InstallationId, x.PackageId, x.TargetVersion }).IsUnique();
    }
}
