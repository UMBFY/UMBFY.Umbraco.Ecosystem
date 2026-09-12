using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Persistence.Configurations;

public sealed class UmbfyOperatorConfiguration : IEntityTypeConfiguration<UmbfyOperator>
{
    public void Configure(EntityTypeBuilder<UmbfyOperator> builder)
    {
        builder.ToTable("UmbfyOperators");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Email).HasMaxLength(320).IsRequired();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.PasswordSalt).HasMaxLength(128).IsRequired();
        builder.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.HasMany(x => x.Sessions).WithOne(x => x.Operator!).HasForeignKey(x => x.OperatorId);
    }
}

public sealed class OperatorAuthSessionConfiguration : IEntityTypeConfiguration<OperatorAuthSession>
{
    public void Configure(EntityTypeBuilder<OperatorAuthSession> builder)
    {
        builder.ToTable("OperatorAuthSessions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RefreshTokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => x.RefreshTokenHash);
        builder.Property(x => x.CreatedIp).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(512);
    }
}

public sealed class AdminAuditEventConfiguration : IEntityTypeConfiguration<AdminAuditEvent>
{
    public void Configure(EntityTypeBuilder<AdminAuditEvent> builder)
    {
        builder.ToTable("AdminAuditEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TargetType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.TargetId).HasMaxLength(64);
        builder.Property(x => x.OperatorEmail).HasMaxLength(320);
        builder.Property(x => x.Reason).HasMaxLength(2000);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.HasIndex(x => x.TimestampUtc);
        builder.HasIndex(x => new { x.Action, x.TimestampUtc });
        builder.HasIndex(x => new { x.TargetType, x.TargetId });
    }
}

public sealed class InternalNoteConfiguration : IEntityTypeConfiguration<InternalNote>
{
    public void Configure(EntityTypeBuilder<InternalNote> builder)
    {
        builder.ToTable("InternalNotes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TargetType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.TargetId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.AuthorEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.HasIndex(x => new { x.TargetType, x.TargetId, x.CreatedUtc });
    }
}
