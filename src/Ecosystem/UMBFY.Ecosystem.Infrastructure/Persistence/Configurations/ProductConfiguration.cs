using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Sku).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.PackageId).HasMaxLength(128);
        builder.Property(x => x.DocumentationUrl).HasMaxLength(2048);
        builder.Property(x => x.IconUrl).HasMaxLength(2048);
        builder.Property(x => x.SortOrder).HasDefaultValue(0);
        builder.HasIndex(x => x.Sku).IsUnique();
        builder.HasIndex(x => x.Code).IsUnique();
    }
}
