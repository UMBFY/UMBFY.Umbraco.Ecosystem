using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class RatingConfiguration : IEntityTypeConfiguration<Rating>
{
    public void Configure(EntityTypeBuilder<Rating> builder)
    {
        builder.ToTable("Ratings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PackageId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.UserKeyHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.HasIndex(x => new { x.InstallationId, x.PackageId, x.UserKeyHash }).IsUnique();
        builder.HasOne(x => x.Installation)
            .WithMany()
            .HasForeignKey(x => x.InstallationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
