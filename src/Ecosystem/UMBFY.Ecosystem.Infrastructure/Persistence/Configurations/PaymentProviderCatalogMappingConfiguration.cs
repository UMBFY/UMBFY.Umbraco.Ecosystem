using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class PaymentProviderCatalogMappingConfiguration
    : IEntityTypeConfiguration<PaymentProviderCatalogMapping>
{
    public void Configure(EntityTypeBuilder<PaymentProviderCatalogMapping> builder)
    {
        builder.ToTable("PaymentProviderCatalogMappings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ProviderMode).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.ProviderProductReference).HasMaxLength(256);
        builder.Property(x => x.ProviderPriceReference).HasMaxLength(256);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.SyncStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.LastSyncError).HasMaxLength(1024);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.Provider, x.ProviderMode, x.ProductId });
        builder.HasIndex(x => new { x.Provider, x.ProviderMode, x.PriceId });
    }
}
