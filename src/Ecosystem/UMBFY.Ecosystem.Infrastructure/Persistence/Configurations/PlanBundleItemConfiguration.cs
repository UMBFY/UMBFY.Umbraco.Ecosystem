using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class PlanBundleItemConfiguration : IEntityTypeConfiguration<PlanBundleItem>
{
    public void Configure(EntityTypeBuilder<PlanBundleItem> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("PlanBundleItems");
        builder.HasKey(x => x.Id);

        // Listing the same plan twice would hand the customer the same entitlement twice and double
        // the places they are charged for.
        builder.HasIndex(x => new { x.BundlePlanId, x.IncludedPlanId }).IsUnique();
        builder.HasIndex(x => x.IncludedPlanId);
    }
}
