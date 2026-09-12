using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class ProductPlanConfiguration : IEntityTypeConfiguration<ProductPlan>
{
    public void Configure(EntityTypeBuilder<ProductPlan> builder)
    {
        builder.ToTable("ProductPlans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.BillingType).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.BillingInterval).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.EntitlementType).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => new { x.ProductId, x.Code }).IsUnique();
        builder.HasIndex(x => x.ProductId);
    }
}
