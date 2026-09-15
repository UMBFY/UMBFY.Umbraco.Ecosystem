using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class CommercialOutboxMessageConfiguration : IEntityTypeConfiguration<CommercialOutboxMessage>
{
    public void Configure(EntityTypeBuilder<CommercialOutboxMessage> builder)
    {
        builder.ToTable("CommercialOutboxMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasMaxLength(128).IsRequired();
        builder.Property(x => x.PayloadJson).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ErrorCategory).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.LastError).HasMaxLength(4000);
        builder.HasIndex(x => new { x.Status, x.AvailableUtc });
        builder.HasIndex(x => x.CorrelationId);
    }
}
