using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class AllowanceUseConfiguration : IEntityTypeConfiguration<AllowanceUse>
{
    public void Configure(EntityTypeBuilder<AllowanceUse> builder)
    {
        builder.ToTable("AllowanceUses");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Domain).HasMaxLength(255);
        builder.Property(x => x.PackageId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.AllowanceKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(x => new { x.InstallationId, x.PackageId, x.AllowanceKey, x.Reference }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.PackageId, x.AllowanceKey, x.Domain });
    }
}
