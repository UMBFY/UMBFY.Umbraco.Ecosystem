using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class EntitlementConfiguration : IEntityTypeConfiguration<Entitlement>
{
    public void Configure(EntityTypeBuilder<Entitlement> builder)
    {
        builder.ToTable("Entitlements");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => new { x.OrganizationId, x.SourceType, x.SourceId }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.ProductId });

        // Finding a bundle's parts, to show them together and to revoke them with the purchase.
        builder.HasIndex(x => x.ParentEntitlementId);
    }
}
