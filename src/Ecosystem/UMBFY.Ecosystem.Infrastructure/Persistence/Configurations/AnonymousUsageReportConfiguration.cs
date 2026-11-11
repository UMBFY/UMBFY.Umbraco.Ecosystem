using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class AnonymousUsageReportConfiguration : IEntityTypeConfiguration<AnonymousUsageReport>
{
    public void Configure(EntityTypeBuilder<AnonymousUsageReport> builder)
    {
        builder.ToTable("AnonymousUsageReports");
        builder.HasKey(x => x.AnonymousId);
        builder.Property(x => x.AnonymousId).ValueGeneratedNever();
        builder.Property(x => x.UmbracoVersion).HasMaxLength(64);
        builder.Property(x => x.HubVersion).HasMaxLength(64);
        builder.Property(x => x.Environment).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PackagesJson).HasMaxLength(8000).IsRequired();
        builder.HasIndex(x => x.LastSeenUtc);
    }
}
