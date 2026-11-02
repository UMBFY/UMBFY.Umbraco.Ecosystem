using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class OrgSubscriptionConfiguration : IEntityTypeConfiguration<OrgSubscription>
{
    public void Configure(EntityTypeBuilder<OrgSubscription> builder)
    {
        builder.ToTable("OrgSubscriptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ProviderCustomerReference).HasMaxLength(256);
        builder.Property(x => x.ProviderSubscriptionReference).HasMaxLength(256);
        builder.Property(x => x.ProviderCheckoutSessionReference).HasMaxLength(256);
        builder.Property(x => x.ProviderChangeReference).HasMaxLength(256);
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.ProviderSubscriptionReference).IsUnique();
    }
}
