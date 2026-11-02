using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class NotificationEventConfiguration : IEntityTypeConfiguration<NotificationEvent>
{
    public void Configure(EntityTypeBuilder<NotificationEvent> builder)
    {
        builder.ToTable("NotificationEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.PackageId).HasMaxLength(128);
        builder.Property(x => x.RelatedEntityType).HasMaxLength(64);
        builder.Property(x => x.RelatedEntityId).HasMaxLength(64);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.PayloadJson).IsRequired();
        builder.Property(x => x.DedupeKey).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.LastErrorCategory).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.LastError).HasMaxLength(4000);
        builder.HasIndex(x => x.DedupeKey).IsUnique();
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => x.OrganizationId);
        builder.HasMany(x => x.Deliveries)
            .WithOne(x => x.NotificationEvent!)
            .HasForeignKey(x => x.NotificationEventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Channel).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Recipient).HasMaxLength(320).IsRequired();
        builder.Property(x => x.TemplateKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.FailureCategory).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.FailureDetail).HasMaxLength(4000);
        builder.Property(x => x.ProviderMessageId).HasMaxLength(256);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => x.NotificationEventId);
    }
}

public sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("NotificationPreferences");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(64);
        builder.HasIndex(x => new { x.UserId, x.Category }).IsUnique();
    }
}

public sealed class SupportPublicReplyConfiguration : IEntityTypeConfiguration<SupportPublicReply>
{
    public void Configure(EntityTypeBuilder<SupportPublicReply> builder)
    {
        builder.ToTable("SupportPublicReplies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.AuthorOperatorEmail).HasMaxLength(320);
        builder.HasIndex(x => x.SupportSubmissionId);
    }
}
