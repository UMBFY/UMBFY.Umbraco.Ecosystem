using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class IssuedLicenceKeyConfiguration : IEntityTypeConfiguration<IssuedLicenceKey>
{
    public void Configure(EntityTypeBuilder<IssuedLicenceKey> builder)
    {
        builder.ToTable("IssuedLicenceKeys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LicenceId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.CustomerName).HasMaxLength(200);
        builder.Property(x => x.DomainsJson).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.NonProductionHostsJson).HasMaxLength(4000);
        builder.Property(x => x.CapabilitiesJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.KeyId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.IssuedByEmail).HasMaxLength(320);
        builder.Property(x => x.LicenceKey).HasMaxLength(16000).IsRequired();
        builder.HasIndex(x => x.LicenceId).IsUnique();
        builder.HasIndex(x => x.IssuedUtc);
        builder.HasIndex(x => x.ProductId);
    }
}
